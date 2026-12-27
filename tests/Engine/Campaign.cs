using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Entities.Rewards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using Tea;
using System.Text.Json;
using Env=System.Environment;

// Test-only. These drivers do not ship in the mod. Run inside the game's own
// single-player model with visuals disabled and disposable storage.
internal sealed partial class Campaign : ICardSelector
{
    static RunManager RM=>RunManager.Instance;
    static CombatManager CM=>CombatManager.Instance;
    static Campaign? Current;
    static bool Verbose=>Env.GetEnvironmentVariable("TEA_DETAIL")=="1";
    static void Log(string msg) {if(Verbose) GD.Print("TEAPLAY "+msg);}
    readonly TeaHero hero;
    readonly string plan,seed;
    readonly Player p;
    readonly RunState run;
    Creature self=>p.Creature;
    bool upgrading;
    int hp=>self.CurrentHp;
    int floor=>run.TotalFloor;
    int act=>run.CurrentActIndex+1;
    Campaign(TeaHero hero,string plan,string seed)
    {
        this.hero=hero;
        this.plan=plan;
        this.seed=seed;
        route=routes[(hero.Info.Key,plan)];
        LocalContext.NetId=1;
        p=Player.CreateForNewRun(hero,UnlockState.all,1);
        var rng=new Rng(StringHelper.GetDeterministicHashCode(seed),"act_selection");
        var acts=ActModel.GetRandomList(rng,UnlockState.all,false).Select(a=>a.ToMutable()).ToList();
        switch(Env.GetEnvironmentVariable("TEA_OPENING"))
        {
            case "Overgrowth": acts[0]=ModelDb.Act<Overgrowth>().ToMutable();break;
            case "Underdocks": acts[0]=ModelDb.Act<Underdocks>().ToMutable();break;
        }
        int level=int.Parse(Env.GetEnvironmentVariable("TEA_ASCENSION")??"0");
        run=RunState.CreateForNewRun([p],acts,[],GameMode.Standard,false,level,seed);
        if(run.AscensionLevel!=level)throw new Exception("wrong ascension");
    }
    public static async Task Run(IReadOnlyList<TeaHero> heroes,string config)
    {
        SaveManager.Instance.SetFtuesEnabled(false);
        TestMode.IsOn=true;
        Engine.MaxFps=450;
        foreach(var task in config.Split(';',StringSplitOptions.RemoveEmptyEntries))
        {
            var keys=task.Split(',');
            GD.Print("TEASTART "+task);
            Current=new(heroes.Single(x=>x.Info.Key==keys[0]),keys[1],keys[2]);
            using var scope=CardSelectorStack.SetTestSelector(Current);
            RewardsSet.testSelector=Current.Rewards;
            try {await Current.Play();}
            finally
            {
                RewardsSet.testSelector=null;
                RM.CleanUp(false);
                Current=null;
            }
        }
    }
    static async Task Wait(Func<bool> check,string desc)
    {
        for(int n=0;!check();n++)
        {
            if(n>1200) throw new Exception("no progress in "+desc);
            await Task.Yield();
        }
    }
    async Task Play()
    {
        RM.SetUpTest(run,new NetSingleplayerGameService());
        RM.GenerateRooms();
        await RM.FinalizeStartingRelics();
        RM.Launch();
        Log("setup "+run.Acts.Count+" "+p.Deck.Cards.Count);
        await RM.EnterAct(0,false);
        if(run.Acts.Count!=3)throw new Exception("early fourth act");
        var bosses=run.Acts.Select(a=>a.BossEncounter.Id).ToList();
        var second=run.Acts[2].SecondBossEncounter?.Id;
        bool won=false;
        int entering=hp;
        async Task Travel(MapCoord coord)
        {
            // Turn-start relics can deal lethal damage before EnterMapCoord
            // completes. Measure entry before any of those effects.
            entering=hp;
            await RM.EnterMapCoord(coord);
        }
        if(ModelDb.ActsByIndex.Count!=3)throw new Exception("changed vanilla act count "+ModelDb.ActsByIndex.Count);
        // Visit and log the newly entered room even if its opening trigger
        // already killed the player. Death is checked before the next move.
        for(int n=0;n<90;n++)
        {
            if(run.CurrentMapPoint==null) await Travel(run.Map.StartingMapPoint.coord);
            var point=run.CurrentMapPoint ?? throw new Exception("no coordinate");
            Log($"act{act} floor{floor} {point.PointType} {run.CurrentRoom!.ModelId} hp{hp}/{self.MaxHp} gold{p.Gold} deck{p.Deck.Cards.Count}");
            var startHp=entering;
            var startGold=p.Gold;
            var kind=run.CurrentRoom!.RoomType.ToString();
            var mid=run.CurrentRoom!.ModelId?.Entry;
            if(self.IsAlive || run.CurrentRoom is CombatRoom)
                await Visit(run.CurrentRoom!,startHp);
            NoteFormation();
            path.Add(new{act,floor,kind,mid,entry=startHp,exit=hp,gold=p.Gold,delta=p.Gold-startGold,count=p.Deck.Cards.Count,col=point.coord.col,row=point.coord.row});
            if(!self.IsAlive)break;
            if(point==run.Map.BossMapPoint && run.Map.SecondBossMapPoint is {} nextBoss)
            {
                if(act!=3 || second==null || !point.Children.Contains(nextBoss))throw new Exception("extra boss on wrong act");
                await Travel(nextBoss.coord);
            }
            else if(point==run.Map.BossMapPoint || point==run.Map.SecondBossMapPoint)
            {
                Log($"finished act {act} hp={hp}");
                finishes.Add(floor);
                if(act==4)
                {
                    if(paryiStart==0||paryiHp!=0||run.Act.BossEncounter is not TeaFinale)
                        throw new Exception("win missing Paryi");
                    won=true; break;
                }
                if(bosses[act-1]!=run.Act.BossEncounter.Id || second!=run.Acts[2].SecondBossEncounter?.Id)
                    throw new Exception("original boss changed");
                bool visitArchitect=act==3;
                await RM.EnterNextAct();
                if(visitArchitect)
                {
                    if(run.CurrentRoom is not EventRoom {CanonicalEvent:MegaCrit.Sts2.Core.Models.Events.TheArchitect} ending ||
                        run.Acts.Count!=3)throw new Exception("expected the Architect before act four");
                    var options=ending.LocalMutableEvent.CurrentOptions;
                    int choice=Enumerable.Range(0,options.Count).Single(i=>options[i].TextKey==ModelDb.Act<TeaAct>().Id.Entry+".invite");
                    Log("architect "+options[choice].TextKey);
                    RM.EventSynchronizer.ChooseLocalOption(choice);
                    await RM.EventSynchronizer.AwaitPendingOptionTasks();
                    await Wait(()=>run.Act is TeaAct && run.CurrentRoom is MapRoom,"architect invitation");
                }
                entering=hp;
            }
            else
            {
                if(point.Children.Count==0)throw new Exception("broken map");
                var next=ChooseNext(point);
                await Travel(next.coord);
            }
        }
        if(!won && self.IsAlive)throw new Exception("did not reach terminal state");
        Result(won);
    }
    async Task Visit(AbstractRoom room,int entering)
    {
        switch(room)
        {
            case EventRoom ev:
                for(int n=0;n<12 && self.IsAlive && run.CurrentRoom==room;n++)
                {
                    var model=ev.LocalMutableEvent;
                    if(model.IsFinished)break;
                    var opts=model.CurrentOptions;
                    Log("options "+string.Join(",",opts.Select(t=>t.TextKey)));
                    var ok=Enumerable.Range(0,opts.Count).Where(i=>!opts[i].IsLocked && opts[i].WillKillPlayer?.Invoke(p)!=true).ToList();
                    if(ok.Count==0)throw new Exception("no valid option "+model.Id);
                    var pick=ok.OrderByDescending(i=>EventScore(model,opts[i].TextKey,i)).First();
                    Log($"event {opts[pick].TextKey}");
                    decisions.Add(new {floor,choice=opts[pick].TextKey});
                    int beforeChoice=hp;
                    RM.EventSynchronizer.ChooseLocalOption(pick);
                    await RM.EventSynchronizer.AwaitPendingOptionTasks();
                    if(run.CurrentRoom is CombatRoom arena)
                    {
                        await Visit(arena,beforeChoice);
                        if(self.IsAlive)await RM.ProceedFromTerminalRewardsScreenAsync();
                    }
                }
                break;
            case RestSiteRoom rest:
                var options=rest.Options;
                var selection=Enumerable.Range(0,options.Count).Where(i=>options[i].IsEnabled).OrderByDescending(i=>
                    options[i] is HealRestSiteOption && hp<self.MaxHp*(act==4?.94:run.CurrentMapPoint!.Children.Any(p=>p.PointType==MapPointType.Boss)?.85:.69) ? 3 : options[i] is SmithRestSiteOption?2:1).FirstOrDefault(-1);
                if(selection>=0)
                {
                    upgrading=options[selection] is SmithRestSiteOption;
                    Log("rest "+options[selection].OptionId);
                    decisions.Add(new {floor,choice=options[selection].OptionId});
                    try {await RM.RestSiteSynchronizer.ChooseLocalOption(selection);}
                    finally {upgrading=false;}
                }
                break;
            case TreasureRoom chest:
                await chest.DoNormalRewards();
                var ts=RM.TreasureRoomRelicSynchronizer;
                if(ts.CurrentRelics?.Count>0) ts.PickRelicLocally(0);
                else ts.CompleteWithNoRelics();
                await RM.ActionExecutor.FinishedExecutingActions();
                await chest.DoExtraRewardsIfNeeded();
                break;
            case MerchantRoom:
                await Shop();
                break;
            case CombatRoom combat:
                if(run.Acts.Count!=(act==4 ? 4 : 3)) throw new Exception("unexpected act count");
                await Fight(combat,entering);
                if(self.IsDead)break;
                if(combat.Encounter.ShouldGiveRewards)
                {
                    var set=await RewardsCmd.GenerateForRoomEnd(p,combat);
                    await Hook.BeforeCombatRewardOffered(set,run,combat);
                    await set.Offer();
                }
                break;
            default:throw new Exception("unsupported "+room);
        }
    }
    async Task Rewards(RewardsSet set)
    {
        var sync=RM.RewardsSetSynchronizer;
        foreach(var reward in set.Rewards)
        {
            if(reward is PotionReward && !p.HasOpenPotionSlots)continue;
            mustPick=set.DisallowSkipping;
            try{await sync.SelectLocalReward(reward);}
            finally{mustPick=false;}
        }
        if(!sync.IsRewardsSetCompleted(set))sync.SkipLocalRewardsSet();
    }
    async Task Fight(CombatRoom room,int entry)
    {
        fightRoutes.Clear(); fightIds.Clear();
        bool observed=false,ready=Built();
        var turns=0;
        await Wait(()=>p.PlayerCombatState?.Phase==PlayerTurnPhase.Play || self.IsDead || !CM.IsInProgress && room.CombatState.RoundNumber>0,"opening");
        var combat=room.CombatState;
        int firstTurnHp=hp;
        var boss=combat.Enemies.SingleOrDefault(q=>q.Monster is Paryi);
        if(room.Encounter is TeaGate)gateStart=entry;
        if(boss!=null){paryiStart=entry;paryiMax=boss.MaxHp;}
        int nPlays=0;
        for(int step=0;CM.IsInProgress && self.IsAlive;step++)
        {
            if(step>500) throw new Exception("too many plays");
            await Wait(()=>!CM.IsInProgress || self.IsDead ||
                p.PlayerCombatState?.Phase==PlayerTurnPhase.Play && !CM.PlayerActionsDisabled && !CM.IsPlayerReadyToEndTurn(p) &&
                !CM.IsExecutingCardOrPotionEffect(p),"play");
            if(!CM.IsInProgress||self.IsDead)break;
            var ps=p.PlayerCombatState!;
            turns=combat.RoundNumber;
            var kit=LiveKit(p);
            if(boss?.Monster is Paryi pen && Traverse.Create(pen).Field("solar").GetValue<bool>())reachedSolar=true;
            int SketchHp()=>combat.Enemies.FirstOrDefault(e=>e.IsAlive && e.Monster is Sketch)?.CurrentHp??0;
            if(boss!=null && (finale.Count==0 || finale[^1].turn!=turns))
                finale.Add(new(turns,hp,self.Block,boss.CurrentHp,boss.Block,reachedSolar,
                    boss.Monster?.NextMove?.Id,SketchHp(),[]));
            var state=TeaForecast.Kit.Snapshot(this,p,kit);
            if(await UsePotion(state,combat.RoundNumber))
            {
                if(boss!=null)finale[^1].actions.Add("potion");
                continue;
            }
            var move=state.DecideMove(Hard?10:6);
            // Observe the state before each real input. In particular, never
            // count a simulated branch or a speculative end-of-turn action.
            observed |= state.Signal(plan,move==null);
            var play=move?.Card;
            if(boss!=null)
            {
                var t=finale[^1];
                if(move==null)
                {
                    t.paperAtEnd=SketchHp();
                    t.interrupted=boss.IsStunned;
                }
                else t.actions.Add(play==null?"button"+move.Button:
                    Key(play)+(play.IsUpgraded?"+":"")+(move.Target?.Monster is Sketch?"@":""));
            }
            Log($"t{combat.RoundNumber} {hp}+{self.Block} vs {string.Join(',',state.Foes.Select(q=>q.CurrentHp))} risk={state.Foes.Sum(t=>t.Intent)} E={ps.Energy} {state.Status} → {play?.Title??(move==null?"end":"button"+move.Button)}");
            intents=new(move?.Choices??[]);
            if(move!=null)NotePlay(play,move.Button);
            if(play!=null)nPlays++;
            if(move==null)PlayerCmd.EndTurn(p,false);
            else if(move.Button>=0)
            {
                AccessTools.Field(KitType,"Ctx").SetValue(kit,new MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext());
                await (Task)AccessTools.Method(KitType,"Action").Invoke(kit,[move.Button])!;
                await CM.CheckWinCondition();
            }
            else if(play==null || !play.TryManualPlay(move.Target))throw new Exception("cannot play "+play?.Id);
            await RM.ActionExecutor.FinishedExecutingActions();
            intents.Clear();
        }
        if(room.Encounter is TeaGate)gateEnd=hp;
        if(boss!=null){paryiHp=boss.CurrentHp;paryiTurns=turns;}
        var left=combat.Enemies.Where(e=>e.IsAlive).Sum(e=>e.CurrentHp);
        if(observed) signals.Add(floor);
        if(fightRoutes.Any(route.Setup.Contains) && fightRoutes.Any(route.Payoff.Contains))
        {
            firstCombo??=floor;
            combos.Add(floor);
            if(observed && ready) linked.Add(floor);
        }
        fights.Add(new{act,floor,kind=room.RoomType.ToString(),id=room.Encounter.Id.Entry,entry,firstTurnHp,hp,turns,plays=nPlays,left,
            ids=fightIds.OrderBy(id=>id,StringComparer.Ordinal).ToArray()});
    }
}
