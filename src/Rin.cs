using System;

namespace Tea;

internal sealed partial class RinKit : Kit
{
    private int reserve, pending, hits, paidHits, heals, totalHealed, landingRefunds;
    private bool paid, brewed, rewardReady, cellarRaised, crossedDown, crossedUp;
    private int lastHp, startingWine;
    private bool inTurn, restoring, finished;
    private readonly List<(int Remaining, int Amount)> delayed = [];
    private int thirdGuard, extraDraw, interview, shield, rush, tower;
    private int alternating, angel, ranked, winePowers, finals, pursuit, crystal;
    private int broadcast, returnBonus, countdown, station, lockOn;

    // Only the bonus to future starts belongs to the run. All other wine
    // bookkeeping lives in this combat, including the once-per-fight limit.
    internal int WineBonus { get; set; }
    internal int Wine => reserve;
    internal int StrengthPerCopy => reserve / 3;
    private int WineStrength => winePowers * StrengthPerCopy;
    internal int Pending => pending;
    internal int BrewHits => paidHits;
    internal int HealingCount { get; private set; }
    internal int VolleyHits => 1 + HealingCount;
    internal int VintageHeal(bool upgraded) => reserve * (upgraded ? 3 : 2) / 4;
    partial void SaveWineBonus(int amount);
    internal bool Low => HP * 2 <= MaxHP;
    private bool CanDrink(int amount) => HP < MaxHP && reserve >= amount;
    public override string Status =>
        $"{(Low ? "莽宫莽形态" : "普通形态")} · 红酒 {reserve} · 待酿 {pending}（{paidHits}/3） · 命中 {hits} 段 · 醉酒 {heals} 次 · 本场回血 {HealingCount} 次";

    public override Task Start()
    {
        reserve = startingWine = (EnhancedStarter ? 9 : 6) + WineBonus;
        lastHp = HP;
        return Task.CompletedTask;
    }

    private static int Cost(string id, bool up) => id switch
    {
        "B03" or "C05" or "C06" or "U03" or "U12" or "U14" or "A01" or "M03" => 2,
        "C13" or "U15" or "U26" or "R05" or "R14" or "M04" => 3,
        "U05" or "R02" => 4,
        "R10" => up ? 3 : 5,
        _ => 0
    };

    public override bool Can(string id, bool up) => HP > Cost(id, up) && (id != "U36" || reserve >= 4);

    // Pay only the difference. Other Strength and temporary Strength remain
    // independent, even when a second copy is played at a nonzero reserve.
    private async Task ChangeWine(int amount, int powers = 0)
    {
        int before = WineStrength;
        reserve += amount;
        winePowers += powers;
        int change = WineStrength - before;
        if (change > 0) await Buff("str", change);
        else if (change < 0) await WithdrawWineStrength(-change);
    }

    private async Task Brew(int amount)
    {
        bool startedLow = Low;
        int before = HP;
        await Lose(amount);
        int actual = Math.Clamp(before - HP, 0, amount);
        if (actual == 0) return;
        pending += actual;
        if (!paid)
        {
            paid = true;
            if (rush > 0) await Guard(rush);
            if (ranked > 0 && Low) await Draw(ranked);
            if (finals > 0) await Buff("tempStr", finals);
        }
        if (!startedLow && Low && !crossedDown)
        {
            crossedDown = true;
            if (countdown > 0) await Buff("str", countdown);
        }
    }

    private async Task Restore(int n)
    {
        if (HP <= 0 || n <= 0) return;
        int before = HP;
        restoring = true;
        try { await Heal(n); }
        finally { restoring = false; lastHp = HP; }
        await CountHealing(before);
    }

    // The game reports the requested heal, including overflow. Count the event
    // once even at full HP, but only credit real HP gain to 满场欢呼.
    public Task OnHeal(int n)
    {
        int before = lastHp;
        lastHp = HP;
        if (finished || restoring || n <= 0 || HP <= 0) return Task.CompletedTask;
        return CountHealing(Math.Max(before, HP - n));
    }

