namespace Tea;

// Fixed receipts and planned purchases isolate the effect of the relic.
// Use the production counters, before adding the room reward.
static class Economy
{
    public static void Report()
    {
        Console.WriteLine("# 龙宫存折 · 存钱与消费对照\n");
        Console.WriteLine("从 99 金出发，假定连续获胜 24 次。每战先付加购费，按余额结一次利息，再领取假设的 15 金。逛店安排在第 6、12、18、24 战后，每次至多花 120 金。余额不足时只花现有金币。房间和商店都是固定算例。\n");
        Console.WriteLine("## 档位边界\n\n| 结算前金币 | 同额开战的亮鳞 | 当场利息 | 收息后金币 |\n| ---: | ---: | ---: | ---: |");
        foreach (var (balance, expected, scales) in new (int,int,int)[] {
            (0,6,0),(39,6,0),(40,6,1),(99,6,2),(100,9,2),(194,9,4),
            (199,9,4),(200,12,5),(202,12,5),(239,12,5),(240,12,6),
            (299,12,6),(300,15,6),(500,21,6),(1000,36,6) })
        {
            int charge=OtoKit.Interest(balance);
            if(charge!=expected || OtoKit.ScaleCount(balance)!=scales)
                throw new InvalidOperationException($"龙宫存折结算错误 {balance}");
            Console.WriteLine($"| {balance} | {scales} | {charge} | {balance+charge} |");
        }
        Console.WriteLine("\n## 连续 24 战\n\n| 每战加购 | 逛店次数 | 第 6 战余额 | 第 12 战余额 | 第 18 战余额 | 最终余额 | 累计利息 | 实际支出 | 旧版累计利息 |\n| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (int shops in new[]{0,4})
        foreach (int buy in new[]{0,4,8,12})
        {
            int gold=99, spent=0, interest=0, old=99, oldInterest=0;
            var checkpoints=new List<int>();
            for(int battle=1;battle<=24;battle++)
            {
                int price=Math.Min(gold,buy);
                gold-=price; spent+=price;
                old=Math.Max(0,old-buy);
                int gain=OtoKit.Interest(gold), previous=Math.Min(6,old/40);
                interest+=gain;
                oldInterest+=previous;
                gold+=gain+15; old+=previous+15;
                if(battle%6!=0) continue;
                if(shops>0)
                {
                    int bill=Math.Min(gold,120);
                    spent+=bill; gold-=bill; old=Math.Max(0,old-120);
                }
                checkpoints.Add(gold);
            }
            if(gold+spent!=99+24*15+interest) throw new InvalidOperationException("账面不平");
            Console.WriteLine($"| {buy} | {shops} | {string.Join(" | ",checkpoints)} | {interest} | {spent} | {oldInterest} |");
        }
        Console.WriteLine("\n旧版为每 40 金收 1 金，最多收 6 金。新方案基础 6 金，每满 100 金另收 3 金。开战亮鳞与结息分别计算。例如开战 202 金时有 5 鳞，花 8 金后仍是 5 鳞，结息从 12 降到 9，实际少留 11 金。\n\n此表不计卡牌造成的战斗差异、商店收益、事件和改动金币的其他遗物。重新计算请在项目根目录运行 `dotnet run --project tests/Balance -c Release -- --economy`。");
    }
}
