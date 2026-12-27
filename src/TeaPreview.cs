using System.Text.RegularExpressions;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Tea;

// Build an immutable layout once per canonical card. Each mutable card receives
// its own native variables from CardModel, including when upgraded or cloned.
internal sealed class TeaPreview
{
    private static readonly Regex Amount = new(
        @"(?<verb>造成(?:一次)?|再(?:对全体)?打|追加) (?<value>[0-9]+)(?= 伤害|＋|。|，| 并)|(?<value>[0-9]+)(?= 格挡)");
    private readonly record struct Slot(string Name, bool Damage, int Segment, int Start, int Final);
    private readonly Slot[] slots;
    private readonly ValueProp damageProps;
    internal string Description { get; }

    internal TeaPreview(Definition card)
    {
        damageProps=card.Target==TargetType.AllEnemies ? ValueProp.Move | ValueProp.IsAoe : ValueProp.Move;
        Dictionary<string,(bool Damage,int Segment,int Value)> basic=[],upgraded=[];
        string normal=Format(card.Text,basic), final=Format(card.Final,upgraded);
        Description=normal==final ? normal : "{IfUpgraded:show:"+final+"|"+normal+"}";
        slots=upgraded.Select(pair=>new Slot(pair.Key,pair.Value.Damage,pair.Value.Segment,
            basic.GetValueOrDefault(pair.Key).Value,pair.Value.Value)).ToArray();

        string Format(string text, Dictionary<string,(bool,int,int)> amounts)
        {
            // Passive powers, pet hits and fixed damage never inherit a card's
            // Strength. Nor do trigger counts, future block or per-stack rates.
            if(card.Type==CardType.Power) return text;
            int hits=0,blocks=0;
            return Amount.Replace(text,m=>{
                var number=m.Groups["value"];
                bool damage=m.Groups["verb"].Success;
                if(damage)
                {
                    if(card.Type!=CardType.Attack) return m.Value;
                    // Rin C02 folds its conditional bonus into a single hit.
                    if(hits>0 && card is { Hero.Key:"Rin", Id:"C02" }) return m.Value;
                }
                else
                {
                    if(card is { Hero.Key:"Aine", Id:"M02" } or { Hero.Key:"Uru", Id:"U06" } or { Hero.Key:"Nano", Id:"U16" }) return m.Value;
                    if(card.Target==TargetType.AnyAlly && !text.Contains("各获得") && !text.Contains("自己也获得"))
                        return m.Value;
                    // Only map a second block when there really is another
                    // GainBlock command (or two alternative amounts, Rin U23).
                    if(blocks>0 && (card.Hero.Key,card.Id) is not
                        (("Aine","U10" or "U24" or "R09") or ("Oto","C19") or ("Rin","U23" or "M01")))
                        return m.Value;
                }
                int segment=damage ? ++hits : ++blocks;
                string name=(damage ? "Damage" : "Block")+(segment==1?"":segment.ToString());
                amounts.Add(name,(damage,segment,int.Parse(number.Value)));
                return m.Value[..(number.Index-m.Index)]+"{"+name+":diff()}";
            });
        }
    }

    internal IEnumerable<DynamicVar> Variables()
    {
        foreach(var slot in slots)
        {
            if(slot.Damage) yield return new HitPreview(slot,damageProps);
            else yield return new GuardPreview(slot);
        }
    }

    internal void Upgrade(DynamicVarSet vars)
    {
        foreach(var slot in slots)
            if(slot.Start!=slot.Final) vars[slot.Name].UpgradeValueBy(slot.Final-slot.Start);
    }

    // A printed amount that depends on the current combat must enter the
    // engine *before* Strength, Dexterity, Weak, Vulnerable, etc. A scratch
    // variable avoids changing the card's base value or its upgrade state.
    private sealed class HitPreview(Slot slot, ValueProp props) : DamageVar(slot.Name,slot.Start,props)
    {
        public override void UpdateCardPreview(CardModel card,CardPreviewMode mode,Creature? target,bool runGlobalHooks)
        {
            var tea=(TeaCard)card;
            int previous=tea.PreviewSegment;
            try
            {
                tea.PreviewSegment=slot.Segment;
                int bonus=runGlobalHooks ? DamageBonus(tea,target,(int)BaseValue) : 0;
                if(bonus==0) base.UpdateCardPreview(card,mode,target,runGlobalHooks);
                else
                {
                    var hit=new DamageVar(Name,BaseValue+bonus,Props);
                    hit.SetOwner(card);
                    hit.UpdateCardPreview(card,mode,target,true);
                    PreviewValue=hit.PreviewValue;
                }
            }
            finally { tea.PreviewSegment=previous; }
        }
    }

