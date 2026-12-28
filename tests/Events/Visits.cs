// Scenarios for every event option. Only the separate visit probe compiles
// this file. The single-player mod and scored runs use no fixture supplies.
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using Tea;

internal sealed partial class Campaign
{
    public static async Task CheckExamples(IReadOnlyList<TeaHero> heroes)
    {
        SaveManager.Instance.SetFtuesEnabled(false);
        TestMode.IsOn=true;
        Engine.MaxFps=450;
        var nano=heroes.Single(c=>c.Info.Key=="Nano");
        var visits=ModelDb.AllSharedEvents.OfType<TeaVisit>().OrderBy(v=>v.Id.Entry).ToArray();
        Expect(visits.Length==7,"seven events");
        var failures=0;
        foreach(var visit in visits)
        for(int i=0;i<3;i++)
        {
            Current=new(nano,"养蝠","TEAVISIT");
            using var selector=CardSelectorStack.SetTestSelector(Current);
            try
            {
                string note=await Current.Exercise(visit,i);
                GD.Print($"TEAVISIT {visit.Title.GetFormattedText()} {i} {note}");
            }
            catch(Exception problem)
            {
                GD.Print($"TEAISSUE {visit.Id.Entry} {i} {problem}");
                failures++;
            }
            finally
            {
                RM.CleanUp(false);
                Current=null;
            }
        }
        Expect(failures==0,"event failures "+failures);
        foreach(var hero in heroes)
        {
            Current=new(hero,routes.Keys.First(k=>k.Item1==hero.Info.Key).Item2,"TEASTORY");
            using var selector=CardSelectorStack.SetTestSelector(Current);
            try { await Current.CheckStories(visits); }
            finally
            {
                RM.CleanUp(false);
                Current=null;
            }
        }
        GD.Print("TEATEST PASS visits 21");
    }

    static void Expect(bool value,string message)
    {
        if(!value)throw new InvalidOperationException(message);
    }
    bool Has<T>() where T:RelicModel =>p.Relics.OfType<T>().Any();
    T Saved<T>() where T:RelicModel =>Player.FromSerializable(p.ToSerializable()).Relics.OfType<T>().Single();

    async Task StartFixture()
    {
        await RM.EnterRoomDebug(RoomType.Elite,model:ModelDb.Encounter<TeaGate>().ToMutable(),showTransition:false);
        await Wait(()=>p.PlayerCombatState?.Phase==PlayerTurnPhase.Play&&!CM.PlayerActionsDisabled,"first hand");
    }
    void CheckOpeningDraw(int expected)
    {
        var hand=p.PlayerCombatState!.Hand.Cards;
        // Nano creates a separate Swap. It does not count against the draw.
        Expect(hand.Count(c=>c.DeckVersion!=null)==expected &&
            hand.Count==expected+1 && hand.Single(c=>c.DeckVersion==null) is NanoT01,
            $"expected {expected} draws and 1 Swap, got "+string.Join(", ",hand.Select(c=>c.Id.Entry)));
    }
    async Task EndFixture()
    {
        await CreatureCmd.Kill(self.CombatState!.HittableEnemies.ToArray(),true);
        await CM.CheckWinCondition();
        await Wait(()=>!CM.IsInProgress,"victory");
    }
    async Task<int> Deal(CardModel prototype)
    {
        var combat=self.CombatState!;
        var target=combat.HittableEnemies.First();
        var card=combat.CreateCard(prototype,p);
        int before=target.CurrentHp;
        await CardPileCmd.AddGeneratedCardToCombat(card,PileType.Hand,p);
        Expect(card.TryManualPlay(target),"manual play "+card.Id.Entry);
        await RM.ActionExecutor.FinishedExecutingActions();
        Expect(CM.History.CardPlaysFinished.Any(entry=>entry.CardPlay.Card==card),"did not finish");
        return before-target.CurrentHp;
    }

    async Task BeginVisitRun()
    {
        RM.SetUpTest(run,new NetSingleplayerGameService());
        RM.GenerateRooms();
        await RM.FinalizeStartingRelics();
        RM.Launch();
        await RM.EnterAct(0,false);
    }

