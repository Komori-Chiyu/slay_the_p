using System;

namespace Tea;

internal sealed partial class ShioriKit : Kit
{
    int sleepy, spent, lastSpent, totalSpent, slept, overflow, attacks, warm, energyNext;
    int noise, extra, guardSleep, regainSleep, strength, highDraw, night, spendDraw, rain;
    int loop, dreamDamage, spring, bookmark, birthday, stage, stageDraw, breeze, workout;
    int contract, contractDamage, allyBlock, breezeCards;
    int bookmarkDraws, countingDraws;

    bool Sleeping => Enemies.Any(Asleep);
    bool HasTarget => Enemies.Any(CanSleep);
    bool CanSpend => sleepy >= 6;

    public override string Status
    {
        get
        {
            var states = Enemies.Select((e, i) => Asleep(e) ? $"{i+1}入眠" :
                CanSleep(e) ? "" : $"{i+1}免疫").Where(s => s.Length > 0);
            return $"困意 {sleepy}/12｜{(CanSpend ? "可清空" : "6 层可清空")} {string.Join(" ", states)}";
        }
    }

    public override Task Start() => EnhancedStarter ? Gain(3) : Task.CompletedTask;

    public override async Task Turn()
    {
        spent = lastSpent = slept = overflow = attacks = warm = 0;
        bookmarkDraws = countingDraws = 0;
        if (energyNext > 0) { await Mana(energyNext); energyNext = 0; }
        await Gain(3 + extra);
        if (highDraw > 0 && sleepy >= 8) await Draw(highDraw);
    }

    public override async Task End()
    {
        if (night > 0 && Sleeping) await Gain(night);
        if (sleepy == 12) energyNext += birthday;
        if (Late && sleepy==12) { await Splash(12); await Guard(12); }
        if (noise > 0 && sleepy >= 2) await Guard(noise * (sleepy / 2));
        if (dreamDamage > 0)
            foreach (var e in Enemies.Where(Asleep).ToArray()) await Fixed(dreamDamage, e);
        if (loop > 0 && sleepy > 0) await Splash(loop * sleepy);
    }

    async Task<int> Gain(int amount)
    {
        int excess = Math.Max(0, sleepy + amount - 12);
        sleepy = Math.Min(12, sleepy + amount);
        if (excess > 0)
        {
            if (overflow == 0 && breeze > 0)
            {
                await Guard(breeze);
                await Draw(breezeCards);
            }
            int drops = Math.Min(excess, Math.Max(0, 3 - overflow));
            overflow += excess;
            if (rain > 0 && drops > 0) await Splash(drops * rain);
        }
        return excess;
    }

    // Record the quantity paid before any on-spend effects can restore it.
    int Pay()
    {
        if (!CanSpend) return 0;
        lastSpent = sleepy;
        sleepy = 0;
        totalSpent++;
        spent++;
        return lastSpent;
    }

    async Task ResolvePayment(int paid)
    {
        if (paid <= 0) return;
        await RestoreHeadphones();
        if (warm > 0) { await Guard(warm); warm = 0; }
        if (spring > 0) await Splash(paid * spring);
        if (spent != 1) return;
        if (Late) { await Splash(2 * paid); await Guard(paid); await Draw(1); }
        await Mana(1);
        if (strength > 0) await Buff("str", strength);
        if (bookmark > 0) await Gain(bookmark);
        if (spendDraw > 0) await Draw(spendDraw);
        if (contract > 0) { await Mana(contract); await Splash(contractDamage); }
        if (allyBlock > 0) foreach (var ally in Friends) await Guard(allyBlock, ally);
    }

    async Task<int> Decide(string bonus)
    {
        if (!CanSpend) return 0;
        int choice = await Choose($"有 {sleepy} 层困意", "保留困意", $"清空 · {bonus}");
        return choice == 1 ? Pay() : 0;
    }

    async Task Drowse(Creature enemy)
    {
        if (!CanSleep(enemy)) return;
        await Sleep(enemy);
        if (!Asleep(enemy)) return;
        if (Late) await Buff("vulnerable", 3, enemy);
        if (guardSleep > 0) await Guard(guardSleep);
        if (++slept != 1) return;
        if (regainSleep > 0) await Gain(regainSleep);
        if (stage > 0) { await Draw(stageDraw); await Mana(stage); }
    }

    async Task OptionalSleep()
    {
        if (Target is not { } e || !Enemies.Contains(e) || !CanSleep(e)) return;
        int paid = await Decide("使目标入眠");
        if (paid == 0) return;
        await Drowse(e);
        await ResolvePayment(paid);
    }

    // Mandatory sleep cards can still be dragged onto an immune target by the game.
    // Resolve a legal target first so the player cannot accidentally waste their meter.
    async Task RequiredSleep(bool paid)
    {
        var enemies = Enemies;
        var candidates = enemies.Where(CanSleep).ToArray();
        if (candidates.Length == 0 || (paid && !CanSpend)) return;
        Creature? e = Target;
        if (e == null || !candidates.Contains(e))
        {
            int choice = await Choose("改选可入眠的目标", candidates.Select(c =>
                $"{Array.IndexOf(enemies,c)+1} 号 · {c.Name}").ToArray());
            e = candidates.ElementAtOrDefault(choice);
        }
        if (e == null) return;
        int cost = paid ? Pay() : 0;
        await Drowse(e);
        await ResolvePayment(cost);
    }

