using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using Tea;

internal sealed partial class Campaign
{
    sealed record RouteList(HashSet<string> Setup,HashSet<string> Payoff,HashSet<string> Priority);
    readonly RouteList route;
    static Dictionary<(string,string),RouteList> Routes()
    {
        var map=new Dictionary<(string,string),RouteList>();
        using var f=new StreamReader(typeof(Campaign).Assembly.GetManifestResourceStream("TeaProbe.routes")!);
        while(f.ReadLine() is {} line)
        {
            if(line.StartsWith('#')||line.Length==0)continue;
            var a=line.Split('|');
            var r=new RouteList([..a[2].Split(' ')],[..a[3].Split(' ')],[..a[4].Split(' ')]);
            if(r.Setup.Overlaps(r.Payoff))throw new Exception("route ids overlap "+a[1]);
            map.Add((a[0],a[1]),r);
        }
        return map;
    }
    static readonly Dictionary<(string,string),RouteList> routes=Routes();
    static readonly Dictionary<(string,string),string> tags=(Dictionary<(string,string),string>)
        AccessTools.Field(typeof(TeaHero).Assembly.GetType("Tea.HeroCatalog")!,"Tags").GetValue(null)!;
    static readonly Dictionary<string,HashSet<string>> staples=new(){
        ["Nano"]=[..("C04 C08 C09 C11 C13 C16 C17 C18 C20 U03 U05 U06 U07 U09 U24 U28 U29 U30 U32 R01 R06 R08 R19 R21 R22 R24 R25".Split(' '))],
        ["Komori"]=[..("C01 C04 C05 C12 C14 C16 C17 C20 U06 U08 U11 U13 U14 U19 U21 U24 U28 U34 R08 R09 R10 R14 R19 R24 R25".Split(' '))],
        ["Rin"]=[..("C01 C02 C07 C10 C12 C15 C17 U06 U08 U10 U11 U13 U17 U19 U20 U24 U25 U30 U32 R03 R04 R06 R11 R15 R16 R19 R20".Split(' '))],
        ["Aine"]=[..("C01 C02 C05 C14 C16 C17 U01 U06 U09 U10 U18 U21 U24 U26 U28 U29 U34 R03 R07 R12 R15 R16 R18 R20 R22".Split(' '))],
        ["Oto"]=[..("C02 C03 C05 C13 C15 C19 U01 U03 U05 U07 U11 U13 U14 U15 U16 U24 U26 U30 U34 R01 R08 R09 R12 R13 R19 R21".Split(' '))],
        ["Uru"]=[..("C01 C06 C07 C12 C15 C16 C19 U05 U06 U12 U17 U20 U21 U25 U27 U29 U34 R03 R09 R12 R16 R19 R21 R25".Split(' '))],
        ["Shiori"]=[..("C02 C03 C06 C10 C12 C13 C16 C17 C19 U01 U04 U09 U10 U12 U19 U20 U24 U27 U35 R01 R05 R06 R11 R18 R20 R25".Split(' '))],
    };
    string Key(CardModel c)=>c is TeaCard tc && tc.D.Hero==Info?tc.D.Id:c.Id.Entry;
    bool Tagged(string id)=>id.Length==3 && id[0] is 'C' or 'U' or 'R' &&
        tags.TryGetValue((Info.Key,id),out var t) && t.Split('/').Contains(plan);
    public double Quality(CardModel c)
    {
        if(c.Type is CardType.Curse or CardType.Status)return -10;
        if(c is not TeaCard tc || tc.D.Hero!=Info)return c is NeutralTeaCard?9:6;
        var i=tc.D.Id;
        if(i[0]=='B')return (i switch {"B01"=>.5,"B02"=>1.5,"B03"=>8,_=>7})+(c.IsUpgraded?2:0);
        if(i[0]=='T')return 7;
        double v=i[0] switch {'R'=>9,'U'=>6,_=>4.5};
        if(Tagged(i))v+=4.2;
        if(route.Priority.Contains(i))v+=3.3;
        if(staples[Info.Key].Contains(i))v+=4.7;
        if(tc.D.Cost==0)v+=1;
        if(c.IsUpgraded)v+=1.8;
        return v;
    }
    double Draft(CardModel c)
    {
        string key=Key(c);
        var deck=p.Deck.Cards;
        int copies=deck.Count(x=>x.Id==c.Id);
        double v=Quality(c);
        if(c is not TeaCard tc)return v;
        if(route.Setup.Contains(key)&&!deck.Any(x=>route.Setup.Contains(Key(x))))v+=4;
        if(route.Payoff.Contains(key)&&!deck.Any(x=>route.Payoff.Contains(Key(x))))v+=4;
        if(tc.D.Target==TargetType.AllEnemies && !deck.Any(x=>x.TargetType==TargetType.AllEnemies))v+=3;
        if(tc.D.Text.Contains("虚弱")&&!deck.Any(x=>x is TeaCard t&&t.D.Text.Contains("虚弱")))v+=2.1;
        if(c.Type==CardType.Power)v-=Math.Max(0,deck.Count(x=>x.Type==CardType.Power)-2)*1.5;
        if(c.Type==CardType.Attack && deck.Count(x=>x.Type==CardType.Attack)<deck.Count*.41)v+=2;
        if(c.Type==CardType.Skill && tc.D.Text.Contains("格挡") &&
            deck.Count(x=>x is TeaCard t&&t.D.Text.Contains("格挡"))<deck.Count*.36)v+=3;
        v-=copies*(c.Type==CardType.Power?6:key=="C03" && hero.Info.Key=="Oto"?1.5:3.4);
        if(tc.D.Cost>=2 && deck.Count(x=>x is TeaCard t&&t.D.Cost>=2)>deck.Count*.19)v-=2.5;
        return v;
    }
    double Upgrade(CardModel card)
    {
        double q=Quality(card);
        if(card is TeaCard c)
        {
            if(c.D.Delta<0) q+=4;
            if(c.Type==CardType.Power)q+=1.2;
            if(c.D.Id is "B03" or "B04")q+=1;
            if(c.D.Id=="B02"&&hero.Info.Key=="Komori")q+=2;
        }
        return q;
    }
    public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> cards,IReadOnlyList<CardRewardAlternative> alts)
    {
        var best=cards.Select(c=>c.Card).OrderByDescending(Draft).FirstOrDefault();
        double minimum=p.Deck.Cards.Count switch {<13=>4.5,<17=>7.2,<21=>9.2,<25=>11.2,<30=>13,_=>15.5};
        if(best is not null && Draft(best)<minimum && !mustPick) best=null;
        Log("reward "+string.Join(",",cards.Select(c=>c.Card.Title))+" → "+(best?.Title??"skip"));
        offers.Add(new {floor,ids=cards.Select(c=>Key(c.Card)).ToArray(),pick=best==null?"":Key(best)});
        return new(){card=best};
    }
    bool mustPick,remove;
    public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> cards,int minSelect,int maxSelect)
    {
        var list=cards.ToArray();
        var label=list.FirstOrDefault() is AineLeftChoice ? "移到哪一端？" : nativePrompt;
        if(label is {} prompt && maxSelect==1 && list.Length>0)
        {
            var options=list.Select(c=>c.Title).ToList();
            if(minSelect==0)options.Add("跳过");
            int index=intents.TryDequeue(out int intent)?intent:Decide(prompt,[..options],null);
            index=Math.Clamp(index,0,options.Count-1);
            Log($"native choice {prompt} => {options[index]}");
            NoteChoice(prompt,options[index]);
            return Task.FromResult<IEnumerable<CardModel>>(index<list.Length?[list[index]]:[]);
        }
        bool favor=upgrading||!remove && list.Any(c=>!p.Deck.Cards.Contains(c) && p.PlayerCombatState?.Hand.Cards.Contains(c)!=true);
        int n=Math.Min(list.Length,Math.Clamp(favor?1:minSelect,minSelect,maxSelect));
        var picks=list.OrderByDescending(c=>upgrading?Upgrade(c):Quality(c)*(favor?1:-1)).Take(n).ToList();
        Log("select "+string.Join(",",picks.Select(Key)));
        return Task.FromResult<IEnumerable<CardModel>>(picks);
    }
    MapPoint ChooseNext(MapPoint current)
    {
        var values=new Dictionary<(MapPoint,int),double>();
        double Score(MapPoint point,int shop)
        {
            if(values.TryGetValue((point,shop),out var cached))return cached;
            double health=(double)hp/self.MaxHp;
            double value=point.PointType switch {
                MapPointType.RestSite=>health<.71?12:9,
                MapPointType.Shop=>(p.Gold+15*(point.coord.row-current.coord.row)-shop*200) switch {>=240=>11,>=150=>8,>=88=>4,_=>-.5},
                MapPointType.Unknown=>act>=2||health<.59?5.5:3.3,
                MapPointType.Elite=>health>.86&&p.Potions.Any()&&floor>6?5.4:health>.7?1:-5,
                MapPointType.Monster=>act==1 && point.coord.row<6?5:health<.43?0:act==1?3.2:2.2,_=>0};
            int visits=shop+(point.PointType==MapPointType.Shop?1:0);
            if(point.Children.Count>0)value+=.82*point.Children.Max(q=>Score(q,visits));
            return values[(point,shop)]=value;
        }
        return current.Children.OrderByDescending(next=>Score(next,0)).ThenBy(q=>q.coord.col).First();
    }
    double EventScore(EventModel model,string key,int i)
    {
        var last=key.Split('.').Last();
        if(model is AncientEventModel)return last switch {
            "TOUCH_OF_OROBAS" or "PAELS_WING" or "BOOMING_CONCH" or "YUMMY_COOKIE" or "VERY_HOT_COCOA" or "NEOWS_BLESSING"=>8,
            "PRECISE_SCISSORS" or "LARGE_CAPSULE" or "BIG_HAT" or "SEAL_OF_GOLD"=>6,
            "NEOWS_TORMENT" or "CURSED_PEARL" or "WINGED_BOOTS"=>-2,_=>2-.01*i};
        if(model is TeaVisit)return i==0?8:0;
        if(last is "EAT" or "REST" or "HEAL" or "GORGE" or "SLEEP")return hp<self.MaxHp*.85?10:1;
        if(last is "LEAVE" or "SKIP" or "IGNORE" or "PASS" or "EXIT")return 4;
        if(last.Contains("TAKE")||last.Contains("GOLD")||last.Contains("UPGRADE"))return 5;
        if(last.Contains("FIGHT")||last.Contains("ATTACK")||last.Contains("BATTLE"))return -2;
        return 2+.01*i;
    }
    async Task Shop()
    {
        var market=RM.MerchantSynchronizer;var inv=market.GetLocalInventory();
        // Avoid selling the reserve before every encounter, including the
        // final one. Keep room for in-fight purchases and meaningful scales.
        int reserve=Info.Key=="Oto"?plan switch {"存钱"=>200,"花钱"=>80,_=>40}:0;
        var initial=p.Gold;
        var offered=inv.CharacterCardEntries.Where(c=>c.IsStocked).Select(c=>Key(c.CreationResult!.Card)).ToArray();
        double Score(MerchantEntry e)
        {
            double cost=e.Cost*.022;
            if(reserve>0 && p.Gold-e.Cost<reserve)
                cost+=plan=="存钱"?14:plan=="花钱"?9:6;
            return (e switch {
                MerchantCardEntry card=>Draft(card.CreationResult!.Card)-3.0,
                MerchantRelicEntry r=>r.Model is TeaKeepsake?17:r.Model!.Id.Entry switch {
                    "BAG_OF_PREPARATION" or "VAJRA" or "ODDLY_SMOOTH_STONE" or "BLOOD_VIAL" or "ANCHOR" or
                    "PANTOGRAPH" or "ORNAMENTAL_FAN" or "KUNAI" or "SHURIKEN" or "MANGO" or "FOSSILIZED_HELIX" or "MEAT_ON_THE_BONE"=>18,
                    "PRESERVED_INSECT" when act==4=>16,
                    _=>10},
                MerchantCardRemovalEntry=>p.Deck.Cards.Any(c=>c.Type==CardType.Curse)?18:
                    p.Deck.Cards.Any(c=>Key(c)=="B01")?9:5,
                MerchantPotionEntry when p.HasOpenPotionSlots=>act==4?13:Hard||hp<self.MaxHp*.53?9:6,
                _=>-100})-cost;
        }
        for(int j=0;j<10;j++)
        {
            var choice=inv.AllEntries.Where(e=>e.IsStocked && e.EnoughGold).OrderByDescending(Score).FirstOrDefault();
            if(choice==null || Score(choice)<(act==4?3:5.4))break;
            Log("shopping "+choice+" price="+choice.Cost);
            remove=choice is MerchantCardRemovalEntry;
            try {if(!await market.PurchaseLocalEntry(choice))break;}
            finally {remove=false;}
        }
        shops.Add(new {floor,ids=offered,initial,left=p.Gold});
    }
    int potionCount;
    async Task<bool> UsePotion(TeaForecast.Kit state,int turn)
    {
        if(!p.CanUseOrRemovePotions||!p.Potions.Any()||state.Foes.Length==0)return false;
        int danger=state.Foes.Sum(x=>x.Intent)-self.Block;
        foreach(var pot in p.Potions.ToArray())
        {
            if(pot.IsQueued || !pot.PassesCustomUsabilityCheck || pot.Usage is PotionUsage.None or PotionUsage.Automatic)continue;
            string id=pot.Id.Entry;
            if(id.Contains("FAIRY")||id.Contains("REVIVE"))continue;
            var foe=state.Foes.OrderByDescending(f=>f.Intent).ThenBy(f=>f.CurrentHp+f.Block).First().Source;
            var aim=pot.IsValidTarget(foe)?foe:pot.IsValidTarget(self)?self:null;
            if(!pot.IsValidTarget(aim))continue;
            bool use=id switch {
                "BLOCK_POTION" or "WEAK_POTION" or "GHOST_IN_A_JAR" or "DEXTERITY_POTION" =>danger>=(Hard?11:15),
                "BLOOD_POTION" or "REGEN_POTION"=>hp<self.MaxHp*.67,
                "ENERGY_POTION" or "GAMBLERS_BREW" or "SWIFT_POTION"=>Hard && (state.Energy<=1 || state.hand.Count<3),
                _=> Hard && turn<=2 || danger>=Math.Min(16,hp) || (!p.HasOpenPotionSlots && turn==1 && state.Foes.Sum(e=>e.CurrentHp)>=43)
            };
            if(!use)continue;
            Log("potion "+id);
            potionCount++;
            pot.EnqueueManualUse(aim);
            await RM.ActionExecutor.FinishedExecutingActions();
            if(p.Potions.Contains(pot) && !pot.IsQueued)throw new Exception("potion rejected "+id);
            return true;
        }
        return false;
    }
    readonly List<object> offers=[],shops=[];
}