    async Task CheckStories(TeaVisit[] visits)
    {
        await BeginVisitRun();
        var key=hero.Info.Key.ToUpperInvariant();
        foreach(var source in visits)
        {
            var host=source switch {
                TeaHalfPrice=>"NANO", TeaTwoEndings=>"KOMORI", TeaBlanket=>"RIN",
                TeaCooktop=>"AINE", TeaDragonSale=>"OTO", TeaMissingPet=>"URU",
                TeaBirthday=>"SHIORI", _=>throw new InvalidOperationException(source.Id.Entry)
            };
            var suffix=source is TeaMissingPet || key==host ? "_"+key : "";
            void CheckPage(EventModel e,string page)
            {
                var loc=e.Description!;
                var text=loc.GetFormattedText();
                Expect(loc.LocEntryKey.EndsWith(".pages."+page+suffix+".description") &&
                    !string.IsNullOrWhiteSpace(text),key+" "+source.Id.Entry+" "+page);
                if(source is TeaMissingPet)
                    Expect(!text.Contains("星熊"),"player confused with missing pet owner");
            }
            foreach(int choice in source is TeaMissingPet ? new[]{2,1,0} : new[]{2})
            {
                var e=source.ToMutable();
                await e.BeginEvent(p,null,false);
                CheckPage(e,"INITIAL");
                await e.CurrentOptions[choice].Chosen();
                CheckPage(e,choice switch { 0=>"LEFT",1=>"RIGHT",_=>"LEAVE" });
            }
        }
        GD.Print("TEASTORY "+key+" shared visits and missing pet");
    }