    private async Task CountHealing(int before)
    {
        HealingCount++;
        totalHealed += Math.Max(0, HP - before);
        if (!inTurn) return;
        bool startedLow = before * 2 <= MaxHP;
        heals++;
        if (heals == 1 && interview > 0) await Draw(interview);
        if (heals <= 2)
        {
            if (shield > 0) await Guard(shield);
            if (pursuit > 0 && Lowest is { } enemy) await Fixed(pursuit, enemy);
        }
        if (startedLow && !Low && !crossedUp)
        {
            crossedUp = true;
            await RewardKey();
            if (angel > 0) await Buff("str", angel);
            if (returnBonus > 0) { await Mana(returnBonus); await Guard(returnBonus * 10); }
        }
    }

    public override async Task Turn()
    {
        inTurn = true;
        lastHp = HP;
        pending = hits = paidHits = heals = landingRefunds = 0;
        paid = brewed = rewardReady = crossedDown = crossedUp = false;
        if (Low)
        {
            if (extraDraw > 0) await Draw(extraDraw);
            if (crystal > 0) await Buff("str", crystal);
        }
        if (lockOn > 0) await MarkAll("vulnerable", lockOn);
        // A separate entry for each source keeps two small heals distinct.
        for (int i = 0; i < delayed.Count; )
        {
            var (remaining, amount) = delayed[i];
            if (remaining == 1) delayed.RemoveAt(i);
            else delayed[i++] = (remaining - 1, amount);
            await Restore(amount);
        }
    }

    public override async Task End()
    {
        if (Low && tower > 0) await Guard(tower);
        pending = paidHits = 0;
        inTurn = false;
    }

    public override async Task Win()
    {
        finished = true;
        inTurn = false;
        int amount = reserve;
        reserve = pending = paidHits = 0;
        if (amount > 0) await Heal(amount);
    }

    private async Task Shoot(int damage, int times = 1, bool all = false)
    {
        // Count only segments that started with a live target. One AoE = one segment.
        for (int i = 0; i < times; i++)
        {
            if (all ? Enemies.Length == 0 : Target is not { IsHittable: true }) break;
            if (all) await Area(damage);
            else await Hit(damage);
            await CountHits(1);
        }
    }

    internal async Task CountHits(int segments)
    {
        for (int i = 0; i < segments; i++)
        {
            hits++;
            // Segments before the first payment and surplus hits after a batch
            // never count towards another batch. This includes foreign cards.
            if (pending > 0 && ++paidHits == 3)
            {
                int batch = pending;
                pending = paidHits = 0;
                await ChangeWine(batch);
                if (!brewed) rewardReady = true;
                brewed = true;
            }
            if (hits == 3 && thirdGuard > 0) await Guard(thirdGuard);
            if (hits == 6 && broadcast > 0) { await Mana(broadcast); await Draw(2 * broadcast); }
        }
    }

    public override async Task After()
    {
        // The first-batch bonuses apply after the attack's remaining segments.
        if (!rewardReady) return;
        rewardReady = false;
        if (alternating > 0) await Buff("tempStr", alternating);
        if (station > 0) { await Mana(station); await Draw(station); }
    }

    private async Task Mark(string effect, int n)
    {
        if (Target is { IsAlive: true }) await Buff(effect, n, Target);
    }

    private async Task MarkAll(string effect, int n)
    {
        foreach (var enemy in Enemies) await Buff(effect, n, enemy);
    }

    private async Task Fetch(bool free)
    {
        var options = Discard.Where(card => card.Type == CardType.Attack).ToArray();
        if (options.Length == 0) return;
        var card = await Pick("拿回一张攻击牌", options);
        if (card == null) return;
        await ToHand(card);
        if (free) await Free(card);
    }

