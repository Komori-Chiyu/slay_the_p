namespace Tea;

internal sealed partial class OtoKit : Kit
{
    int scales, deals, totalDeals, groupOrders;
    int clawBonus, zeroAttacks;
    bool clawPlayed;
    int nextEnergy, nextDraw;
    int savings, dragonSpeech, dailySharpen, insurance, customers, zeroGuard, scaleGuard, comboDraw;
    int scaleArmor, membership, glitter, awakening, pearl, miserCards, miserSharpen;
    int rebate, rebatePlus, practice, practicePlus, fund, guild;
    // Each copy of 龙宫落成 begins counting from the moment it was played.
    readonly List<(int Start, int Strength)> palaces = [];

    internal static int ScaleCount(int gold) => Math.Clamp(gold / 40, 0, 6);
    internal static int Interest(int gold) => 6 + Math.Max(0, gold) / 100 * 3;
    internal bool StartedWithFullScales { get; private set; }

    public override string Status =>
        $"亮鳞 {scales} · 龙爪 +{clawBonus} · 零费攻击 {zeroAttacks} · 成交 {deals}（累计 {totalDeals}）· 预计利息 {Interest(Gold)}";

    public override Task Start()
    {
        scales = ScaleCount(Gold);
        StartedWithFullScales = scales == 6;
        if (EnhancedStarter) Sharpen(Math.Max(1, scales / 2));
        return Task.CompletedTask;
    }

    public override Task Win() => Earn(Interest(Gold));

    // The bonus lives on the kit, so a claw created later inherits all earlier hits.
    internal async Task GiftClaw(bool upgrade) => await Add("C03", 1, upgrade);
    internal void Sharpen(int n) => clawBonus += n;

    public override async Task Turn()
    {
        groupOrders = deals = zeroAttacks = 0;
        paidScales = false; clawPlayed = false;
        if (nextEnergy > 0) await Mana(nextEnergy);
        nextEnergy = 0;
        if (insurance > 0) await Guard(insurance);
        if (scaleArmor > 0) await Guard(scaleArmor);
        Sharpen(dailySharpen);
        if (practice > 0) await Add("C03", practice);
        if (practicePlus > 0) await Add("C03", practicePlus, true);
    }

    public override async Task Drawn()
    {
        if (nextDraw > 0) await Draw(nextDraw);
        nextDraw = 0;
    }

    public override async Task End()
    {
        if (deals == 0)
        {
            if (savings > 0) await Guard(savings);
            nextDraw += miserCards;
            Sharpen(miserSharpen);
        }
        if (pearl > 0 && zeroAttacks > 0 && Highest != null)
            await Fixed(pearl * Math.Min(zeroAttacks, 5), Highest);
    }

    static bool IsZeroAttack(CardModel card) =>
        card.Type == CardType.Attack && !card.EnergyCost.CostsX && card.EnergyCost.GetResolved() == 0;

    async Task Retrieve(int count, bool fromDeck = false, bool clawOnly = false)
    {
        string prompt = fromDeck ? "从抽牌堆拿一张零费攻击" :
            clawOnly ? "取回一张《龙爪》" : "取回一张零费攻击";
        for (int i = 0; i < count && Hand.Length < 10 && Enemies.Length > 0; i++)
        {
            var choices = (fromDeck ? Deck : Discard).Where(c => clawOnly ? Key(c) == "C03" : IsZeroAttack(c));
            var card = await Pick(prompt, choices, true);
            if (card == null) break;
            await ToHand(card);
        }
    }

    bool paidScales;
    async Task Light()
    {
        if (paidScales || !Late) return;
        paidScales = true;
        await Buff("str", 1);
    }

