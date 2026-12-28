using System.Globalization;
using System.Text.Json;

namespace Tea;

static class Program
{
    static readonly Scenario[] Scenarios =
    [
        new("短战", 55, false, (1, 8), (1, 12), (0, 0), (1, 15)),
        new("多段", 84, false, (3, 4), (1, 8), (3, 5), (0, 0)),
        new("重击", 110, true, (1, 12), (2, 6), (0, 0), (1, 24)),
        new("长战", 150, true, (1, 15), (3, 5), (1, 8), (1, 23))
    ];

    static Hero[] Load()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "data");
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "heroes.json")));
        return json.RootElement.EnumerateObject().Select(entry =>
        {
            string key = entry.Name;
            string[] rows = File.ReadAllLines(Path.Combine(dir, key + ".txt"));
            var cards = rows.Select(s=>s.Split('|'))
                .Where(r=>r[0][0] is 'B' or 'T' || key=="Oto" && r[0]=="C03" ||
                    r[0][0]=='C' && (key=="Aine" || key=="Uru" && r[5].Contains("召唤") && r[5].Contains("攻击型")))
                .Select(CardModel.Read).ToDictionary(c=>c.Id);
            var deck = new[] { 1,1,1,1, 2,2,2,2, 3,4 }.Select(i => cards[$"B0{i}"] with { }).ToArray();
            return new Hero(key, entry.Value[0].GetString()!, entry.Value[1].GetInt32(), deck, cards,
                key switch
                {
                    "Nano" => () => new NanoKit(),
                    "Komori" => () => new KomoriKit(),
                    "Rin" => () => new RinKit(),
                    "Aine" => () => new AineKit(),
                    "Oto" => () => new OtoKit(),
                    "Uru" => () => new UruKit(),
                    "Shiori" => () => new ShioriKit(),
                    _ => throw new NotSupportedException(key)
                });
        }).ToArray();
    }

    static string Metrics(string key, Outcome[] results)
    {
        string a = results.Average(x => x.Events.Primary).ToString("F2");
        string b = results.Average(x => x.Events.Secondary).ToString("F2");
        return key switch
        {
            "Nano" => $"前蝠承伤 {a} 次，共挡 {b}",
            "Komori" => $"变身 {a} 次，进入企鹅形态 {b} 次",
            "Rin" => $"出牌时治疗 {a} 次，含战后共回 {b}",
            "Aine" => $"冷冻 {a} 次，炙热 {b} 次",
            "Oto" => $"成交 {a} 次，花 {b} 金，净 {results.Average(x=>x.Coins-99):+0.00;-0.00;0} 金",
            "Uru" => $"MKK 命中 {a} 次，共打 {b}",
            "Shiori" => $"入眠 {a} 次，《枕头重击》释梦 {b} 次",
            _ => throw new NotSupportedException()
        };
    }

    static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        if(args.Length>0 && args[0]=="--economy") { Economy.Report(); return; }
        if(args.Length>0 && args[0] is "--aine" or "--uru")
        {
            FirstReward(args[0]=="--uru" ? "Uru" : "Aine",args.Length>1 ? int.Parse(args[1]) : 25);
            return;
        }
        int n = args.Length > 0 ? int.Parse(args[0]) : 100;
        if (n < 1) throw new ArgumentOutOfRangeException(nameof(args));
        var heroes = Load();
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "TeaParty.json")));
        Console.WriteLine($"# 起始牌组模拟结果 · {manifest.RootElement.GetProperty("version").GetString()}\n");
        Console.WriteLine($"每组种子 1 至 {n}，共 {n * Scenarios.Length * heroes.Length * 2} 场。见[测试方法](README.md)。");
        foreach (int weight in new[] { 12, 8 })
        {
            Console.WriteLine(weight == 12 ? "\n## 偏向防守\n" : "\n## 偏向进攻\n");
            foreach (var enemy in Scenarios)
            {
                Console.WriteLine($"### {enemy.Name} · {enemy.Hp} 生命\n");
                Console.WriteLine("| 角色 | 存活率 | 击杀率 | 平均损血 | 胜场回合 | 每场机制收益 |");
                Console.WriteLine("| --- | ---: | ---: | ---: | ---: | --- |");
                foreach (var hero in heroes)
                {
                    var outcomes = new Outcome[n];
                    Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
                        outcomes[i] = Kit.Simulate(hero, enemy, i + 1, weight));
                    var wins = outcomes.Where(r => r.Won).ToArray();
                    var turns = wins.Length == 0 ? "—" : wins.Average(r => r.Turn).ToString("F2");
                    Console.WriteLine($"| {hero.Name} | {outcomes.Count(r=>r.Hp>0)*100.0/n:F1}% | {wins.Length*100.0/n:F1}% | {outcomes.Average(r=>hero.Hp-r.Hp):F2} | {turns} | {Metrics(hero.Key,outcomes)} |");
                }
                Console.WriteLine();
            }
        }
    }

    // Only one extra copy, always at the same position before shuffling.
    // Equal weighting compares average first picks without guessing pick rates.
    static void FirstReward(string key, int seeds)
    {
        if (seeds < 1) throw new ArgumentOutOfRangeException(nameof(seeds));
        var hero = Load().Single(h=>h.Key==key);
        var commons = hero.Cards.Values.Where(c=>c.Id[0]=='C').OrderBy(c=>c.Id).ToArray();
        if (key=="Aine" && commons.Length!=20) throw new InvalidDataException("Expected 20 Aine commons");
        if (key=="Uru" && (commons.Length!=4 || commons.Count(c=>c.Type==CardType.Attack)!=2))
            throw new InvalidDataException("Expected two common attacks and two common skills summoning attackers");
        string metrics=key=="Uru" ? "mkkHits,mkkDamage" : "cold,hot";
        Console.WriteLine("card,enemy,weight,seeds,wins,hpLost,turns,"+metrics);
        foreach (var card in commons)
        {
            var trial = hero with { Deck=[..hero.Deck, card] };
            foreach (var enemy in Scenarios.Take(3))
            foreach (int weight in new[] {12,8})
            {
                var fights=new Outcome[seeds];
                Parallel.For(0,seeds,new ParallelOptions { MaxDegreeOfParallelism=6 },
                    i=>fights[i]=Kit.Simulate(trial,enemy,i+1,weight));
                Console.WriteLine($"{card.Id},{enemy.Name},{weight},{seeds},{fights.Count(x=>x.Won)},"+
                    $"{fights.Sum(x=>hero.Hp-x.Hp)},{fights.Sum(x=>x.Turn)},"+
                    $"{fights.Sum(x=>x.Events.Primary)},{fights.Sum(x=>x.Events.Secondary)}");
            }
        }
    }
}
