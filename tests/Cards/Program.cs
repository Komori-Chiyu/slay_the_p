using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tea;

static class Program
{
    static readonly Dictionary<string,Func<Kit>> Heroes = new()
    {
        ["Nano"]=()=>new NanoKit(), ["Komori"]=()=>new KomoriKit(), ["Rin"]=()=>new RinKit(),
        ["Aine"]=()=>new AineKit(), ["Oto"]=()=>new OtoKit(), ["Uru"]=()=>new UruKit(),
        ["Shiori"]=()=>new ShioriKit()
    };
    static string FilePath(string name) => Path.Combine(AppContext.BaseDirectory,"data",name);
    public static Dictionary<string,string[]> Rows = new();
    static int checks;
    static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        checks++;
        Console.WriteLine($"  ✓ {label}");
    }

    // Current kits use one literal switch label per ID. A missing case would
    // otherwise fall through and a smoke run would incorrectly report success.
    static void CheckIds(string hero)
    {
        var code = File.ReadAllText(FilePath(hero+".cs"));
        var cases = Regex.Matches(code, @"\bcase\s+""([A-Z]\d\d)""\s*:")
            .Select(m => m.Groups[1].Value).ToArray();
        int tokens=hero switch { "Komori"=>4, "Nano" or "Aine"=>1, _=>0 };
        int pool=hero=="Rin" ? 96 : 91;
        if (Rows.Count != pool+tokens || cases.Length != Rows.Count ||
            !Rows.Keys.ToHashSet().SetEquals(cases))
            throw new InvalidDataException($"{hero} 数据 {Rows.Count} 行，代码 {cases.Length} 项，" +
                $"缺实现 [{string.Join(",",Rows.Keys.Except(cases))}]，缺牌面 [{string.Join(",",cases.Except(Rows.Keys))}]");
    }

    // Reach restricted cards through other legal plays, never by mutating the kit's fields.
    static async Task Prepare(Kit k, string id)
    {
        if (k is NanoKit)
        {
            if (id is "M05" or "R15") await k.Use("C14");
            if (id=="R17") { await k.Use("B01"); await k.Use("B02"); await k.Use("B01"); }
        }
        if (k is UruKit && id is "U18" or "R17") await k.Use("C13");
        if (k is ShioriKit)
        {
            await k.Use("C13",true);
            if (id is "U14" or "U17" or "U18" or "R14") await k.Use("U13");
        }
    }

    static async Task Smoke(Kit k, string id, bool up, int scenario, int health)
    {
        k.MaxHP = health;
        k.Me.CurrentHp = scenario==0 ? health : health / 2;
        k.Gold = new[]{0,99,240}[scenario];
        k.LastChoice = scenario==2;
        await k.Start();
        await k.Begin();
        await Prepare(k,id);
        k.hand.AddRange([k.Card("B01"), k.Card("B02")]);
        k.discard.AddRange([k.Card("B01"), k.Card("C03"), k.Card("B02")]);
        for(int i=0; i<6; i++) k.deck.AddRange([k.Card("B01"), k.Card("B02"), k.Card("C07")]);
        await k.Use(id,up,scenario==2 ? k.hand.Count : scenario);
        await k.End();
        await k.Begin();
        await k.Win();
    }

    static async Task Main()
    {
        using var info = JsonDocument.Parse(File.ReadAllText(FilePath("heroes.json")));
        int total=0;
        foreach(var (key, make) in Heroes)
        {
            Rows = File.ReadLines(FilePath(key+".txt")).Select(s=>s.Split('|')).ToDictionary(r=>r[0]);
            CheckIds(key);
            int hp = info.RootElement.GetProperty(key)[1].GetInt32();
            foreach(string id in Rows.Keys)
                foreach(bool up in new[]{false,true})
                    for(int scenario=0; scenario<3; scenario++)
                    {
                        try { await Smoke(make(),id,up,scenario,hp); }
                        catch(Exception ex) { throw new InvalidOperationException($"{key} {id} up={up} fixture={scenario}",ex); }
                        total++;
                    }
            Console.WriteLine($"{key} · {Rows.Count} × 2 × 3");
            await Regression(make());
            await Growth(make());
            await Tuning(make());
            await TurnEffects(make());
            if (key=="Nano") { await NanoFollowUps(); await NanoAutoPlay(); }
            if (key=="Rin") await RinWine();
            if (key=="Uru") { await MkkRelay(); await MkkRecruits(); await MkkBreeds(); }
            if (key=="Aine") await AineTemperatures();
            if (key=="Shiori") await ShioriPayment();
        }
        Console.WriteLine($"通过 {total} 次单卡冒烟测试和 {checks} 项专项断言。");
    }

    static async Task MkkRelay()
    {
        var u=new UruKit();
        await u.Start(); await u.Begin();
        Check(u.Card("B04").Type==CardType.Attack && u.Card("B04").EnergyCost.Value==1 &&
            u.Card("B04",true).EnergyCost.Value==1,"接力出击升级前后均为 1 费攻击牌");
        // Cards target the first dummy. Leave the other one lower for automatic attacks.
        var target=u.Enemies[0];
        var other=u.Enemies[1];
        int hp=target.CurrentHp;
        other.CurrentHp=50;
        await u.Use("B04");
        Check(target.CurrentHp==hp-6-8 && other.CurrentHp==50 && u.Can("U18",false) &&
            u.SlotTitle(0).Contains("空位"),
            "接力出击对所选目标打 6 并激发唯一的攻击型打 8，清空队伍并解锁换班铃");
        await u.End();
        Check(target.CurrentHp==hp-14 && other.CurrentHp==50,"接力出击不补位，空队回合末没有自动攻击");
        await u.Begin();
        await u.Use("B04",true);
        Check(target.CurrentHp==hp-14-9 && !u.Can("U18",false) && u.SlotTitle(0).Contains("空位"),
            "空队可打升级接力出击，打 9，不计激发");

        u=new UruKit();
        await u.Start(); await u.Begin();
        await u.Use("B03"); await u.Use("C15");
        await u.Use("B04",true);
        Check(u.Damage==9+2 && u.Block==7 && u.Status.Contains("攻 守") && u.SlotTitle(2).Contains("空位") &&
            u.SlotTip(0).Contains("已激发 1 只"),"满队只激发最右侧的蓄力型，保留攻击型和护卫型的顺序");
        await u.End(); await u.Begin();
        target=u.Enemies[0]; other=u.Enemies[1];
        hp=target.CurrentHp;
        other.CurrentHp=50;
        int block=u.Block;
        await u.Use("B04");
        Check(target.CurrentHp==hp-6 && u.Block==block+5 && u.SlotTitle(0).Contains("攻击型") &&
            u.SlotTitle(1).Contains("空位") && u.Can("U18",false),
            "队伍未满时激发最右侧的护卫型，打 6 挡 5，保留攻击型");
        await u.End();
        Check(target.CurrentHp==hp-6 && other.CurrentHp==47,
            "接力出击不施加集火，留场的攻击型回合末攻击最低血量敌人");
    }

    static async Task MkkRecruits()
    {
        foreach (bool up in new[]{false,true})
        foreach (var (id,type,damage,block) in new[]{
            ("C01",CardType.Attack,up?8:5,0), ("C09",CardType.Attack,up?15:11,0),
            ("C14",CardType.Skill,0,up?7:4), ("C19",CardType.Skill,0,0)})
        {
            var u=new UruKit();
            await u.Start(); await u.Begin(); await u.Use("B04");
            await u.End(); await u.Begin();
            await u.Use(id,up);
            if (id=="C19")
                Check(u.Card(id,up).EnergyCost.Value==0 && u.discard.Any(c=>c.Id==id)==up,
                    up?"熊团子升级后仍为零费，进入弃牌堆":"熊团子零费，打出后消耗");
            await u.Use("B04");
            bool guard=id=="C09";
            Check(u.Card(id,up).Type==type && u.Damage==14+damage+14 && u.Block==block &&
                u.SlotTitle(guard?1:0).Contains("空位") && (!guard || u.SlotTitle(0).Contains("护卫型")) &&
                u.Can("U18",false),$"{Rows[id][1]}{(up?"＋":"")}补充攻击型，同回合可接力激发并解锁换班铃");
        }
    }

    static async Task MkkBreeds()
    {
        var u=new UruKit();
        await u.Start(); await u.Begin();
        Check(u.PetSlots==3 && u.SlotTitle(1).Contains("空位"),"MKK 初始槽");
        await u.Use("U15"); await u.Use("C17"); await u.Use("B03");
        Check(u.PetSlots==4 && u.SlotTip(3).Contains("获得 3 格挡") && u.SlotTip(3).Contains("获得 6 格挡") &&
            !u.SlotTip(3).Contains("伤害") && u.Me.Draws==0,
            "共鸣在场增强护卫，补给入场时尚未抽牌");
        await u.End();
        Check(u.Damage==4 && u.Block==7 && u.Me.Draws==0,"辅助型不在回合末打伤害或提前抽牌");
        await u.Begin();
        Check(u.Me.Draws==1,"补给型在场每回合多抽一张");
        await u.Use("C13"); await u.Use("C13");
        Check(u.Damage==13 && u.SlotTip(1).Contains("获得 5 格挡") && u.SlotTip(1).Contains("获得 8 格挡"),
            "共鸣型激发后变为临时三点，失去常驻一点");
        await u.Use("C13");
        Check(u.Me.Draws==3 && u.Damage==13,"补给激发立即抽二，不被信号转为伤害");
        await u.End(); await u.Begin();
        Check(u.Me.Draws==3 && u.Damage==13 && u.Block==30 && u.SlotTip(0).Contains("获得 2 格挡"),
            "临时信号覆盖回合末，下一回合不再生效，离场补给不抽牌");
        await u.Use("C13");
        Check(u.Damage==13 && u.Block==41,"护卫激发只挡 5，紧急出击另挡 6");
        u=new UruKit();
        await u.Start(); await u.Begin();
        u.Choices.Enqueue(3); await u.Use("R16");
        Check(u.SlotTip(0).Contains("造成 5 伤害") && u.SlotTip(0).Contains("造成 10 伤害"),
            "选拔赛可以选共鸣型，多个共鸣叠加");
        u.Choices.Enqueue(4); await u.Use("R16");
        Check(u.SlotTitle(1).Contains("补给型") && u.SlotTitle(2).Contains("补给型"),
            "选拔赛支持第五种，挤满后依次左移");

        u=new UruKit();
        await u.Start(); await u.Begin();
        await u.Use("C13"); await u.Use("R07"); await u.Use("R21"); await u.Use("U27");
        await u.Use("U19"); await u.Use("R25"); await u.Use("U24");
        Check(u.Damage==25 && u.Block==41 && u.SlotTip(0).Contains("获得 6 格挡") &&
              u.SlotTip(0).Contains("获得 9 格挡") && !u.SlotTip(0).Contains("伤害"),
            "护卫训练只加行动格挡，星舰护盾增强行动与激发，护卫不触发巡航");
        await u.End(); await u.Begin(); await u.Use("C13");
        Check(u.Damage==25 && u.Block==74,"护卫额外行动、回合末行动和激发都不攻击");

        u=new UruKit();
        await u.Start(); await u.Begin();
        await u.Use("C15"); await u.Use("U21");
        Check(u.Damage==0 && u.SlotTip(1).Contains("攻击力 4。"),"后排只蓄力");
        await u.Use("U22"); await u.Use("U07");
        Check(u.Damage==23 && u.Status.Contains("攻 蓄4"),
            "双星让原队首先打全体再归队，原队尾照常行动");
        await u.Use("U21"); await u.Use("U22"); await u.End();
        Check(u.Damage==40 && u.Status.Contains("攻 蓄7"),"回合末蓄力型移到队尾后不重复行动");
        await u.Begin(); await u.Use("C13"); await u.Use("U21",true);
        Check(u.Damage==82 && u.Status.Contains("蓄13"),"只有一只时每次先打全体再蓄力");
        await u.Use("C13");
        Check(u.Damage==108,"激发按当前攻击力两倍打单体");

        u=new UruKit();
        await u.Start(); await u.Begin();
        u.Choices.Enqueue(2); await u.Use("R16"); await u.Use("R25"); await u.Use("U17");
        Check(u.Damage==0 && u.Status.Contains("攻 蓄4 蓄4"),"后排蓄力不触发巡航");
        await u.Use("U22"); await u.Use("R09");
        Check(u.Damage==31 && u.Status.Contains("攻 蓄4 蓄4"),"全员出击按顺序轮转，每次实际攻击触发巡航");
        await u.Use("U22"); await u.Use("U17");
        Check(u.Damage==55 && u.Status.Contains("攻 蓄4 蓄4"),"连续两只蓄力型可接替队首各攻击一次");

        u=new UruKit();
        await u.Start(); await u.Begin();
        await u.Use("U15"); await u.Use("C15"); await u.Use("R18"); await u.Use("R08");
        Check(u.Damage==22 && u.SlotTitle(2).Contains("空位"),"飞碟返航先蓄到 5，再激发打 10 加 1 点信号");
    }

    static async Task RinWine()
    {
        var gate=new RinKit();
        await gate.Start(); // Enough wine to check HP gates independently of drinking.
        foreach(var (id,row) in Rows)
        {
            var printed=Regex.Match(row[5],@"^酿酒 (\d+)");
            var change=Regex.Match(row[6],@"^酿酒 (\d+) → (\d+)");
            int cost=printed.Success ? int.Parse(printed.Groups[1].Value) : 0;
            int upgraded=change.Success ? int.Parse(change.Groups[2].Value) : cost;
            for(int hp=1;hp<=8;hp++)
            {
                gate.Me.CurrentHp=hp;
                if(gate.Can(id,false)!=(hp>cost) || gate.Can(id,true)!=(hp>upgraded))
                    throw new InvalidDataException($"《{row[1]}》酿酒数值与出牌条件不符");
            }
        }
        static async Task<RinKit> Start(bool upgraded=false,int bonus=0)
        {
            var rin=new RinKit { EnhancedStarter=upgraded, WineBonus=bonus };
            await rin.Start();
            await rin.Begin();
            return rin;
        }
        var k=await Start();
        Check(k.Wine==6 && k.Pending==0 && k.BrewHits==0,"普通初始遗物开战有 6 红酒");
        k.Me.CurrentHp-=4;
        await k.OnHeal(-4);
        await k.Use("C01");
        Check(k.Wine==6 && k.Pending==0 && k.BrewHits==0 && !k.Me.Powers.ContainsKey("str"),
            "外来伤害不算酿酒，酿酒前的命中不能预存");
        await k.Use("U33"); await k.Use("R24");
        await k.Use("B03"); await k.Use("C13");
        Check(k.Pending==5 && k.BrewHits==1 && k.Wine==6 && k.HP==61,
            "越塔先扣 2 血并命中一段，抢身位再扣 3 血，待酿相加且段数保留");
        await k.Use("C09");
        Check(k.Pending==5 && k.BrewHits==2 && k.Wine==6,"一段群攻命中两名敌人只算一段");
        await k.Use("C01");
        Check(k.Wine==11 && k.Pending==0 && k.BrewHits==0 && k.HP==61 &&
            k.Me.Powers["tempStr"]==1 && k.Energy==5 && k.Me.Draws==2,
            "第三段把本批 5 点全转成红酒，多余段数不保留，首次酿成的能力触发一次");
        await k.Use("B03"); await k.Use("B01");
        Check(k.Pending==2 && k.BrewHits==2 && k.Wine==11,"同一回合第二批从零开始计段");
        await k.Use("B01");
        Check(k.Wine==13 && k.Pending==0 && k.HP==59 && !k.Me.Powers.ContainsKey("str") &&
            k.Me.Powers["tempStr"]==1 && k.Energy==5 && k.Me.Draws==2,
            "第二批也能酿成，初始遗物不加力量，首次酿成奖励不重复");
        await k.Use("C05"); await k.End();
        Check(k.Pending==0 && k.BrewHits==0 && k.Wine==13,"回合结束丢弃两段未酿完的酒");
        await k.Begin(); await k.Use("B01");
        Check(k.Pending==0 && k.BrewHits==0 && k.Wine==13,"下回合第一段不能补足上一批");
        await k.Use("B03"); await k.Win();
        Check(k.HP==68 && k.Wine==0 && k.Pending==0 && k.BrewHits==0,
            "胜利只回复未消费的红酒，不计本回合未酿成的部分");

        k=await Start(upgraded:true);
        await k.Use("U03");
        Check(k.Wine==11 && !k.Me.Powers.ContainsKey("str"),
            "升级初始遗物从 9 红酒开始，酿酒仍不加力量");
        await k.Use("U38");
        Check(k.Card("U38").Type==CardType.Power && k.Card("U38").EnergyCost.Value==2 &&
            k.Card("U38",true).EnergyCost.Value==1 && k.Me.Powers["str"]==3,
            "《越喝越勇》是 2 费能力牌，升级降到 1 费，已有 11 红酒时打出立即获得 3 力量");

        k=await Start();
        await k.Use("U38");
        Check(k.Wine==6 && k.Me.Powers["str"]==2,"初始 6 红酒提供 2 力量");
        await k.Use("C13");
        Check(k.Pending==3 && k.Wine==6 && k.Me.Powers["str"]==2,"3 点待酿暂不计入《越喝越勇》");
        await k.Use("C01");
        Check(k.Pending==0 && k.Wine==9 && k.Me.Powers["str"]==3,"第三段命中酿成 9 红酒，力量立即升到 3");
        await k.End(); await k.Begin();
        Check(k.Me.Powers["str"]==3,"下回合保留现有的红酒力量，不重复叠加");
        await k.Use("U36");
        Check(k.Wine==5 && k.Me.Powers["str"]==1,"《提前开瓶》花掉 4 红酒，跌两档撤回 2 力量");
        await k.Use("R17");
        Check(k.Wine==9 && k.Me.Powers["str"]==3,"《冠军的钥匙》直接获得的红酒也提供力量");
        await k.Use("U38",true);
        Check(k.Me.Powers["str"]==6,"《越喝越勇》与升级版叠加，9 红酒共提供 6 力量");
        await k.Use("R09");
        Check(k.Wine==6 && k.Me.Powers["str"]==4,"《再来一杯》花 3 红酒，两份能力各撤回 1 力量");
        await k.Use("U10");
        Check(k.Wine==4 && k.Me.Powers["str"]==2,"《火线救援》花 2 红酒，两份能力共保留 2 力量");
        await k.Use("U17");
        Check(k.Wine==2 && k.Me.Powers.GetValueOrDefault("str")==0 && k.Me.Powers["tempStr"]==2,
            "《干杯》后不足 3 红酒，撤回全部红酒力量，仍获得 2 临时力量");

        k=await Start();
        await k.Use("U38"); await k.Use("U03");
        Check(k.Wine==8 && k.Me.Powers["str"]==2,"从 6 酿到 8 红酒仍为 2 力量");
        k.Me.CurrentHp=42;
        await k.Use("R23"); await k.Use("U14");
        Check(k.Me.Powers["str"]==4 && k.Pending==2,"《开场倒数》独立增加 2 力量");
        await k.Use("U36"); await k.Use("U36");
        Check(k.Wine==0 && k.Me.Powers["str"]==2,"喝光红酒后保留《开场倒数》提供的力量");
        k=await Start();
        await k.Use("R18",true); await k.Use("B03");
        Check(k.Me.Powers["tempStr"]==3 && !k.Me.Powers.ContainsKey("str"),
            "单独打出《星沙杯决赛＋》只获得 3 临时力量");

        k=await Start();
        await k.Use("U10");
        Check(k.Wine==4 && k.Damage==36 && k.HP==70,"火线救援耗 2 红酒，每名敌人各受三段伤害");
        await k.Use("R09"); await k.Use("U17");
        Check(k.Wine==1 && k.HP==76 && !k.Me.Powers.ContainsKey("tempStr") && k.Me.Draws==3,
            "再来一杯耗 3 红酒回 6 血，剩余 1 红酒时干杯只抽牌");
        await k.Use("U10"); await k.Win();
        Check(k.Damage==60 && k.HP==77 && k.Wine==0,"缺酒时火线救援只打两段，余下 1 红酒留到战后");

        k=await Start();
        await k.Use("U03");
        Check(k.Wine==8 && k.HP==68,"单张牌内酿酒并打满三段，立即转为红酒");
        await k.Use("C18"); await k.Use("U21"); await k.Use("C03");
        Check(k.Me.Draws==4 && k.Energy==4 && k.Damage==20 && k.Wine==8,
            "8 红酒即可抽牌和回能，尚未达到 9 红酒的追击条件");
        k=await Start(upgraded:true);
        await k.Use("C03");
        Check(k.Wine==9 && k.Damage==22,"升级初始遗物开战有 9 红酒，无需治疗也能打出两段追击");
        await k.Use("R17"); await k.Use("R17",true);
        Check(k.Wine==19 && k.WineBonus==1,"两次冠军的钥匙当场各加 4 和 6 红酒，本局基础只提高 1");
        k=await Start(upgraded:true,bonus:k.WineBonus);
        Check(k.Wine==10,"升级初始遗物与本局基础红酒增量叠加");

        k=await Start();
        await k.Use("U36");
        Check(k.HP==74 && k.Wine==2 && k.discard.Any(c=>c.Id=="U36") && Rows["U36"][8]=="retain",
            "提前开瓶保留，花 4 红酒回复 4，打出后进入弃牌堆");
        await k.Use("C05");
        Check(k.Pending==2 && k.BrewHits==2 && !k.Can("U36",false) && !k.Can("U36",true),
            "2 红酒加 2 待酿仍不能开瓶");
        await k.Use("U37");
        Check(k.Damage==12+2 && k.Wine==4 && k.Pending==0 && k.Can("U36",false),
            "酒桶爆破按出牌时的 2 红酒打伤害，第三段命中才酿成另外 2 点");
        await k.Use("U37",true);
        Check(k.Damage==12+2+4 && k.Wine==4 && k.Card("U37").EnergyCost.Value==1 &&
            k.Card("U37",true).EnergyCost.Value==0,"酒桶爆破升级后免费，读取新酒量且不消耗红酒");
        await k.Use("U36",true);
        Check(k.HP==78 && k.Wine==0,"提前开瓶升级后仍花 4 红酒，回复 6 生命");

        k=await Start(bonus:1);
        await k.Use("R10"); await k.Use("C13"); // 62 HP, 7 wine and 8 pending.
        await k.Use("R26");
        Check(k.HP==65 && k.Wine==7 && k.Pending==8 && !k.discard.Any(c=>c.Id=="R26"),
            "天使佳酿消耗自身，7 红酒回复 3，保留红酒且不计待酿");
        await k.Use("R26",true);
        Check(k.HP==70 && k.Wine==7,"天使佳酿升级后按 75% 向下取整，7 红酒回复 5");
        await k.Use("U36"); await k.Win();
        Check(k.HP==77 && k.Wine==0,"开瓶先回 4，胜利只回剩下的 3，佳酿不扣战后回复");

        k=await Start(bonus:1);
        await k.Use("U10"); await k.Use("U36"); // 1 wine.
        await k.Use("R26"); await k.Use("R26",true);
        Check(k.Wine==1 && k.HP==74 && k.Status.Contains("醉酒 1 次"),
            "只剩 1 红酒时两版佳酿均取整为 0，不触发额外回血");

        k=await Start();
        k.Me.CurrentHp=k.MaxHP;
        await k.End(); await k.Begin();
        await k.Use("U29"); await k.Use("U30");
        await k.Use("U17"); await k.Use("R09"); await k.Use("R17"); await k.Use("R27");
        Check(k.Wine==10 && k.Damage==4 && k.Block==0 && k.Me.Draws==4,
            "满血时干杯与再来一杯不饮酒，单纯获得红酒也不算回血，醉酒扫射只打一段");
        await k.Use("U36"); await k.Use("R26");
        await k.OnHeal(3); await k.OnHeal(0);
        Check(k.Wine==6 && k.HP==k.MaxHP && k.Block==8 && k.Me.Draws==5 && k.Status.Contains("醉酒 3 次"),
            "满血开瓶仍支付 4 红酒，开瓶、佳酿和外部治疗各计一次，触发首次抽牌和前两次格挡");
        await k.Use("R27");
        Check(k.Damage==4+4*4,"醉酒扫射按满血治疗次数额外打三段");
        await k.Use("R03");
        Check(k.Damage==4+4*4+12*2,"满血治疗没有实际回复量，不增加满场欢呼的伤害");

        k=await Start();
        k.Me.CurrentHp=30;
        await k.Use("R15"); // Two heals on a single card.
        k.Me.CurrentHp+=3; await k.OnHeal(3);
        await k.Use("R11"); await k.Use("R11");
        for (int i=0;i<4;i++) { await k.End(); await k.Begin(); }
        Check(k.HP==57 && k.Status.Contains("醉酒 0 次"),"两张庆功宴各回三次，第四个回合醉酒清零");
        await k.Use("C13"); await k.Use("R27",true);
        Check(k.Damage==5*(1+2+1+6) && k.Wine==9 && k.Pending==0,
            "醉酒扫射＋累计包扎两次、外部一次和延迟六次回血，打十段并完成新一批酿酒");

        k=await Start();
        k.Me.CurrentHp=k.MaxHP;
        await k.Use("R11"); await k.End();
        await k.OnHeal(3);
        await k.Begin(); await k.Use("R27");
        Check(k.Damage==12 && k.Status.Contains("醉酒 1 次"),
            "回合外满血治疗也累计，回合开始的延迟治疗单独触发醉酒");
        await k.Win();
        Check(k.HealingCount==2,"战后红酒不计入本场回血次数");
    }

    static async Task AineTemperatures()
    {
        // Reading a counter or mentioning a keyword in a passive effect does
        // not grant it. Check every printed clause against all four positions.
        foreach (var (id,row) in Rows)
        {
            bool cold=row[5].Contains("冷冻："), hot=row[5].Contains("炙热：");
            if (AineKit.Edges(id,0,3)!=(cold,false) || AineKit.Edges(id,1,3)!=(false,false)
                || AineKit.Edges(id,2,3)!=(false,hot) || AineKit.Edges(id,0,1)!=(cold,hot))
                throw new InvalidDataException($"《{row[1]}》冷热词条与手牌位置不符");
        }
        Check(AineKit.Edges("",0,1)==(false,false),"爱音全部牌的冷热词条与位置匹配，外来牌不触发");

        static async Task<AineKit> Start()
        {
            var k=new AineKit();
            await k.Start(); await k.Begin();
            return k;
        }
        var a=await Start();
        a.hand.Add(a.Card("B01"));
        await a.Use("B02"); await a.Use("B01",at:1);
        await a.Use("C02"); await a.Use("C01",at:1);
        await a.Use("C18");
        Check(a.Block==5 && a.Damage==20 && a.EnemyPower("weak")==0 && a.Me.Draws==2
            && a.Status.StartsWith("冷冻 0 · 炙热 0") && a.Status.Contains("温差×"),
            "打击、防御和放错位置的单词条牌只结算基础效果，最左侧的补货不算中间");
        a.hand.Add(a.Card("B02"));
        await a.Use("B04",at:1); await a.Use("C18",at:1);
        Check(a.Block==5 && a.Damage==29 && a.Me.Draws==5 && a.Status.StartsWith("冷冻 0 · 炙热 0"),
            "中间的两面煎不触发任一词条，补货仍多抽一张");

        a=await Start();
        a.Choices.Enqueue(1);
        await a.Use("B04");
        Check(a.Damage==13 && a.Block==4 && a.Choices.Count==1 && a.Status.Contains("温差√"),
            "仅剩两面煎时同时触发冷冻和炙热，直接制造温差且不弹选择");
        await a.Use("R15",true);
        Check(a.Me.Draws==3 && a.Energy==4 && a.Status.StartsWith("冷冻 2 · 炙热 2"),
            "独张火候正好＋抽三张并回一点能量，保留已有冷热次数");

        a=await Start();
        await a.Use("U29"); await a.Use("U34");
        for (int i=0;i<4;i++) await a.Use("B04");
        Check(a.Damage==62 && a.Block==21 && a.Status.StartsWith("冷冻 4 · 炙热 4"),
            "冷热次数不限，同回合的温差群伤与格挡只发动一次");
        await a.Begin(); await a.Use("B04");
        Check(a.Damage==85 && a.Block==30 && a.Status.StartsWith("冷冻 1 · 炙热 1"),
            "下回合重置冷热次数，重新触发温差能力");

        a=await Start();
        await a.Use("R10"); await a.Use("B04");
        Check(a.Damage==37 && a.Block==4,"添火 12 使两面煎打 21 再打 16，格挡不变");
        await a.Use("B04");
        Check(a.Damage==50,"整张牌只消耗一次添火，下一张两面煎恢复原伤害");

        a=await Start();
        await a.Use("U31"); await a.Use("C03");
        await a.Use("U03",at:a.hand.Count);
        Check(a.Damage==7+20*3,"蒜香黄油与大火收汁的添火叠加，炭烤双串三段各打 20");

        a=await Start();
        a.hand.Add(a.Card("B01"));
        await a.Use("C13"); await a.Use("R10");
        await a.Use("R05",at:a.hand.Count);
        Check(a.Damage==(25+18)*2,"添火同时加强滚油泼面对全体的两次伤害");

        a=await Start();
        a.hand.Add(a.Card("B01"));
        await a.Use("R10"); await a.Use("U03"); await a.Use("C17",at:a.hand.Count);
        await a.Use("U03",at:a.hand.Count);
        Check(a.Damage==7*2+19*3,"未触发炙热的炭烤双串和炙热技能都会保留添火");

        foreach(bool up in new[]{false,true})
        {
            a=await Start();
            await a.Use("B03",up); await a.Use("C13",up); await a.Use("C19",up);
            Check(a.Block==(up?28:20), "未冷藏、无温差时锅铲和两张防御过渡牌的格挡"+(up?"+":""));
            await a.Use("C06",up); await a.Use("C09",up);
            // The two training targets both receive the area attack.
            Check(a.Damage==(up?41:30), "无炙热和温差时群攻与铁板烧的基础伤害"+(up?"+":""));
            await a.Use("C10",up); await a.Use("C12",up);
            Check(a.Damage==(up?65:49), "撒胡椒两段和试味基础伤害"+(up?"+":""));
            await a.Use("B04",up);
            int before=a.Damage;
            await a.Use("C06",up); await a.Use("C09",up);
            Check(a.Damage-before==(up?57:46), "触发温差和炙热后两张攻击牌的总伤害保持不变"+(up?"+":""));
        }

        // Each newly keyworded card has three outcomes: off edge, on edge,
        // and on edge with a first contrast. A filler keeps the edges apart.
        foreach (string id in new[]{"C07","U11","R03","U06","U16","U22"})
        {
            bool hot=id is "C07" or "U11" or "R03";
            for (int mode=0;mode<3;mode++)
            {
                a=await Start();
                a.hand.Add(a.Card("B01"));
                if (mode==2) await a.Use(hot?"C01":"C02",at:hot?0:1);
                int before=a.Damage;
                await a.Use(id,at:(mode>0)==hot ? 1 : 0);
                if (id=="U11") await a.Use("C02",at:1);
                int dealt=a.Damage-before;
                bool valid=id switch
                {
                    "C07" => dealt==8 && a.Me.Draws==mode,
                    "U11" => dealt==25+4*mode,
                    "R03" => dealt==9*(mode+1),
                    "U06" => dealt==(mode==0?4:mode==1?7:11),
                    "U16" => a.Me.Draws==(mode==0?2:3) && a.Energy==(mode==2?4:3),
                    "U22" => a.Block==8 && a.Me.Draws==(mode==0?0:1) && a.hand.Single().Retained==(mode==2),
                    _ => false
                };
                Check(valid,$"《{Rows[id][1]}》{new[]{"非对应侧","触发词条","首次制造温差"}[mode]}");
            }
        }
    }

    static async Task NanoFollowUps()
    {
        var k = new NanoKit();
        await k.Start(); await k.Begin();
        bool Only(params string[] ids) => Rows.Keys.Where(k.HasPreviousBonus).ToHashSet().SetEquals(ids);

        Check(Only(),"菜羽开局没有上一张牌，交替牌不亮黄");
        await k.Use("B01");
        Check(Only("C15","U22"),"攻击后满足白键和慢半拍的上张牌条件");
        await k.PlayAt(0);
        Check(Only("C03","C09","U05","U11","R06"),"交换位置算技能，满足五张攻击的上张牌条件");
        int before=k.Damage;
        await k.Use("C09");
        Check(k.Damage-before==12 && k.Me.Draws==1 && Only("C15","U22"),
            "八分音符触发额外蝠击和抽牌，提示切回技能");
        await k.Use("C15");
        Check(k.Me.Draws==2 && k.HasPreviousBonus("R06"),"白键抽牌后交替三次，一气呵成可追加第五段");
        before=k.Damage;
        await k.Use("R06");
        Check(k.Damage-before==25,"亮黄的一气呵成计入自身交替，打满五段");
        await k.Use("U27");
        Check(Only(),"能力牌中断上一张攻击的提示");
        await k.Use("B02");
        Check(Only("C03","C09","U05","U11"),"交替四次后上张是技能，一气呵成已封顶，其他攻击仍亮黄");
        before=k.Damage;
        await k.Use("R06");
        Check(k.Damage-before==25 && Only("C15","U22"),"已封顶的一气呵成仍打五段，并能衔接技能");
        await k.End(); await k.Begin();
        Check(Only(),"新回合清除上回合最后一张攻击的提示");
        await k.Use("B02");
        Check(k.HasPreviousBonus("R06"),"新回合交替计数归零，技能后的一气呵成重新亮黄");
    }

    static async Task NanoAutoPlay()
    {
        var k = new NanoKit();
        var auto = new CardPlay(IsAutoPlay:true);
        await k.Start(); await k.Begin();
        await k.Use("R22"); await k.Use("U33"); // 双钢琴、节拍练习
        await k.Use("B02");
        await k.Use("C03", play:auto);
        Check(k.Damage==10 && k.Energy==4 && k.Price("U06",2)==1,
            "防御接自动黑键，打 3＋3＋4，首次交替回能并给急板减 1 费");
        Check(k.HasPreviousBonus("C15") && !k.HasPreviousBonus("C03"),
            "自动攻击后白键亮黄，黑键不再亮黄");
        await k.Use("C03", play:auto with { IsFirstInSeries=false });
        Check(k.Damage==13 && k.Energy==4 && !k.Can("R17",false) && k.Me.Draws==0,
            "同类重放的黑键只打 3，不重复触发交替与蝠击");
        await k.Use("C15", play:auto);
        Check(k.Me.Draws==2 && k.Energy==5 && k.Price("U06",2)==0 && k.Can("R17",false),
            "自动攻击接自动白键，第二次交替共抽 2 张、回 1 能量，急板免费，可打最后一个和弦");
        await k.Use("C15", play:auto);
        Check(k.Me.Draws==2 && !k.HasPreviousBonus("C15"),"连续自动打两张白键，第二张不再抽牌");
        int before = k.Damage;
        await k.Use("R06");
        Check(k.Damage-before==20 && k.Energy==5,
            "自动技能接手动一气呵成，计入第三次交替打四段，双钢琴不再回能");
        await k.Use("U27", play:auto);
        Check(!k.HasPreviousBonus("C15"),"自动能力牌打断交替并清除白键金边");
        await k.Use("C15", play:auto);
        Check(k.Me.Draws==2,"自动能力牌后的白键不抽牌");
        await k.End(); await k.Begin();
        Check(k.Price("U06",2)==2 && !k.Can("R17",true) && !k.HasPreviousBonus("C03"),
            "新回合清除上回合的自动出牌记录和交替次数");
        before = k.Damage;
        await k.Use("C03", play:auto);
        Check(k.Damage-before==3 && k.Energy==3,"回合首张自动黑键没有交替奖励");
        await k.Use("C15");
        Check(k.Damage-before==8 && k.Me.Draws==3 && k.Energy==4,
            "自动黑键接手动白键触发本回合首次交替，后蝠打 5");

        // The outer skill finishes after the attack it plays.
        var nested = new NanoKit();
        await nested.Start(); await nested.Begin();
        var skill = new CardPlay();
        nested.BeginCard(skill, CardType.Skill);
        nested.BeginCard(auto, CardType.Attack);
        await nested.Use("C03", play:auto);
        await nested.Use("B02", play:skill);
        Check(nested.Damage==10 && nested.Price("U06",2)==1 && nested.HasPreviousBonus("C15"),
            "技能带出自动黑键，即使外层技能最后结算也只交替一次，上张牌仍是攻击");
    }

    static async Task ShioriPayment()
    {
        static async Task<ShioriKit> Begin(bool enhanced = false)
        {
            var k = new ShioriKit { EnhancedStarter=enhanced };
            await k.Start(); await k.Begin();
            return k;
        }
        var s=new ShioriKit();
        await s.Start();
        Check(s.Status.Contains("困意 6/12"),"开战时麦克风已提供 6 层困意");
        await s.Begin();
        Check(s.Status.Contains("困意 6/12"),"首回合不额外增加困意");
        await s.Use("U32");
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 8/12") && s.Me.Draws==1,
            "第二回合先累积到 8 层困意，再触发留声机抽牌");
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 10/12"),"第三回合累积到 10 层困意");
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 12/12"),"第四回合达到 12 层困意");
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 12/12"),"跨回合累积不超过 12 层");
        await s.Use("B04");
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 2/12") && !s.CanTriggerPayment("B04",false),
            "清空困意后下一回合只得 2 层，暂不触发伤害释梦");
        await s.Use("U28"); await s.Use("U28",true);
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 7/12"),"自动续播和升级版合计追加 3 层，麦克风仍加 2 层");
        s=await Begin(true);
        Check(s.Status.Contains("困意 9/12"),"升级麦克风开战额外获得 3 层");
        await s.End(); await s.Begin();
        Check(s.Status.Contains("困意 11/12"),"升级麦克风第二回合仍只增加 2 层");
        s=new ShioriKit();
        await s.Start(); await s.Use("B04"); await s.Begin();
        Check(s.Damage==20 && s.Status.Contains("困意 0/12"),
            "开战效果提前消耗 6 层后，首回合不会再次发放困意");

        // Damage includes both targets. Each spender starts at its exact threshold.
        (string Id, int Damage, int Block)[] attacks = [
            ("B04",14,0), ("C06",24,7), ("C11",9,0), ("U01",24,0),
            ("U07",16,0), ("R01",32,0), ("R04",15,0)
        ];
        foreach (var (id, damage, block) in attacks)
        {
            var k=await Begin();
            await k.Use("B04"); await k.Use("U20");
            Check(!k.CanTriggerPayment(id,false) && !k.CanTriggerPayment(id,true),
                $"2 层时《{Rows[id][1]}》不触发释梦");
            await k.Use("C18");
            int before=k.Damage;
            bool ready=k.CanTriggerPayment(id,false) && k.CanTriggerPayment(id,true);
            await k.Use(id);
            Check(ready && k.Status.Contains("困意 0/12") && k.Damage-before==damage
                && k.Block==block+6 && k.Energy==4 && k.discard.Any(c=>c.Id==id),
                $"3 层时《{Rows[id][1]}》自动释梦，结算暖手，同回合不重复返能");
        }

        s=await Begin();
        Check(Rows.Keys.Where(id=>s.CanTriggerPayment(id,false)).ToHashSet()
            .SetEquals(attacks.Select(a=>a.Id).Concat(["U22","R17"])),
            "6 层时可以触发伤害、格挡和能量释梦，不能催眠");
        Check(Rows.All(pair=>Regex.IsMatch(pair.Value[5],@"释梦 [36]：")==s.CanTriggerPayment(pair.Key,false)),
            "伤害和辅助牌显示释梦门槛，已释梦不重复清空");
        await s.Use("C03"); await s.Use("C10"); await s.Use("C14"); await s.Use("U12"); await s.Use("U23");
        Check(s.Status.Contains("困意 6/12") && s.Energy==3 && s.Damage==26 && s.Block==21,
            "熟睡、早安闹钟、放轻声音、蘑菇伞和听到睡着只检查困意，保留层数");
        await s.Use("U22");
        Check(s.Status.Contains("困意 0/12") && s.Block==45 && s.Energy==4,"月光护罩 6 层释梦");
        await s.Use("C13",true); await s.Use("U22");
        Check(s.Status.Contains("困意 5/12") && s.Block==57 && !s.Can("R17",false),
            "5 层时月光护罩只给基础格挡，梦境剪辑不可打出");
        s=await Begin();
        await s.Use("R17");
        Check(s.Status.Contains("困意 0/12") && s.Energy==6 && s.Me.Draws==1,"梦境剪辑 6 层释梦");

        string[] sleep = ["B03","C16","U10","U13","U18","R09","R11","M05"];
        foreach (string id in sleep)
        {
            var k=await Begin();
            if (id=="U18")
            {
                Check(!k.Can(id,false),"换一边睡仍需已有敌人入眠");
                await k.Use("C13"); await k.Use("B03");
                await k.Use("C13"); await k.Use("C13");
            }
            int energy=k.Energy;
            bool ready=k.CanTriggerPayment(id,false) || k.CanTriggerPayment(id,true);
            await k.Use(id);
            Check(!ready && k.Status.Contains("困意 9/12") && k.Energy==energy &&
                k.Can("U14",false)==(id=="U18") && k.CanTriggerPayment(id,false) && k.CanTriggerPayment(id,true),
                $"6 层时《{Rows[id][1]}》只补 3 层，不连锁催眠");
            k.Choices=new([0]);
            await k.Use(id);
            Check(k.Status.Contains("困意 0/12") && k.Can("U14",false)
                && k.Energy==4 && k.Choices.Count==(id=="U18" ? 0 : 1)
                && k.discard.Any(c=>c.Id==id)==(Rows[id][8]!="exhaust")
                && k.Status.Contains("2入眠")==(id is "R09" or "U18"),
                $"9 层时《{Rows[id][1]}》自动释梦并使对应目标入眠");
        }

        s=await Begin();
        await s.Use("U20"); await s.Use("C16",true);
        Check(s.Status.Contains("困意 11/12") && !s.Can("U14",false) && s.Me.Draws==2,
            "8 层时升级安静一点获得 3 层、抽 2 张牌，不重新检查入眠");
        await s.Use("C16"); await s.Use("R12");
        await s.Use("B03"); await s.Use("U10");
        Check(s.Status.Contains("困意 12/12") && s.Block==12 && s.Damage==11 && s.Me.Draws==3,
            "安静一点抽 1 张牌，晚安和温柔一击指向已入眠目标时保留困意");
        s.Choices=new([0]);
        await s.Use("U13"); await s.Use("R12");
        Check(s.Choices.Count==0 && s.Status.Contains("2入眠") && s.Me.Draws==4,
            "安眠曲可改选仍能入眠的敌人");
        Check(sleep.All(id=>!s.CanTriggerPayment(id,true)) && s.CanTriggerPayment("B04",false)
            && !s.Can("R09",false) && !s.Can("R11",false) && !s.Can("U18",false),
            "已无有效目标时催眠牌不亮黄，纯催眠牌不可打出");
        await s.Use("B04");
        Check(s.Damage==43 && s.Energy==4 && s.Status.Contains("困意 0/12"),
            "枕头重击清空全部 12 层，同回合多次释梦只返一次能量");
    }

    static async Task TurnEffects(Kit k)
    {
        if (k is OtoKit) k.Gold=160;
        await k.Start();
        await k.Begin();
        async Task Next()
        {
            await k.End();
            k.Me.Block=0;
            await k.Begin();
        }
        switch (k)
        {
            case NanoKit:
                await k.Use("U26"); await k.Use("U26",true);
                await k.Use("R20"); await k.Use("C14"); await k.Use("C14");
                Check(k.Block==28 && k.Me.Draws==2 && k.Energy==3,
                    "长休止立即挡 12 和 16，两次松手只抽出各自的 1 张");
                await Next();
                Check(k.Block==16 && k.Me.Draws==3 && k.Energy==4,
                    "两次长休止延迟格挡相加，两只蝠离场只奖励一次抽牌和能量");
                await Next();
                Check(k.Block==0 && k.Me.Draws==3 && k.Energy==3,"单次延迟奖励结算后清除");
                break;
            case KomoriKit:
                await k.Use("R25"); await k.Use("R25",true);
                Check(!k.Me.Powers.ContainsKey("str"),"宅家训练打出时不立即加力量");
                await Next(); await k.Use("B03");
                Check(k.Me.Powers["str"]==2 && k.Damage==12,
                    "两张宅家训练在下回合加 2 力量，小森先加力量再乘 1.5");
                await Next(); await k.Use("B01");
                Check(k.Me.Powers["str"]==4 && k.Damage==27,"宅家训练持续叠加力量");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                await k.Use("R25"); await k.Use("R25",true,at:1);
                k.Choices.Enqueue(1); await k.Use("U23");
                await k.Use("C01"); await k.Use("C02",at:1);
                await k.Use("R14",true);
                Check(k.Me.Draws==0 && k.Energy==3,"超大份与下厨预告不提前发放奖励");
                k.deck.AddRange([k.Card("B01"),k.Card("B02"),k.Card("C01"),k.Card("C02")]);
                await Next();
                Check(k.Block==13 && k.Me.Draws==2 && k.hand.Count==3 && k.Energy==4,
                    "超大份叠加抽 2，温差后的备用冷柜加 13 格挡，下厨预告加 1 能量");
                await Next();
                Check(k.Block==0 && k.Me.Draws==4 && k.hand.Count==5 && k.Energy==3,
                    "超大份持续抽牌，备用冷柜与下厨预告只结算一次");
                break;
            case OtoKit:
                await k.Use("R25",true);
                await k.Use("U17");
                await Next();
                Check(k.Me.Draws==2 && k.Energy==3,"不加购预售券，守财奴下回合抽 2");
                k.Choices.Enqueue(1);
                await k.Use("U17");
                await Next();
                Check(k.Gold==156 && k.Me.Draws==2 && k.Energy==4,"加购预售券，下回合多 1 能量且不触发守财奴");
                break;
            case ShioriKit:
                await k.Use("R22"); await k.Use("R12");
                await Next();
                Check(k.Energy==4,"月月庆生在满困意的下回合多给 1 能量");
                await k.Use("B04");
                await Next();
                Check(k.Energy==3,"清空困意后月月庆生不重复发放能量");
                break;
        }
    }

    // These are isolated checks on the printed numbers. The engine tests
    // separately exercise the same interactions with the game's combat rules.
    static async Task Tuning(Kit k)
    {
        if(k is OtoKit) k.Gold=240;
        await k.Start();
        await k.Begin();
        switch(k)
        {
            case NanoKit:
                await k.Use("C14"); await k.Use("C16"); await k.Use("R02");
                Check(k.Damage==38 && k.Block==7 && k.Me.Draws==2,"归队后的合奏对两名敌人分别造成 21 和 17");
                await k.End();await k.Begin();
                int damage=k.Damage;
                await k.Use("C08");
                Check(k.Damage-damage==26,"双蝠齐唱对两个敌人各打 13");
                await k.Use("U27"); await k.Use("C14");
                Check(k.Damage-damage==42,"返场券在本轮首次离场时每人再打 8");
                await k.End();await k.Begin();
                Check(k.Status.Contains("后蝠 2 /"),"第一幕自动补一只 2 血蝠");
                break;
            case KomoriKit komori:
                await k.Use("C01");await k.Use("B04");await k.Use("R01");
                Check(k.Damage==30 && k.Block==9 && komori.Switches==2,
                    "小森登场打 12，回古守挡 9，两次变身后再次出道打 18");
                await k.Use("B02");
                Check(k.Block==17 && komori.TempDex==3,"切回古守的 3 临时敏捷持续到回合结束");
                await k.Begin();await k.Use("B02");
                Check(k.Block==22 && komori.TempDex==0,"下回合临时敏捷清零，普通防御挡 5");
                await k.Use("C07");await k.Use("U06");
                Check(k.Damage==43 && komori.Switches==3,"磨牙先切小森，5×1.5 向下取整，重复切入不计数");
                await k.Use("U15");
                Check(k.Status.StartsWith("古守") && k.Block==32 && komori.TempDex==3,
                    "换下外套先切回古守再获得 10 格挡");
                break;
            case RinKit:
                k.Me.CurrentHp=79;
                await k.Use("C12");
                Check(k.Damage==15 && k.HP==80 && k.Me.Draws==1,"急救演练只回 1 点也能追打 6");
                await k.Use("C12");await k.Use("U17");
                Check(k.Damage==30 && k.Me.Draws==3 && !k.Me.Powers.ContainsKey("tempStr"),"满血急救演练仍追击，干杯只抽牌");
                await k.Use("R03");
                Check(k.Damage==58,"满场欢呼只计算实回的 1 点，不计算溢出");
                await k.Begin();
                k.Me.CurrentHp=40;
                await k.Use("C07"); await k.Use("C17");
                Check(k.EnemyPower("vulnerable")==1 && k.EnemyPower("weak")==2 && k.Block==17,
                    "莽宫莽形态下拉开距离和伏低都生效");
                await k.Use("U06"); await k.Use("U11"); await k.Use("U17");
                Check(k.Damage==97 && k.HP==47 && k.Block==27 && k.Me.Powers["tempStr"]==2,
                    "退出莽宫莽形态后掩体按本回合实际回血结算");
                k.Me.CurrentHp=30;
                for(int i=0;i<3;i++)await k.Use("C15");
                await k.Use("R03");
                Check(k.Damage==185,"满场欢呼的额外伤害每名敌人至多 32");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                await k.Use("C03",at:1); await k.Use("C17",at:1); await k.Use("B01",at:1);
                Check(k.Damage==13,"隔热垫和最右侧打击都不消耗炙热攻击加成");
                await k.Use("C02",at:1);
                Check(k.Block==11 && k.Damage==39 && k.Me.Draws==2,
                    "第三次炙热时十二倍蒜香获得大火收汁的加成");
                await k.Begin();await k.Use("U05",at:1);
                Check(k.EnemyPower("vulnerable")==2,"炸蒜片触发炙热后施加两层易伤");
                await k.Begin(); await k.Use("U28",at:1);
                int prevBlock=k.Block, prevDamage=k.Damage;
                await k.Begin();await k.Use("U21",at:1);await k.Use("C17",at:1);await k.Use("U17",at:1);
                Check(k.Block-prevBlock==30 && k.EnemyPower("weak")==2 && k.Damage-prevDamage==26,
                    "第二次炙热触发油锅起火，锅盖读取两次炙热");
                prevDamage=k.Damage;
                await k.Use("C09",at:1);
                Check(k.Damage-prevDamage==28 && k.Status.Contains("炙热 2"),
                    "锅盖、铁板烧只读取炙热，打在右侧也不增加次数");
                break;
            case OtoKit:
                await k.Use("U01");
                Check(k.Damage==15,"六鳞龙王点兵打五次");
                await k.Use("U30");await k.Use("U34");await k.Use("R19");
                await k.Begin();await k.Use("C03");await k.Use("C03");
                Check(k.Block==13 && k.Me.Powers["dex"]==2,"六鳞提供 2 敏捷，保险 3、龙鳞甲 6、鳞片反光只给 4");
                var partial=await Dragon(120);
                await partial.Use("U30");await partial.Use("U34");await partial.Use("R19");
                partial.Choices.Enqueue(1); await partial.Use("B03");
                await partial.Begin();await partial.Use("C03");
                Check(partial.Block==10 && partial.Me.Powers["dex"]==1,
                    "加购不会点亮新鳞或额外获得格挡");
                break;
            case UruKit:
                await k.Use("C01");await k.Use("C15");await k.Use("C06");await k.End();
                Check(k.Damage==17 && k.Block==3 && k.Status.Contains("蓄7"),
                    "蓄力型提前行动和回合末行动各长 3");
                break;
            case ShioriKit:
                await k.Use("C19");await k.Use("C13");await k.Use("C03");
                Check(k.Block==4 && k.Damage==15 && k.Status.Contains("困意 9/12"),"晚间点心已有 6 层不补，熟睡打 15 且不消耗");
                await k.Use("B03");await k.Use("C04");
                Check(k.Damage==21 && k.Status.Contains("困意 2/12"),"入眠后捏捏耳朵打两次并补 2 层困意");
                break;
        }
    }

    static async Task Regression(Kit k)
    {
        await k.Start();
        await k.Begin();
        switch(k)
        {
            case NanoKit nano:
                Check(k.hand.Single().Id=="T01","每回合抽牌后生成交换位置");
                Check(nano.Hairstyle==NanoKit.HairPose.Full && nano.FrontSprite==0,
                    "双蝠在场，左右发束同时抬起");
                await k.Use("B03"); await k.PlayAt(0);
                Check(k.Status.Contains("前蝠 3 · 后蝠 6") && k.hand.Count==0 && !k.discard.Any(c=>c.Id=="T01"),
                    "交换位置调换两只蝠并消耗自身");
                Check(nano.Hairstyle==NanoKit.HairPose.Full && nano.FrontSprite==1,
                    "交换位置只移动牵丝蝠，不触发离场发型");
                Check(nano.Preview(5,DamagePreviewTiming.None)==2,"前蝠最多拦 3 点");
                await nano.Absorb();
                Check(nano.Preview(7,DamagePreviewTiming.None)==1 && !k.Can("T01",false),
                    "后蝠补位，单蝠时不能换位");
                Check(nano.Hairstyle==NanoKit.HairPose.FrontGone && nano.FrontSprite==0 && nano.FrontOnLeft,
                    "前蝠挡刀离场后右侧发束垂下，后蝠在左侧补位");
                await nano.Absorb();
                Check(nano.Hairstyle==NanoKit.HairPose.BothGone,
                    "连续两次击倒，前后蝠均离场");
                await k.End(); await k.Begin();
                Check(nano.Hairstyle==NanoKit.HairPose.RearGone && !nano.FrontOnLeft,
                    "双蝠离场后回合开始只补前蝠，右侧发束抬起");
                await k.Use("C07");
                Check(nano.Hairstyle==NanoKit.HairPose.Full,"补齐两只蝠后两侧发束同时抬起");
                k.Choices.Enqueue(1); await k.Use("C14");
                await k.Use("B03");
                Check(nano.Hairstyle==NanoKit.HairPose.RearGone,
                    "主动送走后蝠，单独治疗前蝠不会抬起左侧发束");
                k.Choices.Enqueue(1); await k.Use("B03");
                await k.Use("C14");
                Check(nano.Hairstyle==NanoKit.HairPose.FrontGone,"主动送走前蝠后只有右侧发束垂下");
                await k.End(); await k.Begin();
                await k.Use("U15");
                nano.Preview(99,DamagePreviewTiming.None); await nano.Absorb();
                Check(nano.Hairstyle==NanoKit.HairPose.Full,"免死保留 1 血时不切换发型");
                await k.Use("U31");
                nano.Preview(99,DamagePreviewTiming.None); await nano.Absorb();
                Check(nano.Hairstyle==NanoKit.HairPose.Full && k.Can("T01",false),
                    "首次离场立即召回时两侧发束都抬起");
                break;
            case KomoriKit komori:
                Check(k.hand.Single().Id=="T03" && k.hand[0].EnergyCost.Value==1,
                    "开局获得一张 1 费翻面");
                await k.Use("B02"); await k.PlayAt(0); await k.Use("B01");
                Check(k.Block==5 && k.Damage==9 && komori.Unblocked(10)==10 && k.Status.StartsWith("小森"),
                    "古守初始防御挡 5，小森攻击乘 1.5，承伤保持原值");
                await k.Use("U07"); await k.Use("C11");
                Check(k.Damage==9+7*2+13*2,"小森的每段和每个群攻目标分别结算倍率");
                await k.Use("C04"); await k.Use("B03"); await k.Use("B04"); await k.Use("U06");
                Check(k.Damage==76 && komori.Switches==5 && k.hand.Single(c=>c.Id=="T04").Exhaust &&
                    k.Status.StartsWith("小森 · cup值 0/5"),"满五次变身只生成企鹅登场，等待玩家主动打出");
                await k.PlayAt(k.hand.FindIndex(c=>c.Id=="T04"));
                Check(k.Status.StartsWith("企鹅") && !k.Can("T03",false) && !k.Can("T04",false)
                    && komori.Slippery==3 && komori.Triple==1,"企鹅锁定本回合形态，获得三层滑溜和一次超巨化");
                Check(komori.Unblocked(0)==0 && komori.Slippery==3 &&
                    komori.Unblocked(8)==1 && komori.Unblocked(1)==1 && komori.Unblocked(12)==1 &&
                    komori.Unblocked(7)==7,"滑溜只消耗在实际穿透格挡的前三段");
                await k.PlayAt(k.hand.FindIndex(c=>c.Id=="T02")); await k.Use("T02");
                Check(k.Me.Draws==1 && komori.Triple==1,"企鹅的首张肉肉掩护抽牌，技能保留超巨化");
                await k.Use("U03"); await k.Use("B03");
                Check(k.Damage==76+11*2*3+6 && komori.Triple==0 && k.Status.StartsWith("企鹅"),
                    "超巨化覆盖整次多段攻击，下一张恢复原伤害，企鹅期间不切小森");
                break;
            case RinKit rin:
                await k.Use("B03"); await k.Use("C01");
                Check(k.HP==68 && rin.Wine==8 && !k.Me.Powers.ContainsKey("str"),
                    "普通初始遗物酿酒 2 不加力量，命中三段转为 2 红酒");
                await k.Win();
                Check(k.HP==76 && rin.Wine==0,"胜利后消耗剩余 8 红酒回复生命");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                await k.Use("B04"); await k.Use("B04",at:1);
                Check(k.Damage==22 && k.Block==4,"两面煎左侧获得 4 格挡，右侧追加 4 伤害");
                k.EnhancedStarter=true;
                await k.Begin();
                k.hand.Add(k.Card("B02"));
                k.Choices=new([0,1]);
                await k.PlayAt(1);
                Check(k.hand.Select(c=>c.Id).SequenceEqual(["B02","B01"]) && !k.discard.Any(c=>c.Id=="T01"),
                    "升级料理台生成转盘，可把最左牌移到最右并消耗自身");
                break;
            case UruKit uru:
                await k.Use("B03");
                Check(uru.SlotTitle(0).Contains("攻击型") && uru.SlotTip(0).Contains("造成 3 伤害") &&
                    uru.SlotTip(1).Contains("获得 2 格挡") && uru.SlotTip(1).Contains("获得 5 格挡"),
                    "MKK 提示按队列顺序预报伤害和护卫格挡");
                await k.End();
                Check(k.Damage==3 && k.Block==6,"攻击型与护卫型回合末自动行动");
                break;
            case ShioriKit:
                await k.Use("C13",true); await k.Use("B04");
                Check(k.Damage==30 && k.Can("U13",false) && k.Energy==4 && k.Status.Contains("困意 0/12"),"清空 11 层困意追加 22 点并返 1 能量，安眠曲仍可补层");
                break;
            case OtoKit: await Oto(); break;
            default: throw new NotSupportedException(k.GetType().Name);
        }
    }

    static async Task Growth(Kit k)
    {
        await k.Start();
        await k.Begin();
        switch(k)
        {
            case NanoKit nano:
                await k.Use("B02"); await k.Use("B01");
                Check(k.Damage==10 && nano.Preview(9,DamagePreviewTiming.None)==5,
                    "首次交替两只各加 1 血，后蝠出击");
                await nano.Absorb();
                await k.Use("C02");
                Check(k.Damage==26 && !k.Status.Contains("蝠击 +"),"前蝠离场，空拍按基础蝠击结算");
                await k.End();await k.Begin();
                Check(k.Status.Contains("后蝠 2 /"),"回合开始补回一只 2 血蝠");
                break;
            case KomoriKit komori:
                await k.PlayAt(0); await k.Use("B04");
                Check(k.Energy==3 && k.Me.Draws==0,"第二幕不再自动为第二次变身赠送能量和抽牌");
                await k.Use("R09"); await k.PlayAt(0); await k.Use("C06");
                Check(k.Damage==72 && komori.Triple==0 && komori.Entries==1,
                    "企鹅扇动翅膀先加 5 再三倍，两个目标各受 36 伤害");
                await k.Begin();
                Check(k.Status.StartsWith("古守") && komori.TempDex==3 && komori.Switches==2 &&
                    komori.Slippery==3 && k.hand.All(c=>c.Id!="T03"),
                    "下回合恢复古守，获得临时敏捷，保留滑溜且不重复发翻面");
                var upgraded=new KomoriKit { EnhancedStarter=true };
                await upgraded.Start();await upgraded.Begin();
                Check(upgraded.hand.Single().Up && upgraded.hand[0].EnergyCost.Value==0,
                    "升级名牌提供零费翻面");
                var original=upgraded.hand[0];
                upgraded.Choices=new([0,2]);
                await upgraded.Use("C15");
                Check(upgraded.hand.Single()==original,"储肉跳过第二次选牌时保留原牌");
                upgraded.Choices=new([0,0]);
                await upgraded.Use("C15");
                Check(upgraded.hand.Single().Id=="T01" && !upgraded.discard.Contains(original),
                    "储肉移除原牌并生成选中的肉肉进攻");
                Check(upgraded.RourouReady,"肉肉牌进入手牌后出现在古守身边");
                await upgraded.PlayAt(0);
                bool present=upgraded.RourouReady;
                await upgraded.End(); await upgraded.Begin();
                Check(present && !upgraded.RourouReady,"最后一张肉肉牌打出后待命，无新牌时下回合离开");
                break;
            case RinKit:
                await k.Use("C15"); await k.Use("C12");
                Check(k.HP==76 && !k.Me.Powers.ContainsKey("str") && k.Status.Contains("醉酒 2 次"),"实际治疗进入醉酒，不加力量");
                k.Me.CurrentHp=40;
                int before=k.Damage;
                await k.Use("C04");
                Check(k.Damage-before==20 && k.Status.StartsWith("莽宫莽形态"),"正好半血时双枪打四段，每段仍为 5");
                k.Me.CurrentHp=k.MaxHP;
                await k.Begin();await k.Use("C15");
                Check(!k.Me.Powers.ContainsKey("str") && k.Status.Contains("醉酒 1 次") && k.Status.StartsWith("普通形态"),"满血喝葡萄汁也计一次醉酒");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                for(int i=0;i<5;i++)
                {
                    if(i!=0)await k.Begin();
                    await k.Use("C01");await k.Use("C02",at:1);
                }
                Check(!k.Me.Powers.ContainsKey("str") && !k.Me.Powers.ContainsKey("dex"),
                    "连续五回合以炙热完成温差，不加力量");
                for(int i=0;i<5;i++)
                {
                    await k.Begin(); await k.Use("C02",at:1); await k.Use("C01");
                }
                Check(!k.Me.Powers.ContainsKey("str") && !k.Me.Powers.ContainsKey("dex"),
                    "连续五回合以冷冻完成温差，不加敏捷");
                await k.Begin(); await k.PlayAt(0);
                await k.Use("B04"); await k.Use("B04");
                Check(!k.Me.Powers.ContainsKey("str") && !k.Me.Powers.ContainsKey("dex"),
                    "独张双词条完成温差不加力敏");
                break;
            case OtoKit:
                k.Choices.Enqueue(1);
                await k.Use("C03"); await k.Use("B03");
                Check(!k.Me.Powers.ContainsKey("str") && k.Block==4 && k.Energy==3 && k.Status.Contains("亮鳞 2"),
                    "零费攻击和加购不自动加力量、亮鳞、回能或额外格挡");
                k.Choices.Enqueue(1);
                await k.Use("B03");
                Check(k.Gold==91 && k.Block==8 && !k.Me.Powers.ContainsKey("str") && k.Energy==3,
                    "第二笔加购按原价结算，没有第二次额外奖励");
                break;
            case UruKit uru:
                for(int i=0;i<3;i++){await k.Use("C13");await k.Use("C01");}
                await k.End();
                Check(k.Damage==42 && k.Block==18,"第二幕起不再按激发次数自动强化 MKK");
                await k.Begin(); await k.Use("C07"); await k.Use("U25"); await k.Use("U22");
                Check(uru.SlotTitle(0).Contains("蓄力型") && uru.SlotTip(0).Contains("造成 5 伤害。") &&
                      !uru.SlotTip(0).Contains("格挡") && uru.SlotTip(1).Contains("造成 4 伤害。"),
                    "MKK 翻转后预报只计算牌组强化和自身成长，蓄力型不再按幕提供格挡");
                break;
            case ShioriKit:
                await k.Use("C13"); await k.Use("B03");
                Check(k.Energy==4 && k.Me.Draws==0 && k.Block==6 && k.Damage==0 && k.EnemyPower("vulnerable")==0 && k.Can("U14",false),
                    "9 层入眠只返能，不额外易伤、抽牌、格挡或群伤");
                await k.Begin();await k.Use("R12");await k.End();
                Check(k.Damage==0 && k.Block==6 && k.Status.Contains("困意 12/12"),"满 12 层过回合无额外伤害或格挡");
                break;
        }
    }

    static async Task<OtoKit> Dragon(int gold=99, bool enhanced=false)
    {
        var o = new OtoKit {Gold=gold, EnhancedStarter=enhanced};
        await o.Start(); await o.Begin();
        return o;
    }
    static async Task Oto()
    {
        var o = await Dragon(202);
        o.Choices.Enqueue(1); await o.Use("B03"); await o.Win();
        Check(o.Gold==207 && o.Damage==11 && o.Block==4,"202 金付款后收 9 金，亮鳞不变");
        o = await Dragon();
        await o.Use("B04"); await o.PlayAt(0); await o.Use("C07"); await o.Use("U15");
        await o.PlayAt(0); await o.PlayAt(0);
        Check(o.Damage==20 && o.Block==7 && o.discard.Count==3 && o.Gold==99,"回收两张零费攻击再打");
        await o.Begin(); await o.Use("C07"); await o.Use("C03");
        Check(o.Damage==30,"新回合连击重置，龙爪成长保留");
        o = await Dragon(160);
        o.Choices.Enqueue(1);
        await o.Use("U31"); await o.Use("B03"); await o.PlayAt(0); await o.Use("C07");
        await o.Use("R01"); await o.Win();
        Check(o.Damage==50 && o.Gold==165 && o.Block==4,"存钱、加购、物理联动");
        foreach(int gold in new[]{0,240})
        {
            o=await Dragon(gold,true);
            await o.Use("C03"); await o.Use("C03",true);
            Check(o.Damage==(gold==0?12:16),$"升级存折与升级龙爪，开战 {gold} 金");
        }
        o=await Dragon(124);
        foreach(var id in new[]{"U35","U33","R23","U34","C03","C07","U09","C05"}) await o.Use(id);
        Check(o.Damage==3+6+12+7 && o.Block==9 && o.Me.Draws==2 && o.Me.Powers["str"]==1 &&
            o.Me.Powers["dex"]==1,"群攻只算一张，首张和第三张奖励各一次");
        o=await Dragon(124); o.Choices=new([1,1,1]);
        foreach(var id in new[]{"U28","R18","C16","C19","C14"}) await o.Use(id);
        Check(o.Damage==8 && o.Block==21 && o.Me.Draws==2 && o.Gold==116,"前两笔成交追击");
        await o.Use("B03");
        Check(o.Gold==112 && o.Me.Powers["str"]==1 && o.Me.Powers["dex"]==1,"第三笔龙宫落成");
        o=await Dragon(); o.discard.Add(o.Card("B01")); o.Choices=new([0,1]);
        await o.Use("R15"); await o.PlayAt(0); await o.Use("C07");
        Check(o.Gold==91 && o.Damage==12,"临时零费攻击触发金瞳突刺");
        o=await Dragon(); await o.Use("B03"); await o.Use("B04",true); await o.PlayAt(0); await o.Win();
        Check(o.Gold==105 && o.Damage==11 && o.Block==10,"放弃加购和升级第一桶金");
    }
}