    async Task PlayedZeroAttack()
    {
        zeroAttacks++; await Light();
        if (zeroAttacks <= 3 && zeroGuard > 0) await Guard(zeroGuard);
        if (zeroAttacks == 1 && scaleGuard > 0) await Guard(scaleGuard);
        if (zeroAttacks != 3) return;
        if (comboDraw > 0) await Draw(comboDraw);
        if (awakening > 0)
        {
            await Buff("str", awakening);
            await Buff("dex", awakening);
        }
    }

    // Never pay automatically. Interest uses the balance after payment, independently of scales.
    async Task<bool> Buy(int price)
    {
        if (Enemies.Length == 0 || Gold < price) return false;
        int balance = Gold - price;
        int choice = await Choose($"加购 {price} 金？现有 {Gold} 金，利息 {Interest(Gold)} 金",
            "不加购", $"{price} 金 · 余 {balance} 金，利息 {Interest(balance)} 金");
        if (choice != 1 || Gold < price) return false;
        await Spend(price);
        ++deals;
        ++totalDeals; await Light();
        return true;
    }

    async Task Settle()
    {
        if (deals <= 2 && dragonSpeech > 0 && Highest != null) await Fixed(dragonSpeech, Highest);
        if (deals == 1)
        {
            await Mana(membership + (Late ? 1 : 0));
            if (Late)
            {
                await Guard(4);
                scales=Math.Min(6, scales+1);
            }
            if (rebate > 0) await Add("C03", rebate);
            if (rebatePlus > 0) await Add("C03", rebatePlus, true);
            if (glitter > 0) await Splash(glitter);
            if (customers > 0) await Draw(customers);
            if (guild > 0) foreach (var friend in Friends) await Guard(guild, friend);
        }
        foreach (var (start, strength) in palaces)
        {
            if (totalDeals - start is 3 or 6 or 9)
            {
                await Buff("str", strength);
                await Buff("dex", 1);
            }
        }
    }

    async Task AllDebuff(string name, int n)
    {
        foreach (var enemy in Enemies) await Buff(name, n, enemy);
    }

