using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using Tea;

public static partial class Probe
{
    // The game's fake multiplayer path gives every player a deck, combat state
    // and hooks, but only one local controller. This does not simulate a network.
    static async Task<Player[]> StartFamily(params CharacterModel[] models)
    {
        LocalContext.NetId=1;
        SaveManager.Instance.SetFtuesEnabled(false);
        var players=models.Select((model,i)=>Player.CreateForNewRun(model,UnlockState.all,(ulong)i+1)).ToArray();
        var run=RunState.CreateForNewRun(players,
            [ModelDb.Act<Overgrowth>().ToMutable(),ModelDb.Act<Hive>().ToMutable(),ModelDb.Act<Glory>().ToMutable()],
            [],GameMode.Standard,false,0,"TEAFAMILY");
        var rm=RunManager.Instance;
        rm.SetUpTest(run,new NetSingleplayerGameService());
        rm.GenerateRooms();
        await (Task)AccessTools.Method(typeof(NGame),"StartRun").Invoke(NGame.Instance,[run])!;
        await Delay(.5);
        GD.Print("TEATEST party "+string.Join(",",models.Select(m=>m.Id.Entry)));
        return players;
    }

    static async Task CheckFamily(IReadOnlyList<TeaHero> heroes)
    {
        bool mixed=Flag("FAMILY_MIXED");
        TeaHero HeroFor(string key)=>heroes.Single(h=>h.Info.Key==key);
        var players=mixed
            ? await StartFamily(ModelDb.Character<Ironclad>(),HeroFor("Oto"),HeroFor("Oto"),ModelDb.Character<Defect>())
            : await StartFamily(HeroFor("Uru"),HeroFor("Aine"),HeroFor("Shiori"),HeroFor("Rin"));
        var local=players[0];
        await CheckAct(local,false);
        var combat=local.Creature.CombatState!;
        async Task WaitForTurn(int before)
        {
            bool Ready()=>combat.RoundNumber>before && combat.CurrentSide==CombatSide.Player &&
                local.PlayerCombatState?.Phase==PlayerTurnPhase.Play && !CombatManager.Instance.PlayerActionsDisabled;
            for(int i=0;i<200 && !Ready();i++)await Delay(.1);
            await Delay(.7);
            Check(Ready(),"family player turn after "+before);
            GD.Print("TEATEST family round "+combat.RoundNumber+" "+
                string.Join(" ",players.Select(p=>p.Creature.CurrentHp+"/"+p.PlayerCombatState?.Hand.Cards.Count))+" "+
                string.Join(",",combat.HittableEnemies.Select(e=>e.Monster!.Title.GetFormattedText()+" "+e.CurrentHp)));
        }
        async Task Round()
        {
            // Keep every seat alive long enough to see two consecutive drawings.
            foreach(var p in players)p.Creature.SetCurrentHpInternal(p.Creature.MaxHp);
            int before=combat.RoundNumber;
            PlayerCmd.EndTurn(local,false);
            await WaitForTurn(before);
        }
        async Task<Creature> Draft()
        {
            await Round();
            var paper=combat.HittableEnemies.Single(e=>e.Monster is Sketch);
            Check(combat.HittableEnemies.Count()==2 && paper.CurrentHp==76 && paper.MaxHp==76 &&
                paper.Monster!.Title.GetFormattedText()=="全家福","one shared 76 HP family portrait");
            CheckCounter<TeaDraft>(paper,1);
            var tip=Counters(paper).OfType<TeaDraft>().Single().Description.GetFormattedText();
            Check(tip.Contains("全家福") && players.GroupBy(p=>p.Character.Title.GetFormattedText())
                .All(group=>tip.Split(group.Key).Length-1==group.Count()),"portrait tooltip roster");
            var faces=NCombatRoom.Instance!.GetCreatureNode(paper)!.Visuals
                .FindChildren("TeaFamilyFace*","",true,false).OfType<Sprite2D>().ToArray();
            Check(faces.Length==players.Length && faces.All(f=>f.IsVisibleInTree() && f.Texture!=null),
                "missing portrait heads");
            GD.Print("TEATEST family faces and names "+faces.Length);
            return paper;
        }
        void CheckHands(bool penalty)
        {
            for(int seat=0;seat<players.Length;seat++)
            {
                var hand=players[seat].PlayerCombatState!.Hand.Cards;
                Check(hand.Count==(penalty && seat==2 ? 3:5),"draw count for seat "+seat);
                for(int i=0;i<hand.Count;i++)
                {
                    bool tax=penalty && seat==1 && (i==0 || i==hand.Count-1);
                    var card=(TeaCard)hand[i];
                    Check(card.EnergyCost.GetResolved()==card.D.Cost+(tax?1:0),"unexpected cost at seat "+seat+" card "+i);
                }
            }
        }

        await WaitForTurn(0);
        var boss=combat.HittableEnemies.Single();
        Check(boss.Monster is Paryi && boss.MaxHp>700,"four-player Paryi scaling");
        var ctx=new BlockingPlayerChoiceContext();
        await CreatureCmd.Damage(ctx,boss,4,ValueProp.Unpowered,local.Creature,null,null);
        Check(boss.CurrentHp==boss.MaxHp,"unbroken projection");
        await CreatureCmd.Damage(ctx,boss,boss.MaxHp/2+5,ValueProp.Unpowered,players[1].Creature,null,null);
        Engine.TimeScale=3;
        await Round();
        Check(boss.Monster!.NextMove.Id=="DRAFT_MOVE","family solar transition");
        await Draft();
        await Capture("family");
        int hp=boss.CurrentHp;
        await Round();
        Check(combat.HittableEnemies.Single()==boss,"portrait still present after finish");
        if(mixed)
        {
            // Both Oto seats contribute. Ironclad's strength is granted after Defect's two hits.
            Check(boss.Block==48 && boss.GetPowerAmount<StrengthPower>()==7,"shared block or strength");
        }
        else
        {
            CheckHands(true);
            Check(boss.CurrentHp==hp+20 && boss.GetPowerAmount<StrengthPower>()==4,"Rin healing or finish strength");
        }
        int victim=mixed ? 3:0;
        for(int i=0;i<players.Length;i++)
        {
            var c=players[i].Creature;
            Check(c.MaxHp-c.CurrentHp==38+(i==victim ? (mixed ? 16:9):0),"finish targeting seat "+i);
        }
        GD.Print("TEATEST family stacked "+(mixed?"Ironclad Oto Oto Defect":"Uru Aine Shiori Rin"));

        var second=await Draft();
        if(!mixed)CheckHands(false);
        // Different players can damage and finish the same drawing.
        await CreatureCmd.Damage(ctx,second,40,ValueProp.Unpowered,players[1].Creature,null,null);
        Check(second.CurrentHp==36,"portrait partial damage");
        await CreatureCmd.Damage(ctx,second,36,ValueProp.Unpowered,players[2].Creature,null,null);
        Check(second.IsDead,"shared portrait destroyed");
        hp=boss.CurrentHp;
        int strength=boss.GetPowerAmount<StrengthPower>();
        await Round();
        Check(players.All(p=>p.Creature.MaxHp-p.Creature.CurrentHp==38+strength) &&
            boss.GetPowerAmount<StrengthPower>()==strength+4 && boss.Block==0 && boss.CurrentHp<=hp,
            "broken portrait should cancel all bonus effects");
        if(!mixed)CheckHands(false);
        GD.Print("TEATEST family broken 40+36");
        GD.Print("TEATEST PASS "+(mixed?"family-mixed":"family")+" 4");
        Tree.Quit();
    }
}