    async Task<string> Exercise(TeaVisit source,int choice)
    {
        await BeginVisitRun();
        self.SetCurrentHpInternal(self.MaxHp-22);
        var deck=p.Deck.Cards;
        var extra=run.CreateCard<NanoC04>(p);
        await CardPileCmd.Add(extra,PileType.Deck);
        int initialHp=hp,initialMax=self.MaxHp,gold=p.Gold,n=deck.Count;
        var before=Deck();
        var relics=p.Relics.Select(r=>r.Id).ToList();
        Expect(n==11&&gold==99,"fixture size");
        async Task<EventModel> Begin()
        {
            var visit=source.ToMutable();
            await visit.BeginEvent(p,null,false);
            Expect(visit.CurrentOptions.Count==3,"option count");
            return visit;
        }
        if(choice==2)
        {
            if(source is TeaDragonSale or TeaHalfPrice)
            {
                await PlayerCmd.SetGold(0,p);
                var locked=await Begin();
                Expect(locked.CurrentOptions.Take(2).All(o=>o.IsLocked)&&!locked.CurrentOptions[2].IsLocked,"price gates");
                await PlayerCmd.SetGold(gold,p);
            }
            if(source is TeaMissingPet)
            {
                self.SetCurrentHpInternal(7);
                Expect((await Begin()).CurrentOptions[1].IsLocked,"would kill");
                self.SetCurrentHpInternal(initialHp);
            }
        }
        var e=await Begin();
        var opt=e.CurrentOptions[choice];
        string title=opt.Title.GetFormattedText();
        Expect(!opt.IsLocked,"locked "+title);
        await opt.Chosen();
        Expect(e.IsFinished,"not finished");
        if(choice==2)
        {
            Expect(hp==initialHp&&self.MaxHp==initialMax&&p.Gold==gold&&before.SequenceEqual(Deck())&&
                relics.SequenceEqual(p.Relics.Select(r=>r.Id)),"leave changed inventory");
            return "离开，牌组、遗物、生命、上限和金币不变";
        }
        bool left=choice==0;
        switch(source)
        {
            case TeaHalfPrice:
                Expect(p.Gold==gold-(left?24:58),"chip price");
                Expect(deck.Count==n-(left?0:1)&&deck.Count(c=>c.IsUpgraded)==(left?1:0),"chip card");
                return left?"花 24 金，升级一张基础牌":"花 58 金，删去一张牌";
            case TeaTwoEndings:
                if(left)
                {
                    Expect(deck.OfType<NanoC04>().Count()==2&&deck.Count==n+1&&self.MaxHp==initialMax-5,"copy");
                    return "失去 5 上限，复制普通攻击牌";
                }
                var upgraded=deck.Single(c=>c.IsUpgraded);
                Expect(deck.Count==n-1&&before.Count(k=>k==Key(upgraded))==deck.Count(c=>c.Id==upgraded.Id)+1,"merge");
                return "移除一张重复牌并升级另一张";
            case TeaBlanket:
                if(!left)
                {
                    Expect(deck.Count==n+1&&deck.Last() is TeaEarlyCall,"no early call");
                    return "加入《提前报点》";
                }
                Expect(hp==initialHp+12&&Has<TeaSleepy>(),"nap");
                Saved<TeaSleepy>();
                await StartFixture();
                CheckOpeningDraw(4);
                await EndFixture();
                Expect(!Has<TeaSleepy>(),"sleepy retained");
                await StartFixture();
                CheckOpeningDraw(5);
                await EndFixture();
                return "回 12 血，下两战开局分别抽 4 和 5 张，另各获得一张《交换位置》";
            case TeaCooktop:
                if(left)
                {
                    Expect(deck.Count==n&&!deck.Contains(extra)&&deck.Count(c=>c is TeaCard &&
                        c.Type==CardType.Skill&&c.Rarity==CardRarity.Common&&c.IsUpgraded)==1,"cooking");
                    return "普通攻击变为升级的本色普通技能";
                }
                for(int i=0;i<3;i++)
                {
                    if(i<2)Expect(Saved<TeaHotDish>().BattlesLeft==2-i,"lost dish charges");
                    else Expect(!Has<TeaHotDish>(),"dish retained");
                    await StartFixture();
                    Expect(p.PlayerCombatState!.Energy==(i<2?2:3),"energy #" +i);
                    int damage=await Deal(ModelDb.Card<NanoC09>());
                    Expect(damage==(i<2?20:8),"first attack "+damage+" #"+i);
                    Expect(await Deal(ModelDb.Card<NanoB01>())==6,"second attack");
                    await EndFixture();
                }
                return "三战首回合能量 2、2、3，双段攻击打 20、20、8，第二张攻击均打 6";
            case TeaDragonSale:
                if(!left)
                {
                    Expect(p.Gold==gold-44&&self.MaxHp==initialMax+5&&hp==initialHp+5,"instant goods");
                    return "花 44 金，上限和当前生命各加 5";
                }
                Expect(p.Gold==gold-60&&Has<TeaReceipt>(),"receipt");
                Saved<TeaReceipt>();
                await RM.EnterRoomDebug(RoomType.RestSite,showTransition:false);
                Expect(p.Gold==gold-60&&Has<TeaReceipt>(),"paid early");
                await RM.EnterRoomDebug(RoomType.Shop,showTransition:false);
                Expect(p.Gold==gold+30&&!Has<TeaReceipt>(),"no refund "+p.Gold);
                await RM.EnterRoomDebug(RoomType.Shop,showTransition:false);
                Expect(p.Gold==gold+30,"second refund");
                return "先付 60 金，路过营火不触发，下一家商店领 90 金，只领一次";
            case TeaMissingPet:
                if(!left)
                {
                    Expect(hp==initialHp-7&&Has<SparePlug>(),"missing plug");
                    await (await Begin()).CurrentOptions[1].Chosen();
                    Expect(hp==initialHp-14&&p.Relics.OfType<SparePlug>().Count()==1&&p.Gold==gold+55,"second plug");
                    return "付 7 血拿备用插头，已有插头时再付 7 血得 55 金";
                }
                var tag=Saved<TeaPetErrand>();
                var original=deck[tag.DeckIndex];
                Expect(original.Id.Entry==tag.CardEntry&&!original.IsUpgraded,"saved mark");
                await StartFixture();
                var cards=p.PlayerCombatState!.AllCards.ToArray();
                Expect(!cards.Any(c=>c.DeckVersion==original)&&deck.Contains(original),"not absent");
                await EndFixture();
                Expect(original.IsUpgraded&&deck.Count==n&&!Has<TeaPetErrand>(),"no return");
                await StartFixture();
                Expect(p.PlayerCombatState!.AllCards.Any(c=>c.DeckVersion==original&&c.IsUpgraded),"card absent twice");
                await EndFixture();
                return "指定牌暂缺一次，胜利后升级，下一战可用";
            case TeaBirthday:
                if(left)
                {
                    Expect(hp==initialHp+7&&deck.Count==n+1&&deck.Last() is TeaEighthSlice,"birthday");
                    return "回 7 血，加入《第八块蛋糕》";
                }
                Saved<TeaPackedCake>();
                await RM.EnterRoomDebug(RoomType.Shop,showTransition:false);
                Expect(hp==initialHp&&Has<TeaPackedCake>(),"cake early");
                await RM.EnterRoomDebug(RoomType.RestSite,showTransition:false);
                Expect(hp==initialHp+13&&!Has<TeaPackedCake>(),"unopened cake");
                await RM.EnterRoomDebug(RoomType.RestSite,showTransition:false);
                Expect(hp==initialHp+13,"second cake");
                return "下一个营火回复 13 血，只回一次";
            default:throw new Exception("unverified event");
        }
    }
}
