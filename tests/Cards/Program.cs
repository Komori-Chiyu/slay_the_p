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
        if (Rows.Count != 91+tokens || cases.Length != Rows.Count ||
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
        }
        Console.WriteLine($"通过 {total} 次单卡冒烟测试和 {checks} 项专项断言。");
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
                k.Choices.Enqueue(1); await k.Use("B04");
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
                    "小森登场打 12，回古守挡 9，两次切换后再次出道打 18");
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
                Check(k.Damage==24 && k.Me.Draws==3 && !k.Me.Powers.ContainsKey("tempStr"),"满血仍抽牌，无追击和临时力量");
                await k.Use("R03");
                Check(k.Damage==52,"满场欢呼只计算实回的 1 点，不计算溢出");
                await k.Begin();
                k.Me.CurrentHp=40;
                await k.Use("C07"); await k.Use("C17");
                Check(k.EnemyPower("vulnerable")==1 && k.EnemyPower("weak")==2 && k.Block==17,
                    "险线内拉开距离和伏低都生效");
                await k.Use("U06"); await k.Use("U11"); await k.Use("U17");
                Check(k.Damage==91 && k.HP==47 && k.Block==27 && k.Me.Powers["tempStr"]==2,
                    "脱离险线后掩体按本回合实际回血结算");
                k.Me.CurrentHp=30;
                for(int i=0;i<3;i++)await k.Use("C15");
                await k.Use("R03");
                Check(k.Damage==179,"满场欢呼的额外伤害每名敌人至多 32");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                await k.Use("C03",at:1); await k.Use("C17",at:1); await k.Use("C02",at:1);
                Check(k.Block==11 && k.Damage==39 && k.Me.Draws==2,
                    "从右侧出隔热垫不消耗热端攻击加成，两次奖励用尽后仍有牌面加成");
                await k.Begin();await k.Use("U05",at:1);
                Check(k.EnemyPower("vulnerable")==2,"热出群攻施加两层易伤");
                await k.Begin(); await k.Use("U28",at:1);
                int prevBlock=k.Block, prevDamage=k.Damage;
                await k.Begin();await k.Use("U21",at:1);await k.Use("U17",at:1);
                Check(k.Block-prevBlock==19 && k.EnemyPower("weak")==2 && k.Damage-prevDamage==32,
                    "第二次热出，锅盖计两次且油锅起火同时提供 4 格挡和群攻");
                prevDamage=k.Damage;
                await k.Use("C09",at:1);
                Check(k.Damage-prevDamage==28,"第三次热出只结算铁板烧的两段");
                break;
            case OtoKit:
                await k.Use("U01");
                Check(k.Damage==15,"六鳞龙王点兵打五次");
                await k.Use("U30");await k.Use("U34");await k.Use("R19");
                await k.Begin();await k.Use("C03");await k.Use("C03");
                Check(k.Block==13 && k.Me.Powers["dex"]==2,"六鳞提供 2 敏捷，保险 3、龙鳞甲 6、鳞片反光只给 4");
                var partial=await Dragon(120);
                partial.Late=true;
                await partial.Use("U30");await partial.Use("U34");await partial.Use("R19");
                partial.Choices.Enqueue(1); await partial.Use("B03");
                await partial.Begin();await partial.Use("C03");
                Check(partial.Block==14 && partial.Me.Powers["dex"]==1,
                    "加购新鳞不追溯已打出的三张能力牌");
                break;
            case UruKit:
                await k.Use("C01");await k.Use("C15");await k.Use("C06");await k.End();
                Check(k.Damage==22 && k.Block==3 && k.Status.Contains("蓄7"),
                    "蓄力型提前行动和回合末行动各长 3");
                break;
            case ShioriKit:
                await k.Use("C19");await k.Use("C13");await k.Use("C03");
                Check(k.Block==4 && k.Damage==13,"晚间点心未满 6 层补 1，熟睡打 13 且不消耗");
                k.Choices.Enqueue(1); await k.Use("B03");await k.Use("C04");
                Check(k.Damage==19 && k.Status.Contains("困意 2/12"),"入眠后捏捏耳朵打两次并补 2 层困意");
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
                await k.Use("B03"); await k.PlayAt(0);
                Check(k.Status.Contains("前蝠 3 · 后蝠 6") && k.hand.Count==0 && !k.discard.Any(c=>c.Id=="T01"),
                    "交换位置调换两只蝠并消耗自身");
                Check(nano.Preview(5,DamagePreviewTiming.None)==2,"前蝠最多拦 3 点");
                await nano.Absorb();
                Check(nano.Preview(7,DamagePreviewTiming.None)==1 && !k.Can("T01",false),
                    "后蝠补位，单蝠时不能换位");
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
                    k.Status.StartsWith("小森 · 变身 0/5"),"满五次切换只生成企鹅登场，等待玩家主动打出");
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
            case RinKit:
                await k.Use("B03"); await k.Use("C01");
                Check(k.HP==70 && k.Me.Powers["str"]==1,"首次付血 2 得 1 力量，三段命中取回 2");
                await k.Win();
                Check(k.HP==74,"剩余治疗 4 留到胜利");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                await k.Use("B04"); await k.Use("B04",at:1);
                Check(k.Damage==21 && k.Block==7,"冷端格挡与热端追击");
                k.EnhancedStarter=true;
                await k.Begin();
                k.hand.Add(k.Card("B02"));
                k.Choices=new([0,1]);
                await k.PlayAt(1);
                Check(k.hand.Select(c=>c.Id).SequenceEqual(["B02","B01"]) && !k.discard.Any(c=>c.Id=="T01"),
                    "升级料理台生成转盘，可把最左牌移到最右并消耗自身");
                break;
            case UruKit:
                await k.Use("B03"); await k.End();
                Check(k.Damage==4 && k.Block==7,"攻击型与护卫型回合末自动行动");
                break;
            case ShioriKit:
                await k.Use("C13",true); k.Choices.Enqueue(1); await k.Use("B04");
                Check(k.Damage==24 && !k.Can("U13",false) && k.Energy==4,"清空 8 层困意追加 16 点并返 1 能量");
                break;
            case OtoKit: await Oto(); break;
            default: throw new NotSupportedException(k.GetType().Name);
        }
    }

    static async Task Growth(Kit k)
    {
        k.Late=true;
        await k.Start();
        await k.Begin();
        switch(k)
        {
            case NanoKit nano:
                await k.Use("B02"); await k.Use("B01");
                Check(k.Damage==12 && nano.Preview(9,DamagePreviewTiming.None)==3,
                    "首次交替两只各加 3 血，后蝠出击");
                await nano.Absorb();
                await k.Use("C02");
                Check(k.Damage==31 && k.Status.Contains("蝠击 +3"),"前蝠离场，空拍吃到蝠击加成");
                await k.End();await k.Begin();
                Check(k.Status.Contains("后蝠 4 /"),"第二幕起自动补回一只 4 血蝠");
                break;
            case KomoriKit komori:
                await k.PlayAt(0); await k.Use("B04");
                Check(k.Energy==3 && k.Me.Draws==0,"第二幕不再自动为第二次切换赠送能量和抽牌");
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
                Check(upgraded.hand.Single()==original,"指挥肉肉跳过第二次选牌时保留原牌");
                upgraded.Choices=new([0,0]);
                await upgraded.Use("C15");
                Check(upgraded.hand.Single().Id=="T01" && !upgraded.discard.Contains(original),
                    "指挥肉肉移除原牌并生成选中的肉肉进攻");
                break;
            case RinKit:
                await k.Use("C15"); await k.Use("C12");
                Check(k.HP==76 && k.Me.Powers["str"]==2,"实际治疗触发力量，每回合一次");
                k.Me.CurrentHp=40;
                int before=k.Damage;
                await k.Use("C04");
                Check(k.Damage-before==40,"正好半血，双枪四段均获得加成");
                k.Me.CurrentHp=k.MaxHP;
                await k.Begin();await k.Use("C15");
                Check(k.Me.Powers["str"]==2,"满血不算实际治疗");
                break;
            case AineKit:
                k.hand.Add(k.Card("B01"));
                for(int i=0;i<5;i++)
                {
                    if(i!=0)await k.Begin();
                    await k.Use("B02");await k.Use("B01",at:1);
                }
                Check(k.Me.Powers["str"]==6,"以热端完成温差，力量加成每场限 3 次");
                await k.Begin(); await k.Use("B01",at:1);await k.Use("B02");
                Check(k.Me.Powers["dex"]==1,"以冷端完成温差，计数独立");
                break;
            case OtoKit:
                k.Choices.Enqueue(1);
                await k.Use("C03"); await k.Use("B03");
                Check(k.Me.Powers["str"]==1 && k.Block==8 && k.Energy==4 && k.Status.Contains("亮鳞 3"),
                    "零费攻击和首笔加购共用力量奖励，加购仍点亮一鳞");
                k.Choices.Enqueue(1);
                await k.Use("B03");
                Check(k.Gold==91 && k.Block==12 && k.Me.Powers["str"]==1 && k.Energy==4,
                    "第二笔加购按原价结算，没有第二次额外奖励");
                break;
            case UruKit:
                for(int i=0;i<3;i++){await k.Use("C13");await k.Use("C01");}
                await k.End();
                Check(k.Damage==45 && k.Block==18,"第三次激发立即加 2，下一只自动攻击加 1");
                break;
            case ShioriKit:
                await k.Use("C13"); k.Choices.Enqueue(1); await k.Use("B03");
                Check(k.Energy==4 && k.Me.Draws==1 && k.Block==12 && k.Damage==24 && k.EnemyPower("vulnerable")==3,
                    "清空 6 层，催眠、易伤和群伤同时结算");
                await k.Begin();await k.Use("R12");await k.End();
                Check(k.Damage==48 && k.Block==24,"满 12 层过回合，两个目标各受 12 伤害");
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