    public override bool Can(string id, bool up) => id switch
    {
        "U13" or "R09" => CanSpend && HasTarget,
        "U14" => Sleeping,
        "U17" or "R14" => spent > 0,
        "U18" => Sleeping && HasTarget,
        "U23" or "R17" => CanSpend,
        "R11" or "M05" => HasTarget,
        _ => true
    };

    public override async Task After()
    {
        if (Attack && ++attacks <= 2 && workout > 0) await Gain(2 * workout);
    }


    public override async Task Play(string id, bool up)
    {
        int n, cost;
        bool asleep = Asleep(Target);
        switch (id)
        {
            case "B01": await Hit(V(6,9)); break;
            case "B02": await Guard(V(5,8)); break;
            case "B03": await Guard(V(6,9)); await OptionalSleep(); break;
            case "B04":
                cost = await Decide($"追加 {2 * sleepy} 伤害");
                await Hit(V(8,11) + 2 * cost); await ResolvePayment(cost);
                break;

            case "C01": await Hit(V(9,12) + (asleep ? 14 : 0)); break;
            case "C02": await Hit(V(8,11)); await Gain(2); break;
            case "C03": await Hit(V(6,9) + sleepy); break;
            case "C04": await Hit(V(3,6),asleep ? 2 : 1); if (asleep) await Gain(2); break;
            case "C05":
                bool wasSleeping = Sleeping;
                await Area(V(5,8)); if (wasSleeping) await Guard(6);
                break;
            case "C06":
                cost = await Decide($"追加 {3 * sleepy} 伤害和 7 格挡");
                await Hit(V(15,20) + cost * 3);
                if (cost > 0) await Guard(7);
                await ResolvePayment(cost);
                break;
            case "C07": await Hit(V(7,10)); if (spent > 0) await Draw(2); break;
            case "C08":
                await Hit(5);
                if (Target != null && Enemies.Contains(Target)) await Buff("weak", V(1,2), Target);
                if (asleep) await Gain(3);
                break;
            case "C09": await Hit(V(3,4), sleepy >= 8 ? 3 : 2); break;
            case "C10": await Hit(V(6,9)); if (CanSpend) await Draw(1); else await Gain(3); break;
            case "C11":
                cost = await Decide($"追加 {2 * sleepy} 伤害");
                await Hit(V(3,6) + cost * 2); await ResolvePayment(cost);
                break;
            case "C12": await Guard(V(7,10)); await Gain(3); break;
            case "C13": await Gain(V(3,5)); break;
            case "C14": await Guard(V(6,9)); if (CanSpend) await Draw(1); break;
            case "C15": await Guard(V(6,10)); if (spent > 0) await Gain(3); break;
            case "C16": await Gain(V(3,5)); await OptionalSleep();await Draw(1); break;
            case "C17": await Guard(V(4,7) + sleepy / 2); break;
            case "C18": await Draw(2); await Gain(V(1,3)); break;
            case "C19": await Guard(V(4,6)); if (!CanSpend) await Gain(1); break;
            case "C20": await Guard(V(7,10)); if (Sleeping) await Draw(2); break;

            case "U01":
                cost = await Decide($"追加 {4 * sleepy} 伤害");
                await Hit(V(12,16) + 4 * cost); await ResolvePayment(cost);
                break;
            case "U02": await Hit(V(9,12) + lastSpent); break;
            case "U03": await Hit(V(8,12) + (asleep ? 8 + sleepy : 0)); break;
            case "U04": await Hit(V(15,20)); await Gain(4); if (sleepy == 12) await Mana(1); break;
            case "U05": await Area(V(6,9), 1 + Enemies.Count(Asleep)); break;
            case "U06": await Hit(V(4,6), sleepy >= 10 ? 2 : 1); break;
            case "U07":
                cost = await Decide($"对全体追加 {sleepy} 伤害");
                await Area(V(5,8) + cost); await ResolvePayment(cost);
                break;
            case "U08": await Hit(V(7,11)); if (asleep || sleepy == 12) await Draw(2); break;
            case "U09": await Hit(7); n = await Gain(V(2,4)); if (n > 0) await Guard(3*n); break;
            case "U10": await Hit(V(11,16)); await OptionalSleep(); break;
            case "U11":
                await Hit(V(6,10));
                if (!asleep) await Gain(3);
                else if (Target != null && Enemies.Contains(Target)) await Buff("vulnerable", 2, Target);
                break;
            case "U12": await Hit(V(8,11)); if (CanSpend || spent > 0) await Guard(7); break;
            case "U13": await RequiredSleep(true); await Draw(V(1,2)); break;
            case "U14": await Guard(V(5,9)); await Gain(3); break;
            case "U15":
                if (await Pick("保留一张手牌", Hand) is { } kept) await Keep(kept);
                await Gain(2);
                if (up && bookmarkDraws < 2) { bookmarkDraws++; await Draw(1); }
                break;
            case "U16": n = await Gain(V(5,7)); if (n > 0) await Splash(2 * n); break;
            case "U17": await Draw(V(2,3)); await Mana(1); break;
            case "U18": await RequiredSleep(false); break;
            case "U19":
                await Gain(4);
                if (countingDraws < 2) { countingDraws++; await Draw(sleepy == 12 ? 2 : 1); }
                break;
            case "U20": await Gain(2); warm += V(6,10); break;
            case "U21":
                await Draw(V(3,4));
                if (await Pick("丢弃一张手牌", Hand) is { } discarded) await Toss(discarded);
                break;
            case "U22":
                cost = await Decide($"追加 {2*sleepy} 格挡");
                await Guard(V(12,17) + cost * 2); await ResolvePayment(cost);
                break;
            case "U23":
                foreach (var e in Enemies) await Buff("weak", V(1,2), e);
                await Guard(8);
                break;
            case "U24":
                if (await Pick("取回一张晚安或枕头重击", Discard.Where(c => Key(c) is "B03" or "B04")) is { } basic)
                { await ToHand(basic); if (up) await Free(basic); }
                break;
            case "U25": await Guard(V(6,10)); if (spent > 0) await Gain(lastSpent / 2); break;
            case "U26":
                await Guard(V(8,12));
                if (sleepy == 12) foreach (var c in Hand) await Keep(c);
                break;
            case "U27": noise++; break;
            case "U28": extra += V(1,2); break;
            case "U29": guardSleep += V(4,7); break;
            case "U30": regainSleep += V(3,5); break;
            case "U31": strength++; break;
            case "U32": highDraw++; break;
            case "U33": night += V(4,6); break;
            case "U34": spendDraw++; break;
            case "U35": rain += V(2,3); break;

            case "R01":
                cost = await Decide($"对全体追加 {2 * sleepy} 伤害");
                await Area(V(10,15) + 2 * cost); await ResolvePayment(cost);
                break;
            case "R02":
                await Hit(V(17,23));
                if (sleepy == 12 && Target != null && Enemies.Contains(Target)) await Hit(10);
                break;
            case "R03": await Hit(V(10,17)); if (asleep) await Gain(12 - sleepy); break;
            case "R04":
                cost = await Decide($"额外攻击 {sleepy / 3} 次");
                await Hit(V(5,7), 2 + cost / 3); await ResolvePayment(cost);
                break;
            case "R05": await Hit(V(10,13), asleep ? 2 : 1); if (asleep) await Mana(1); break;
            case "R06": await Area(V(8,10), 1 + sleepy / 6); break;
            case "R07": await Hit(V(5,6), 3); if (spent > 0) await Gain(4); break;
            case "R08": await Hit(10 + Math.Min(6, totalSpent) * V(6,8)); break;
            case "R09":
                if (!CanSpend || !HasTarget) break;
                cost = Pay();
                foreach (var e in Enemies.Where(CanSleep).ToArray()) await Drowse(e);
                await ResolvePayment(cost);
                break;
            case "R10": await Gain(sleepy); if (up) await Draw(2); break;
            case "R11": await RequiredSleep(false); break;
            case "R12": await Gain(12 - sleepy); break;
            case "R13": await Gain(2); await Guard(7); if (Sleeping) await Mana(2); break;
            case "R14": await Gain(Math.Max(0, lastSpent - sleepy)); await Draw(2); break;
            case "R15":
                await Guard(V(10,16) + sleepy);
                if (sleepy == 12) await Buff("artifact", 1);
                break;
            case "R16":
                if (await Pick("选择本回合免费的牌", Deck) is { } pick)
                { await ToHand(pick); await Free(pick); }
                break;
            case "R17":
                cost = Pay();
                if (cost > 0) { await Mana(V(2,3)); await Draw(cost / 4); await ResolvePayment(cost); }
                break;
            case "R18": loop++; break;
            case "R19": dreamDamage += V(14,20); break;
            case "R20": spring++; break;
            case "R21": bookmark += V(3,5); break;
            case "R22": birthday++; break;
            case "R23": stage++; stageDraw += V(2,3); break;
            case "R24": breeze += V(7,11); breezeCards++; break;
            case "R25": workout++; break;
            case "A01": contract++; contractDamage += V(7,12); break;
            case "A02": await Gain(12 - sleepy); await Add("B03", 1, up); await Add("B04", 1, up); break;

            case "M01":
                n = V(5,8) + sleepy / 3;
                await Guard(n); await Guard(n, Ally);
                break;
            case "M02": await Draw(V(2,3), Ally); if (Sleeping) await Mana(1, Ally); break;
            case "M03": await Gain(V(4,7)); if (sleepy > 0) await Guard(sleepy, Ally); break;
            case "M04": allyBlock += V(6,10); break;
            case "M05": await RequiredSleep(false); foreach (var ally in Friends) await Draw(2, ally); break;
        }
    }
}
