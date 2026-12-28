using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Localization;
using HarmonyLib;

namespace Tea;

// v0.115 only has scaling tables for the three base acts. Use its final
// table for both fights and the Architect's after-battle event layout.
[HarmonyPatch(typeof(MultiplayerScalingModel),nameof(MultiplayerScalingModel.GetMultiplayerScaling))]
internal static class TeaEncounterScaling
{
    static void Prefix(EncounterModel? __0,ref int __1)
    {
        if(__1!=3)return;
        if(__0 is TeaGate or TeaFinale ||
            (__0 is TheArchitectEventEncounter && RunManager.Instance.DebugOnlyGetState()?.Act is TeaAct))
            __1=2;
    }
}

// The same list drives the preview and the resolution. Keep individual players
// (including duplicate characters), not one effect per character type.
internal readonly record struct PortraitEffect(Player Guest, int Damage=0, int Hits=1, int Block=0,
    int Heal=0, int Strength=0, int Poison=0, bool Tax=false, bool Fewer=false)
{
    public static PortraitEffect For(Player guest) => guest.Character switch
    {
        TeaHero hero => hero.Info.Key switch
        {
            "Nano" => new(guest,4,2),
            "Komori" => new(guest,6,Block:12),
            "Rin" => new(guest,Heal:20),
            "Aine" => new(guest,Tax:true),
            "Oto" => new(guest,Block:24),
            "Uru" => new(guest,3,3),
            "Shiori" => new(guest,Fewer:true),
            _ => new(guest,6)
        },
        Ironclad => new(guest,Strength:3),
        Silent => new(guest,Poison:6),
        Defect => new(guest,8,2),
        Regent => new(guest,24),
        Necrobinder => new(guest,Block:30),
        _ => new(guest,6)
    };

    public string Description()
    {
        var parts=new List<string>();
        if(Damage>0)parts.Add(Hits==1?$"追加 {Damage} 伤害":$"追加 {Damage}×{Hits} 伤害");
        if(Poison>0)parts.Add($"受到 {Poison} 层中毒");
        if(Tax)parts.Add("下回合两端手牌费用 +1");
        if(Fewer)parts.Add("下回合少抽 2 张");
        if(Block>0)parts.Add($"帕里获得 {Block} 格挡");
        if(Heal>0)parts.Add($"帕里回复 {Heal} 生命");
        if(Strength>0)parts.Add($"帕里额外获得 {Strength} 力量");
        return string.Join("，",parts);
    }
}

public sealed partial class Sketch
{
    // Assign the snapshot to the mutable monster, never to its canonical model.
    internal PortraitEffect[] Subjects { get; private set; } = [];
    internal bool Family { get; private set; }
    public override LocString Title => Family ? L10NMonsterLookup(Id.Entry+".family") : base.Title;

    internal static async Task<Creature> Draw(ICombatState combat)
    {
        var sketch=(Sketch)ModelDb.Monster<Sketch>().ToMutable();
        sketch.Family=combat.Players.Count>1;
        sketch.Subjects=combat.Players.Where(p=>p.Creature.IsAlive).Select(PortraitEffect.For).ToArray();
        var card=combat.CreateCreature(sketch,CombatSide.Enemy,null);
        if(sketch.Family)
        {
            // CreateCreature already applies boss scaling. Replace it once,
            // before adding the drawing and running any on-spawn hooks.
            int hp=22+18*Math.Max(0,sketch.Subjects.Length-1);
            card.SetMaxHpInternal(hp);
            card.SetCurrentHpInternal(hp);
        }
        await CreatureCmd.Add(card);
        return card;
    }

    internal string Consequences()
    {
        if(!Family)return "完稿时，"+Subjects[0].Description()+"。";
        return "全家福 · 完稿时依次结算存活成员的效果。\n"+
            string.Join("\n",Subjects.Where(s=>s.Guest.Creature.IsAlive).Select(s=>
                s.Guest.Character.Title.GetFormattedText()+"　"+s.Description()));
    }
}

public sealed partial class Paryi
{
    // A shared bool would be consumed by whichever player starts first.
    Dictionary<ulong,PortraitEffect>? nextTurn;
    public override decimal ModifyHandDraw(Player p,decimal n) =>
        nextTurn?.GetValueOrDefault(p.NetId).Fewer==true ? Math.Max(0,n-2) : n;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext context,Player p)
    {
        if(nextTurn!=null && nextTurn.Remove(p.NetId,out var effect) && effect.Tax &&
           p.PlayerCombatState?.Hand.Cards is {Count:>0} hand)
        {
            foreach(var card in new[]{hand[0],hand[^1]}.Distinct())
                if(!card.EnergyCost.CostsX && card.EnergyCost.GetResolved()>=0)
                    card.EnergyCost.SetThisTurn(card.EnergyCost.GetResolved()+1);
        }
        return Task.CompletedTask;
    }

    async Task ResolveDrawing(Sketch drawing)
    {
        int strength=0;
        foreach(var effect in drawing.Subjects)
        {
            if(Creature.IsDead) return;
            var guest=effect.Guest;
            if(!guest.Creature.IsAlive)continue;
            if(effect.Damage>0)
            {
                // FromMonster always hits the entire party. The additional
                // strokes belong only to the person depicted in this slot.
                if(!drawing.Family)await Strike(effect.Damage,effect.Hits);
                else for(int i=0;i<effect.Hits && Creature.IsAlive && guest.Creature.IsAlive;i++)
                    await CreatureCmd.Damage(new BlockingPlayerChoiceContext(),guest.Creature,
                        effect.Damage,ValueProp.Move,Creature);
            }
            if(Creature.IsDead)return;
            if(effect.Poison>0)
                await PowerCmd.Apply<PoisonPower>(new BlockingPlayerChoiceContext(),guest.Creature,effect.Poison,Creature,null);
            if(effect.Heal>0)await CreatureCmd.Heal(Creature,effect.Heal);
            // Each subject already contributes separately; do not multiply
            // the bonus block by the party size again.
            if(effect.Block>0)await CreatureCmd.GainBlock(Creature,effect.Block,
                drawing.Family?ValueProp.Unpowered:ValueProp.Move,null);
            if(effect.Fewer || effect.Tax)(nextTurn??=[])[guest.NetId]=effect;
            strength+=effect.Strength;
        }
        // Seating order must not change this turn's damage.
        if(strength>0 && Creature.IsAlive)await Strength(strength);
    }
}