    public override async Task Play(string id, bool up)
    {
        int payment = Cost(id, up);
        if (payment > 0)
        {
            if (HP <= payment) return;
            await Brew(payment);
        }
        switch (id)
        {
            case "B01": await Shoot(V(6, 9)); break;
            case "B02": await Guard(V(5, 8)); break;
            case "B03": await Shoot(V(12, 15)); break;
            case "B04": await Guard(V(8, 11)); if (paid) await Draw(1); break;

            case "C01": await Shoot(V(3, 4), 3); break;
            case "C02": await Shoot(V(10, 13) + (Low ? 12 : 0)); break;
            case "C03":
                bool supplied = heals > 0 || reserve >= 9;
                await Shoot(V(8, 11));
                if (supplied) await Shoot(7, 2);
                break;
            case "C04": await Shoot(V(5, 6), Low ? 4 : 2); break;
            case "C05": await Shoot(V(6, 8), 2); break;
            case "C06": await Shoot(V(7, 10)); break;
            case "C07": await Shoot(V(8, 11)); await Guard(Low ? 10 : 5); if (Low) await Mark("vulnerable", 1); break;
            case "C08": await Shoot(V(4, 6), 2); if (heals > 0) await Draw(2); break;
            case "C09": await Shoot(V(6, 9), 1, true); break;
            case "C10": await Shoot(6); await Mark("vulnerable", V(1, 2)); break;
            case "C11": await Shoot(V(13, 18)); if (paid) await Shoot(6); break;
            case "C12": await Shoot(V(9, 13)); await Restore(3); await Shoot(6); await Draw(1); break;
            case "C13": await Mana(1); await Draw(V(1, 2)); break;
            case "C14": await Draw(1 + (Low ? V(1, 2) : 0)); break;
            case "C15": await Restore(V(3, 4));await Draw(1); break;
            case "C16": await Guard(V(6, 9) + (paid ? 5 : 0)); break;
            case "C17": await Guard(V(7, 10)); if (Low) await MarkAll("weak", 2); break;
            case "C18": await Guard(V(9, 12)); if (heals > 0 || reserve >= 8) await Draw(2); break;
            case "C19": await Draw(2); await Guard(V(3, 6)); break;
            case "C20": await Guard(V(9, 12)); break;

            case "U01": await Shoot(V(4, 5), 2, true); if (paid) await MarkAll("weak", 1); break;
            case "U02": await Shoot(V(9, 12)); if (Low) await Mark("weak", 2); break;
            case "U03": await Shoot(V(4, 5), 3); break;
            case "U04": await Shoot(V(4, 5), 4 + Math.Min(2, heals)); break;
            case "U05": await Shoot(V(14, 19), 1, true); if (Low) await MarkAll("vulnerable", 2); break;
            case "U06": await Shoot(V(9, 14)); if (Low) { await Restore(5); await Shoot(7); } break;
            case "U07": await Shoot(V(3, 5), paid ? 2 : 1); break;
            case "U08": await Shoot(6, 2, true); await Guard(V(6, 11)); break;
            case "U09": await Shoot(V(8, 12)); if (Low) await Draw(2); break;
            case "U10":
                bool volley = reserve >= 2;
                if (volley) await ChangeWine(-2);
                await Shoot(V(6, 8), volley ? 3 : 2, true);
                break;
            case "U11": await Shoot(V(10, 14)); if (Low || heals > 0) await Guard(10); if (heals > 0) await Shoot(5); break;
            case "U12": await Mark("vulnerable", V(1, 2)); await Shoot(4, 2); break;
            case "U13": await Guard(V(9, 12)); delayed.Add((3, 2)); break;
            case "U14": await Guard(V(8, 12)); break;
            case "U15": await Draw(V(3, 4)); if (Low) await Mana(1); break;
            case "U16": await Guard(V(15, 20) + (Low ? 9 : 0)); break;
            case "U17":
                if (CanDrink(2))
                {
                    await ChangeWine(-2);
                    int beforeToast = HP;
                    await Restore(2);
                    if (HP > beforeToast) await Buff("tempStr", 2);
                }
                await Draw(V(1, 2));
                break;
            case "U18": await Buff("tempStr", V(2, 3)); if (paid) await Draw(1); break;
            case "U19": await Guard(V(8, 13)); if (Low) await Restore(4); break;
            case "U20": await Guard(V(4, 8)); if (Low) await Mana(1); break;
            case "U21": await Draw(V(2, 3)); if (heals > 0 || reserve >= 8) await Mana(1); break;
            case "U22": await Guard(8); await Buff("artifact", 1); break;
            case "U23": await Guard((heals > 0 ? 13 : 6) + V(0, 4)); break;
            case "U24": await MarkAll("weak", 2); await Draw(V(1, 2)); break;
            case "U25": await Fetch(false); if (up) await Mana(1); break;
            case "U26": await Guard(V(10, 15)); delayed.Add((1, 3)); break;
            case "U27": thirdGuard += V(5, 8); break;
            case "U28": extraDraw++; break;
            case "U29": interview += V(1, 2); break;
            case "U30": shield += V(4, 6); break;
            case "U31": rush += V(5, 8); break;
            case "U32": tower += V(7, 10); break;
            case "U33": alternating += V(1, 2); break;
            case "U34": angel++; break;
            case "U35": ranked += V(1, 2); break;
            case "U36":
                if (reserve < 4) break;
                await ChangeWine(-4);
                await Restore(V(4, 6));
                break;
            case "U37": await Shoot(reserve); break;
            case "U38": await ChangeWine(0, powers: 1); break;

            case "R01": await Shoot(V(16, 21) + Math.Min(24, ((MaxHP - HP) / 4) * 2)); break;
            case "R02": await Shoot(V(4, 5), 6); break;
            case "R03": await Shoot(V(12, 18) + Math.Min(32, 2 * totalHealed), 1, true); break;
            case "R04":
                await Shoot(V(12, 18));
                if (Low) { await Shoot(12); await Restore(6); }
                break;
            case "R05": await Shoot(V(4, 6), Low ? 5 : 3); break;
            case "R06": await Shoot(V(8, 10), 1 + (paid ? 1 : 0) + (heals > 0 ? 1 : 0)); break;
            case "R07": await Shoot(V(30, 40) + (Low ? 18 : 0)); break;
            case "R08": await Shoot(V(18, 24), 1, true); await MarkAll("weak", 2); break;
            case "R09":
                if (CanDrink(3)) { await ChangeWine(-3); await Restore(6); }
                await Draw(2);
                break;
            case "R10": await Mana(2); await Draw(2); break;
            case "R11": delayed.Add((3, 3)); break;
            case "R12": await Guard(V(12, 17)); if (Low) await Mark("str", -3); break;
            case "R13": await Fetch(paid || heals > 0); break;
            case "R14": await Buff("tempStr", V(3, 5)); if (Low) await Mana(1); break;
            case "R15":
                bool wasLow = Low;
                await Restore(V(4, 6));
                if (wasLow) await Restore(2);
                break;
            case "R16": await Draw(4); await Guard(V(8, 14)); break;
            case "R17":
                await ChangeWine(V(4, 6));
                if (!cellarRaised)
                {
                    cellarRaised = true;
                    WineBonus++;
                    SaveWineBonus(WineBonus);
                }
                await Draw(1);
                break;
            case "R18": finals += V(2, 3); break;
            case "R19": pursuit += V(9, 12); break;
            case "R20": crystal += 2; break;
            case "R21": broadcast++; break;
            case "R22": returnBonus++; break;
            case "R23": countdown += V(2, 3); break;
            case "R24": station++; break;
            case "R25": lockOn++; break;
            case "R26": await Restore(VintageHeal(up)); break;
            case "R27": await Shoot(V(4, 5), VolleyHits); break;

            case "A01": await Shoot(V(7, 9), Low ? 3 : 2); break;
            case "A02":
                await Guard(V(10, 14));
                if (paid) await Draw(1);
                if (heals > 0 && landingRefunds < 2) { landingRefunds++; await Mana(1); }
                break;
            case "M01": await Guard(V(9, 13), Ally); if (Low) await Guard(V(9, 13)); break;
            case "M02": await Restore(V(4, 6)); await Heal(V(4, 6), Ally); break;
            case "M03":
                await Shoot(V(3, 5), 3);
                foreach (var friend in Friends) await Draw(1, friend);
                break;
            case "M04": await Guard(V(12, 18), Ally); await Mana(1, Ally); break;
            case "M05":
                bool draw = Low || heals > 0;
                await Buff("tempStr", V(1, 2));
                if (draw) await Draw(1);
                foreach (var friend in Friends)
                {
                    await Buff("tempStr", V(1, 2), friend);
                    if (draw) await Draw(1, friend);
                }
                break;
        }
    }
}
