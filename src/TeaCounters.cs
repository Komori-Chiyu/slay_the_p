namespace Tea;

public sealed class TeaProjection() : TeaCounter("投影",
    "帕里每个玩家回合挡下第一段伤害。生命降至一半或以下时，下一个玩家回合变为太阳神。",false);
public sealed class TeaSolar() : TeaCounter("太阳神帕里",
    "投影消失。起稿后可攻击画稿，在完稿前将它击破可以阻止追加效果。",false);
public sealed class TeaDraft() : TeaCounter("未完成的画稿",
    "完稿前击破这张画稿，或让帕里入眠以打断完稿。",false);

// Keep the core resources visible at zero. Conditional bonuses and enemy
// markers leave the bar as soon as the underlying condition ends.
public sealed class TeaTransformCharge() : TeaCounter("cup值",
    "当前 {TeaValue}/5。每满 5 点，获得一张《企鹅登场》。打出这张牌才会变成企鹅。");
public sealed class TeaFormChanges() : TeaCounter("变身",
    "本回合已变身 {TeaValue} 次。每次变身获得 1 点cup值。");
public sealed class TeaRourou() : TeaCounter("肉肉出勤",
    "本回合已打出 {TeaValue} 张肉肉牌。第 2 张会提供cup值。");

internal sealed partial class KomoriKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        bar.Show<TeaTransformCharge>(Me, points);
        if (swaps > 0) bar.Show<TeaFormChanges>(Me, swaps);
        if (totalMinions > 0 || Penguin)
            bar.Show<TeaRourou>(Me, minions, $"本场共打出 {totalMinions} 张。" +
                (Penguin && !penguinHelper ? "企鹅形态下，下一张肉肉牌额外抽 1 张。" : ""));
    }
}

// Keep the model IDs and art available to old builds and card previews.
// Live bat HP belongs to the individual companion, never the power bar.
public sealed class TeaFrontBat() : TeaCounter("前蝠",
    "受到敌人攻击时，前蝠替菜羽承受生命损失。前蝠离场时，后蝠补到前排。");
public sealed class TeaRearBat() : TeaCounter("后蝠",
    "前后蝠同时在场即为合奏。每回合首次交替时，后蝠按回复后的生命值攻击生命最低的敌人。");
public sealed class TeaBatExit() : TeaCounter("牵丝蝠离场", "本回合已有 {TeaValue} 只牵丝蝠离场。");
public sealed class TeaAlternation() : TeaCounter("交替",
    "本回合已交替 {TeaValue} 次。攻击牌与技能牌连续打出时触发，顺序不限，自动打出也算。");
public sealed class TeaBatEcho() : TeaCounter("蝠击增伤", "本场战斗中，每段蝠击额外造成 {TeaValue} 点伤害。");
public sealed class TeaBatDouble() : TeaCounter("双重蝠击", "本回合下一段蝠击额外触发一次。", false);

internal sealed partial class NanoKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        if (departed > 0) bar.Show<TeaBatExit>(Me, left, $"本场累计离场 {departed} 只。");
        if (chain > 0) bar.Show<TeaAlternation>(Me, chain, $"其中 {duets} 次交替发生在合奏期间。");
        if (echo > 0) bar.Show<TeaBatEcho>(Me, echo);
        if (doubleBat) bar.Show<TeaBatDouble>(Me);
    }
}

public sealed class TeaPetLine() : TeaCounter("MKK 队列",
    "回合结束时从左到右自动行动。没有空位时再召唤会激发最左一只。");
public sealed class TeaEvoke() : TeaCounter("激发", "本回合已激发 {TeaValue} 只 MKK。");
public sealed class TeaFocus() : TeaCounter("MKK 集火",
    "本回合，MKK 未指定目标时优先攻击该敌人。目标失效后改为攻击生命最低的敌人。", false);

internal sealed partial class UruKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        // The party and evoke count live in the individual overhead slots.
        if (focus != null && Enemies.Contains(focus)) bar.Show<TeaFocus>(focus);
    }
}

public sealed class TeaSleepiness() : TeaCounter("困意",
    "当前 {TeaValue}/12 层。从第 2 回合起，每回合开始获得 2 层。伤害释梦需 3 层，其他释梦需 6 层，入眠需 9 层。每回合首次释梦获得 1 点能量。");
public sealed class TeaAsleep() : TeaCounter("入眠", "该敌人本回合已入眠。针对入眠目标的效果生效。", false);
public sealed class TeaSleepWard() : TeaCounter("入眠免疫", "该敌人暂时无法入眠。", false);