    private sealed class GuardPreview(Slot slot) : BlockVar(slot.Name,slot.Start,ValueProp.Move)
    {
        public override void UpdateCardPreview(CardModel card,CardPreviewMode mode,Creature? target,bool runGlobalHooks)
        {
            var tea=(TeaCard)card;
            int previous=tea.PreviewSegment;
            try
            {
                tea.PreviewSegment=slot.Segment;
                int bonus=runGlobalHooks && slot.Segment==1 ? BlockBonus(tea) : 0;
                if(bonus==0) base.UpdateCardPreview(card,mode,target,runGlobalHooks);
                else
                {
                    var guard=new BlockVar(Name,BaseValue+bonus,Props);
                    guard.SetOwner(card);
                    guard.UpdateCardPreview(card,mode,target,true);
                    PreviewValue=guard.PreviewValue;
                }
            }
            finally { tea.PreviewSegment=previous; }
        }
    }

    // Optional choices (spending gold, clearing sleep, sacrificing a bat) remain
    // conditional in the card text. Merely aiming a card must never make a choice.
    private static int DamageBonus(TeaCard card,Creature? target,int amount)
    {
        var kit=Kit.For(card.Owner,card.D.Hero);
        if(kit is RinKit rin) return rin.PreviewStrike(card);
        if(card.PreviewSegment!=1) return 0;
        string id=card.D.Id;
        return kit switch {
            KomoriKit k=>k.PreviewStrike(card),
            NanoKit k=>k.PreviewStrike(id,card.IsUpgraded),
            AineKit k=>k.PreviewStrike(card),
            OtoKit k=>k.PreviewStrike(id,amount),
            UruKit k=>k.PreviewStrike(id,card.IsUpgraded),
            ShioriKit k=>k.PreviewStrike(id,card.IsUpgraded,target),
            _=>0
        };
    }

    private static int BlockBonus(TeaCard card)
    {
        string id=card.D.Id;
        return Kit.For(card.Owner,card.D.Hero) switch {
            KomoriKit k=>k.PreviewGuard(id),
            NanoKit k=>k.PreviewGuard(id),
            AineKit k=>k.PreviewGuard(card),
            RinKit k=>k.PreviewGuard(id),
            OtoKit k=>k.PreviewGuard(id),
            UruKit k=>k.PreviewGuard(id),
            ShioriKit k=>k.PreviewGuard(id),
            _=>0
        };
    }
}

internal sealed partial class KomoriKit
{
    private static bool StartsMori(string id) =>
        id is "B03" or "C01" or "C07" or "U02" or "U06" or "R06" or "A01";
    internal bool PreviewMori(TeaCard card) =>
        form==Form.Mori || (!Penguin && card.PreviewSegment>0 && card.D.Hero==Info && StartsMori(card.D.Id));

    internal int PreviewStrike(TeaCard card)
    {
        // The form power supplies the multiplier. Include Strength awarded by
        // switching before the first hit, without actually triggering a switch.
        string id=card.D.Id;
        if(form==Form.Komori && StartsMori(id))
            return (swaps==1?debut:0)+(visitedMori?0:moriStrength);
        return id switch {
            "C06" when Penguin=>5,
            "C10" when minions>0=>8,
            "C12"=>2*(Penguin?5:points),
            "U01"=>3*Math.Min(3,swaps),
            "U09"=>3*Math.Min(3,minions),
            "R01"=>5*Math.Min(3,swaps),
            "R02"=>(card.IsUpgraded?3:2)*Math.Min(15,totalMinions),
            "T01"=>rallies,
            _=>0
        };
    }

    internal int PreviewGuard(string id)
    {
        bool returnsHome=form==Form.Mori && id is "B04" or "C13" or "C16" or "U15" or "U18" or "R12";
        return (returnsHome?3:0)+(id switch {
            "U18"=>3*Math.Min(4,minions), "T02"=>rallies, _=>0
        });
    }
}

internal sealed partial class NanoKit
{
    internal int PreviewStrike(string id,bool up)=>id switch {
        "C01"=>rear, "U04"=>4*Math.Min(3,left),
        "R05"=>Math.Min(departed,10)*(up?5:4), _=>0
    };
    internal int PreviewGuard(string id)=>id switch {
        "C20" when swaps==0=>3, "R14"=>front+rear, _=>0
    };
}