    public override async Task Play(string id, bool up)
    {
        int oldDeals = totalDeals;
        bool zero = IsZeroAttack(Current);
        Creature? victim = Target != null && Enemies.Contains(Target) ? Target : Lowest;
        bool Alive() => victim != null && Enemies.Contains(victim);
        async Task Strike(int damage, int times = 1)
        {
            if (Alive() && times > 0 && damage > 0) await Hit(damage, times, victim);
        }
        async Task Debuff(string kind, int amount)
        {
            if (Alive()) await Buff(kind, amount, victim);
        }

        switch (id)
        {
            case "B01": await Strike(V(6, 9)); break;
            case "B02": await Guard(V(5, 8)); break;
            case "B03":
                await Strike(V(6, 9) + scales);
                if (await Buy(4)) await Guard(4);
                break;
            case "B04": await Guard(V(7, 10)); await GiftClaw(false); break;

            case "C01": await Strike(V(7, 10) + (scales >= 2 ? 4 : 0)); break;
            case "C02": await Strike(V(8, 11)); if (Alive() && await Buy(8)) await Strike(17); break;
            case "C03":
                await Strike(V(3, 5) + clawBonus);
                Sharpen(2 + (clawPlayed ? 0 : fund));
                clawPlayed = true;
                break;
            case "C04": await Strike(V(12, 17) + 2 * scales); break;
            case "C05": await Strike(V(4, 6) + (scales >= 3 ? 3 : 0)); break;
            case "C06": await Strike(V(7, 11)); if (scales >= 2) Sharpen(1); break;
            case "C07": await Strike(V(3, 5) * (zeroAttacks > 0 ? 2 : 1)); break;
            case "C08": await Strike(V(7, 10)); if (Alive() && await Buy(4)) await Debuff("vulnerable", 2); break;
            case "C09": await Strike(V(3, 6) + (deals > 0 ? 7 : 0)); break;
            case "C10": await Area(V(6, 9)); if (await Buy(8)) await Area(9); break;
            case "C11": await Strike(V(4, 5), 2); break;
            case "C12": await Area(V(12, 16)); break;
            case "C13": await Guard(V(5, 8) + scales); break;
            case "C14": await Guard(V(7, 10)); if (await Buy(4)) await Draw(2); break;
            case "C15": await GiftClaw(up); await Draw(1); break;
            case "C16": await Guard(V(6, 9)); Sharpen(1); break;
            case "C17": await Guard(V(6, 9) + Math.Min(3, zeroAttacks) * 2); break;
            case "C18": await Draw(V(2, 3) + (scales >= 3 || deals > 0 ? 1 : 0)); break;
            case "C19": await Guard(V(3, 5)); if (await Buy(4)) await Guard(5); break;
            case "C20": await Guard(V(8, 11)); break;

            case "U01": await Strike(V(3, 4), 2 + scales / 2); break;
            case "U02": await Area(V(9, 13)); await Retrieve(Math.Min(2, scales / 2)); break;
            case "U03": await Strike(V(4, 8)); if (await Buy(4)) await Draw(1); break;
            case "U04": await Strike(V(13, 18) + 5 * Math.Min(4, deals)); break;
            case "U05":
                await Strike(V(9, 13));
                if (Alive() && scales > 0 && await Buy(4)) await Strike(2 * scales);
                break;
            case "U06": await Strike(V(4, 5), 1 + Math.Min(3, zeroAttacks)); break;
            case "U07": await Strike(V(7, 10)); if (deals == 0) await Guard(6); break;
            case "U08":
                await Strike(V(8, 11));
                if (Alive() && await Buy(4)) { await Strike(5); Sharpen(1); }
                break;
            case "U09": await Area(V(3, 5)); if (zeroAttacks >= 2) await Area(3); break;
            case "U10": await Strike(V(16, 22)); if (Alive() && await Buy(8)) await Debuff("weak", 3); break;
            case "U11":
                await Strike(V(8, 11));
                await Debuff("weak", 1);
                await Debuff("vulnerable", 1);
                break;
            case "U12":
                if (Alive()) await CreatureCmd.LoseBlock(Ctx, victim!, victim!.Block, Me);
                await Strike(V(8, 12));
                break;
            case "U13": await Draw(V(1, 2)); if (await Buy(8)) await Mana(2); break;
            case "U14": await Guard(V(6, 10)); if (scales >= 2) await Retrieve(1, fromDeck: true); break;
            case "U15": await Retrieve(V(2, 3)); break;
            case "U16": await Guard(V(12, 17) + 2 * scales); break;
            case "U17": await Guard(V(9, 12)); if (await Buy(4)) nextEnergy++; break;
            case "U18": await GiftClaw(up); if (await Buy(8)) await Draw(3); break;
            case "U19": await Draw(V(2, 3)); await Retrieve(1, clawOnly: true); break;
            case "U20": await Guard(V(6, 10)); await Retrieve(1); break;
            case "U21": await Guard(V(6, 9)); if (deals > 0) await Draw(Math.Min(deals, 3)); break;
            case "U22": await Guard(V(5, 9)); if (scales > 0 && await Buy(4)) await Buff("tempStr", scales); break;
            case "U23": await AllDebuff("weak", V(1, 2)); Sharpen(1); break;
            case "U24": if (scales >= 3) await Mana(1); await Draw(V(1, 2)); break;
            case "U25":
                await Draw(V(3, 4));
                var waste = await Pick("消耗一张手牌", Hand, true);
                if (waste != null) await Remove(waste);
                break;
            case "U26": await Guard(7); await Heal(V(2, 4)); break;
            case "U27": savings += Math.Min(scales, V(4, 6)); break;
            case "U28": dragonSpeech += V(4, 6); break;
            case "U29": dailySharpen++; break;
            case "U30": if (scales >= 4) insurance += V(3, 5); break;
            case "U31": if (up) rebatePlus++; else rebate++; break;
            case "U32": customers += V(1, 2); break;
            case "U33": zeroGuard += V(2, 3); break;
            case "U34": scaleGuard += Math.Min(4, scales); break;
            case "U35": comboDraw += V(2, 3); break;

            case "R01": await Strike(V(13, 18) + scales * 3 + 3 * Math.Min(2, zeroAttacks)); break;
            case "R02": await Area(V(14, 19)); if (await Buy(12)) await Area(12); break;
            case "R03": await Strike(V(25, 32)); if (Alive() && await Buy(12)) await Strike(20); break;
            case "R04": await Area(V(10, 15)); await Retrieve(3); break;
            case "R05":
                await Strike(V(14, 20));
                if (Alive() && scales >= 2 && await Buy(8)) await Strike(6, scales / 2);
                break;
            case "R06": await Strike(V(10, 13), 1 + Math.Min(2, totalDeals / 2)); break;
            case "R07": await Strike(V(10, 14) + scales); if (zeroAttacks >= 2) await Mana(1); break;
            case "R08": await Strike(V(12, 17)); if (Alive() && await Buy(8)) await Debuff("str", -3); break;
            case "R09": await Guard(V(16, 22) + 3 * scales); break;
            case "R10": Sharpen(3); await Draw(V(1, 2)); break;
            case "R11":
                await Buff("tempStr", V(1, 2));
                if (await Buy(12)) { await Mana(2); await Draw(2); }
                break;
            case "R12":
                if (scales >= 2)
                {
                    await Mana(scales / 2);
                    await Draw(scales / 2);
                }
                break;
            case "R13": await Guard(V(8, 14)); if (zeroAttacks > 0) await Heal(2 * Math.Min(3, zeroAttacks)); break;
            case "R14":
                await Guard(V(9, 14));
                if (await Buy(8)) { await AllDebuff("weak", 2); await AllDebuff("vulnerable", 2); }
                break;
            case "R15":
                var chosen = await Pick("从弃牌堆取回一张牌", Discard);
                if (chosen != null)
                {
                    await ToHand(chosen);
                    if (Hand.Contains(chosen) && await Buy(8)) await Free(chosen);
                }
                break;
            case "R16": await Draw(V(3, 5)); if (scales >= 2) await Buff("tempStr", scales / 2); break;
            case "R17": await Draw(V(3, 5)); if (deals >= 2) await Mana(2); break;
            case "R18": palaces.Add((totalDeals, V(1, 2))); break;
            case "R19":
                if (scales >= 3) await Buff("dex", scales / 3);
                scaleArmor += scales;
                break;
            case "R20": membership++; break;
            case "R21": if (up) practicePlus++; else practice++; break;
            case "R22": glitter += scales * V(1, 2); break;
            case "R23": awakening++; break;
            case "R24": pearl += V(2, 3); break;
            case "R25": if (scales >= 3) { miserCards += V(1, 2); miserSharpen++; } break;

            case "A01":
                await Strike(V(10, 15) + 2 * scales);
                if (await Buy(4)) { await Guard(8); await Draw(1); }
                break;
            case "A02": fund += scales / 2; Sharpen(V(3, 5)); break;

            case "M01": await Guard(V(7, 11) + scales, Ally); break;
            case "M02":
                if (groupOrders++ >= 2) break;
                await Draw(1);
                await Draw(1, Ally);
                if (await Buy(4)) { await Draw(1); await Draw(1, Ally); }
                break;
            case "M03": await Guard(V(5, 9) + 2 * Math.Min(3, zeroAttacks), Ally); break;
            case "M04":
                await Area(V(15, 22));
                if (await Buy(8)) foreach (var friend in Friends) await Mana(1, friend);
                break;
            case "M05": guild += V(6, 9); break;
        }
        if (zero) await PlayedZeroAttack();
        // A purchased bonus resolves before what other powers do with the receipt.
        if (totalDeals > oldDeals) await Settle();
    }
}
