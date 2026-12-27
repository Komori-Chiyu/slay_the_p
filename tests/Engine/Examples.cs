// Deterministic teaching examples, isolated from every scored campaign. These
// fixtures supply a chosen hand, then use actual card play and starter actions.
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using Tea;

internal sealed partial class Campaign
{
    // Prompts are 0-indexed. @0 and @1 press that character's combat buttons.
    // Damage counts only the selected, lower-health enemy, including attacks
    // redirected there by summons. The other enemy's health is also logged.
    record Example(string Hero,string Title,string Start,string Steps,int Dmg,int Guard,int Energy,
        int StartHp=0,int FinalHp=0,int Gold=99,int Spend=0,int Other=0);
    static readonly Example[] Examples=[
        new("Nano","带血谢幕","C13 C06","C13:1 C06:1",21,3,0),
        new("Nano","补位合奏","C14 C16 R02","C14:0 C16 R02",21,7,0,Other:17),
        new("Nano","轮流喂食","C13 C05 C13","C13:1 C05:1 C13:1",15,6,0),
        new("Nano","四张普通牌","C14 C07 C18 C01","C14:0 C07 C18:1 C01",27,7,0),
        new("Komori","情绪切换","C01 B04 R01","C01 B04 R01",30,9,0),
        new("Komori","肉肉上门","C03 T03 U18","C03 T03 T01 U18",13,12,0),
        new("Komori","肉肉变企鹅","C14 B02 C15 U04 U19 U07","C14 C15:00 T01 U04 U19 T04 T02 U07",41,9,0),
        new("Rin","越塔连击","B03 C02 B01","B03 C02 B01",43,0,0,42,42),
        new("Rin","保住险线","B03 C02 B02","B03 C02 B02",36,5,0,42,40),
        new("Rin","先付再回","C13 C01 C03","C13 C01 C03",37,0,2,50,49),
        new("Rin","双追击","R19 R15 U04","R19 R15 U04",42,0,0,38,44),
        new("Aine","左边冷出","B04 B03 B02","B04",7,7,2),
        new("Aine","右边热出","B04 B03 B02","B03:01 B04",14,2,2),
        new("Aine","冷藏群攻","C13 U07 R01","C13:0 R01",18,9,0,Other:15),
        new("Aine","冷热交替","C13 B02 U01 B03 C03","C03 C13:0 B03:11 U01",37,11,0),
        new("Oto","利息门槛","B03","B03:1",11,4,2,Gold:202,Spend:4),
        new("Oto","重复龙爪","B04 C07 U15","B04 C03 C07 U15:00 C03 C07",20,7,2),
        new("Oto","三路合用","B03 C03 C07 R01","B03:1 C03 C07 R01",50,4,0,Gold:160,Spend:4),
        new("Uru","自动蓄力","C01 C15 C06","C01 C15 C06",22,3,0),
        new("Uru","轮换蓄力","C15 C16 U01","C15 C16:1 U01:1",19,8,0),
        new("Uru","满员轮班","B03 C15 C14","B03 C15 C14",13,14,0),
        new("Shiori","先攒再睡","C13 C12 B03 C01","C13 C12 B03:1 C01",23,13,1),
        new("Shiori","物理入眠","C13 C02 B04 U02","C13 C02 B04:1 U02",49,0,1),
        new("Shiori","持续助眠","C13 C12 C03 C14","C13 C12 C03 C14",15,13,0)
    ];