internal sealed partial class OtoKit
{
    internal int PreviewStrike(string id,int amount)=>id switch {
        "B03" or "R07"=>scales, "C01" when scales>=2=>4, "C03"=>clawBonus,
        "C04" or "A01"=>2*scales, "C05" when scales>=3=>3,
        "C07" when zeroAttacks>0=>amount, "C09" when deals>0=>7,
        "U04"=>5*Math.Min(4,deals), "R01"=>3*(scales+Math.Min(2,zeroAttacks)), _=>0
    };
    internal int PreviewGuard(string id)=>id switch {
        "C13"=>scales, "C17"=>2*Math.Min(3,zeroAttacks),
        "U16"=>2*scales, "R09"=>3*scales, _=>0
    };
}

internal sealed partial class UruKit
{
    internal int PreviewStrike(string id,bool up)=>id switch {
        "C03" when Full=>3, "C08" or "R02"=>Strong?.Strength??0,
        "C11"=>3*(slots-line.Count), "U03"=>3*Math.Min(evoked,4),
        "R06"=>Math.Min(12,totalEvoked)*(up?3:2), _=>0
    };
    internal int PreviewGuard(string id)=>id switch {
        "C12"=>2*line.Count, "U20"=>Math.Min(18,Charged.Sum(p=>p.Strength)),
        "U26"=>4*Math.Min(4,evoked), "M01"=>line.Count, _=>0
    };
}

internal sealed partial class ShioriKit
{
    internal int PreviewStrike(string id,bool up,Creature? target)=>id switch {
        "C01" when Asleep(target)=>14, "C03"=>sleepy, "U02"=>lastSpent,
        "U03" when Asleep(target)=>8+sleepy, "R08"=>Math.Min(6,totalSpent)*(up?8:6), _=>0
    };
    internal int PreviewGuard(string id)=>id switch {
        "C17"=>sleepy/2, "R15"=>sleepy, "M01"=>sleepy/3, _=>0
    };
}

internal sealed partial class AineKit
{
    internal int PreviewStrike(TeaCard card)
    {
        var hand=Hand;
        bool hot=hand.Length>1 && hand[^1]==card;
        bool cold=hand.Length>1 && hand[0]==card;
        bool both=contrast || (hot && coldPlays>0) || (cold && hotPlays>0);
        return (hot ? nextAttack : 0)+(card.D.Id switch {
            "C02" when hot=>11, "C04" when frozen.Count>0=>4, "C06" when both=>4,
            "U02"=>Math.Min(frozen.Count,3)*3, "U07"=>(kept.Contains(card)?7:0)+(hot?3:0),
            "R01"=>Math.Min(frozen.Count,3)*5, "R02"=>Math.Min(hotPlays,3)*6, _=>0
        });
    }
    internal int PreviewGuard(TeaCard card)
    {
        var hand=Hand;
        bool hot=hand.Length>1 && hand[^1]==card;
        return card.D.Id switch {
            "C17" when hot=>5, "U15"=>4*Math.Min(3,kept.Length),
            "U17"=>Math.Min(hotPlays+(hot?1:0),3)*4, _=>0
        };
    }
}

internal sealed partial class RinKit
{
    internal int PreviewStrike(TeaCard card)
    {
        int payment=Cost(card.D.Id,card.IsUpgraded);
        int health=HP-payment;
        bool low=health*2<=MaxHP;
        int bonus=payment>0 && !paid ? 1+finals : 0;
        if(!Low && low && !crossedDown) bonus+=countdown;
        if(card.PreviewSegment>1 && card.D.Id is "C12" or "U06")
        {
            if(heals==0 && Late) bonus+=2;
            if(low && (health+(card.D.Id=="C12"?3:5))*2>MaxHP)
            {
                low=false;
                if(!crossedUp) bonus+=angel;
            }
        }
        return bonus+(low && Late?5:0)+(card.D.Id switch {
            "C02" when low=>12, "R01"=>Math.Min(24,((MaxHP-HP)/4)*2),
            "R03"=>Math.Min(32,2*totalHealed), "R07" when low=>18, _=>0
        });
    }
    internal int PreviewGuard(string id)=>id switch {
        "C07" when Low=>5, "C16" when paid=>5, "U16" when Low=>9, _=>0
    };
}
