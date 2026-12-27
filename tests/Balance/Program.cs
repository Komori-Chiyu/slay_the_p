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
            var deck = new[] { 1,1,1,1, 2,2,2,2, 3,4 }.Select(i =>
            {
                var row = rows.Single(s => s.StartsWith($"B0{i}|", StringComparison.Ordinal)).Split('|');
                return new CardModel(row[0], int.Parse(row[2]),
                    row[3] == "攻击" ? CardType.Attack : CardType.Skill, row[7]);
            }).ToArray();
            return new Hero(key, entry.Value[0].GetString()!, entry.Value[1].GetInt32(), deck,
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
            "Nano" => $"挡刀 {a} 次，共挡 {b}",
            "Komori" => $"免费切换 {a} 次，企鹅 {b} 次",
            "Rin" => $"提前回血 {a} 次，共回 {b}",
            "Aine" => $"冷奖 {a} 次，热奖 {b} 次",
            "Oto" => $"成交 {a} 次，花 {b} 金，净 {results.Average(x=>x.Coins-99):+0.00;-0.00;0} 金",
            "Uru" => $"MKK 命中 {a} 次，共打 {b}",
            "Shiori" => $"入眠 {a} 次，枕头清空 {b} 次",
            _ => throw new NotSupportedException()
        };
    }

    static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        if(args.Length>0 && args[0]=="--economy") { Economy.Report(); return; }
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
}