    public static async Task CheckExamples(IReadOnlyList<TeaHero> heroes)
    {
        SaveManager.Instance.SetFtuesEnabled(false);
        TestMode.IsOn=true;
        Engine.MaxFps=450;
        int failures=0;
        foreach(var step in Examples)
        {
            var hero=heroes.Single(c=>c.Info.Key==step.Hero);
            Current=new(hero,routes.Keys.First(k=>k.Item1==step.Hero).Item2,"TEAGUIDE");
            using var selector=CardSelectorStack.SetTestSelector(Current);
            try { await Current.ExampleFight(step); }
            catch(Exception problem)
            {
                GD.Print($"TEAEXAMPLE failed {step.Hero} {step.Title} {problem}");
                failures++;
            }
            finally
            {
                RM.CleanUp(false);
                Current=null;
            }
        }
        if(failures>0)throw new Exception($"examples failed {failures}/{Examples.Length}");
        GD.Print($"TEATEST PASS examples {Examples.Length}");
    }
    async Task ExampleFight(Example spec)
    {
        RM.SetUpTest(run,new NetSingleplayerGameService());
        RM.GenerateRooms();
        await RM.FinalizeStartingRelics();
        RM.Launch();
        await RM.EnterAct(0,false);
        if(p.Gold!=spec.Gold)await PlayerCmd.GainGold(spec.Gold-p.Gold,p);
        if(spec.StartHp>0)self.SetCurrentHpInternal(spec.StartHp);
        await RM.EnterRoomDebug(RoomType.Elite,model:ModelDb.Encounter<TeaGate>().ToMutable(),showTransition:false);
        await Wait(()=>p.PlayerCombatState?.Phase==PlayerTurnPhase.Play && !CM.PlayerActionsDisabled,"example opening");
        var state=p.PlayerCombatState!;
        var combat=self.CombatState!;
        var kit=LiveKit(p);
        var ctx=new BlockingPlayerChoiceContext();
        var enemies=combat.HittableEnemies.OrderBy(e=>e.CurrentHp).ToArray();
        var hp0=enemies.Select(e=>e.CurrentHp).ToArray();
        var target=enemies.First();
        var db=hero.CardPool.AllCards.OfType<TeaCard>().ToDictionary(c=>c.D.Id);
        foreach(var card in state.Hand.Cards.ToArray())
            await CardPileCmd.Add(card,PileType.Draw,CardPilePosition.Bottom);
        foreach(var id in spec.Start.Split(' '))
            await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard(db[id],p),PileType.Hand,p);
        if(state.Energy!=3||p.Gold!=spec.Gold||hp!=(spec.StartHp>0?spec.StartHp:self.MaxHp))
            throw new Exception($"starting state {state.Energy} {p.Gold} {hp}");
        foreach(string step in spec.Steps.Split(' '))
        {
            string[] cmd=step.Split(':');
            intents.Clear();
            if(cmd.Length>1)foreach(char c in cmd[1])intents.Enqueue(c-'0');
            if(cmd[0].StartsWith('@'))
            {
                AccessTools.Field(KitType,"Ctx").SetValue(kit,ctx);
                await (Task)AccessTools.Method(KitType,"Action").Invoke(kit,[int.Parse(cmd[0][1..])])!;
            }
            else
            {
                var c=state.Hand.Cards.FirstOrDefault(c=>Key(c)==cmd[0]);
                if(c==null||!c.TryManualPlay(c.TargetType==TargetType.AnyEnemy?target:null))
                    throw new Exception($"play {step} refused, hand {string.Join(',',state.Hand.Cards.Select(Key))}");
            }
            await RM.ActionExecutor.FinishedExecutingActions();
            if(intents.Count>0)throw new Exception("unconsumed choice "+step);
        }
        if(spec.Hero=="Uru")
        {
            // Resolve just the actual end-of-turn pet effects before the
            // enemy gets a chance to attack or remove the block under test.
            AccessTools.Field(KitType,"Ctx").SetValue(kit,ctx);
            await (Task)AccessTools.Method(KitType,"End").Invoke(kit,[])!;
        }
        var hit=hp0[0]-target.CurrentHp;
        int other=hp0[1]-enemies[1].CurrentHp;
        var current=Traverse.Create(kit).Property("Status").GetValue<string>();
        GD.Print($"TEAEXAMPLE {spec.Hero} {spec.Title} attack={hit} other={other} guard={self.Block} energy={state.Energy} hp={hp} gold={p.Gold} {current}");
        if(hit!=spec.Dmg || other!=spec.Other || self.Block!=spec.Guard || state.Energy!=spec.Energy ||
           hp!=(spec.FinalHp==0?self.MaxHp:spec.FinalHp) || p.Gold!=spec.Gold-spec.Spend)
            throw new Exception("guide differs from game");
        if(spec.Title=="先攒再睡"&&!target.IsStunned)throw new Exception("awake");
        if(spec.Title=="物理入眠"&&target.IsStunned)throw new Exception("unexpected sleep");
    }
}