internal sealed partial class ShioriKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        bar.Show<TeaSleepiness>(Me, sleepy, (CanDrowse ? "" : $"距入眠还差 {SleepThreshold - sleepy} 层，打出入眠牌获得 3 层。") +
            $"本回合释梦 {spent} 次，本场累计 {totalSpent} 次。");
        foreach (var enemy in Enemies)
        {
            int cooldown = SleepCooldown(enemy);
            if (Asleep(enemy))
                bar.Show<TeaAsleep>(enemy, note: cooldown > 1 ? $"接下来 {cooldown - 1} 回合免疫入眠。" : "");
            else if (!CanSleep(enemy))
                bar.Show<TeaSleepWard>(enemy, note: cooldown > 0
                    ? $"入眠冷却还剩 {cooldown} 回合（含本回合）。" : "需要先消耗神器。");
        }
    }
}

public sealed class TeaScales() : TeaCounter("亮鳞",
    "当前 {TeaValue}/6 枚。开战时，每持有 40 金点亮 1 枚。");
public sealed class TeaInterest() : TeaCounter("预计利息",
    "按当前余额计算，胜利时获得 {TeaValue} 金。基础利息 6 金，每满 100 金再加 3 金。");
public sealed class TeaClaw() : TeaCounter("磨爪", "本场战斗中，所有《龙爪》的伤害提高 {TeaValue} 点。");
public sealed class TeaZeroAttacks() : TeaCounter("零费攻击", "本回合已打出 {TeaValue} 张零费攻击牌。");
public sealed class TeaDeals() : TeaCounter("成交", "本回合已加购 {TeaValue} 次。");

internal sealed partial class OtoKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        bar.Show<TeaScales>(Me, scales);
        bar.Show<TeaInterest>(Me, Interest(Gold), $"当前余额 {Gold} 金。");
        if (clawBonus > 0) bar.Show<TeaClaw>(Me, clawBonus);
        if (zeroAttacks > 0) bar.Show<TeaZeroAttacks>(Me, zeroAttacks);
        if (totalDeals > 0) bar.Show<TeaDeals>(Me, deals, $"本场累计成交 {totalDeals} 次。");
    }
}

public sealed class TeaHalo() : TeaCounter("红酒",
    "胜利时回复 {TeaValue} 生命。酿酒后当回合命中 3 段，将待酿值全部转为红酒。回合结束时清空未酿成的进度。");
public sealed class TeaHits() : TeaCounter("连击", "本回合攻击已命中 {TeaValue} 段。群体攻击每段只计一次。");
public sealed class TeaHealing() : TeaCounter("醉酒", "本回合已回血 {TeaValue} 次。满血治疗也计次。");
public sealed class TeaLowHealth() : TeaCounter("莽宫莽形态", "生命降至一半或以下时进入，回复至半血以上时退出。", false);

internal sealed partial class RinKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        string progress = $"待酿 {pending} 点 · 已命中 {paidHits}/3 段。";
        string healing = $"本场回血 {HealingCount} 次，实际回复 {totalHealed} 点生命。";
        if (HealingCount > 0) progress += "\n" + healing;
        if (winePowers > 0)
            progress += $"\n《越喝越勇》每 3 点红酒提供 {winePowers} 点力量，当前共 {WineStrength} 点。";
        if (WineBonus > 0) progress += $"\n本局初始红酒已额外增加 {WineBonus} 点。";
        bar.Show<TeaHalo>(Me, reserve, progress);
        if (hits > 0) bar.Show<TeaHits>(Me, hits);
        if (heals > 0) bar.Show<TeaHealing>(Me, heals, healing);
        if (Low) bar.Show<TeaLowHealth>(Me);
    }
}

public sealed class TeaCold() : TeaCounter("冷冻", "从手牌最左侧打出带有冷冻的牌时触发。本回合已触发 {TeaValue} 次。");
public sealed class TeaHot() : TeaCounter("炙热", "从手牌最右侧打出带有炙热的牌时触发。本回合已触发 {TeaValue} 次。");
public sealed class TeaFrozen() : TeaCounter("冷藏", "本回合已冷藏 {TeaValue} 张牌。下回合将保留的冷藏牌移至最左侧。");
public sealed class TeaContrast() : TeaCounter("温差", "本回合已触发冷冻和炙热。每回合只能制造一次温差。", false);
public sealed class TeaHotAttack() : TeaCounter("添火", "本回合下一张触发炙热的攻击牌，每段伤害提高 {TeaValue} 点。");

internal sealed partial class AineKit
{
    internal override void ShowCounters(TeaCounterBar bar)
    {
        bar.Show<TeaCold>(Me, coldPlays, kitchenBonus > 0
            ? $"《使徒的菜单》每次额外获得 {kitchenBonus} 点格挡。" : "");
        bar.Show<TeaHot>(Me, hotPlays, kitchenBonus > 0
            ? $"《使徒的菜单》每次对生命最低的敌人额外造成 {kitchenBonus} 点固定伤害。" : "");
        if (frozen.Count > 0) bar.Show<TeaFrozen>(Me, frozen.Count);
        if (contrast) bar.Show<TeaContrast>(Me);
        if (nextAttack > 0) bar.Show<TeaHotAttack>(Me, nextAttack);
    }
}
