namespace Tea;

internal sealed partial class AineKit : Kit
{
    // Preserve the order of selection, even when the hand is subsequently rearranged.
    readonly List<CardModel> frozen = [];
    CardModel[] kept = [];
    int coldPlays, hotPlays, middlePlays, nextAttack, kitchenBonus;
    bool contrast;

    // Passive effects store the combined value of the powers actually played.
    int freezeBlock, fryingPan, panGuard, soda, coldDraw, butter, coldPlate, peach, contrastBlock, stars;
    int queenDraw, queenEnergy, slowCook, preheat, cycle, quench, refill, spatula, spatulaPlus;
    int menu, dinner;

    // Only explicit effects on the played card are temperature keywords.
    // Passive powers and cards that read the counters do not advance them.
    internal static (bool cold,bool hot) Keywords(string id) => id switch
    {
        "B04" or "C05" or "U08" or "U19" or "R15" or "A01" or "M04" => (true,true),
        "C01" or "C08" or "C12" or "C13" or "U06" or "U10" or "U16" or "U22" or "R07" => (true,false),
        "C02" or "C03" or "C07" or "C17" or "U03" or "U05" or "U07" or "U11" or "U21"
            or "R03" or "R05" or "R06" or "M02" => (false,true),
        _ => (false,false)
    };

    internal static (bool cold,bool hot) Edges(string id,int index,int count)
    {
        var (cold,hot) = Keywords(id);
        return (cold && count>0 && index==0, hot && count>0 && index==count-1);
    }

    public override string Status =>
        $"冷冻 {coldPlays} · 炙热 {hotPlays} · 冷藏 {frozen.Count} · 温差{(contrast ? "√" : "×")}"
        + (nextAttack > 0 ? $" · 添火 {nextAttack}" : "")
        + (kitchenBonus > 0 ? $" · 菜单+{kitchenBonus}" : "");

    public override async Task Turn()
    {
        coldPlays = hotPlays = middlePlays = nextAttack = 0;
        contrast = false;
        var hand = Hand;
        kept = frozen.Where(c => hand.Contains(c)).ToArray();
        frozen.Clear();
        if (kept.Length > 0)
        {
            if (coldPlate > 0) await Guard(coldPlate);
            if (slowCook > 0) await Buff("str", slowCook * Math.Min(2, kept.Length));
        }
    }

    public override async Task Drawn()
    {
        if (spatula > 0) await Add("B03", spatula);
        if (EnhancedStarter) await Add("T01");
        if (spatulaPlus > 0) await Add("B03", spatulaPlus, true);
        foreach (var c in kept.Reverse())
            if (Hand.Contains(c)) await Move(c, 0);
    }

    async Task<int> Freeze(int count)
    {
        int result = 0;
        while (result < count)
        {
            var choices = Hand.Where(c => !frozen.Contains(c)).ToArray();
            if (choices.Length == 0) break;
            var card = await Pick($"冷藏一张牌（还可选 {count - result} 张）", choices, true);
            if (card == null) break;
            await Keep(card);
            frozen.Add(card);
            result++;
            if (frozen.Count == 1 && freezeBlock > 0) await Guard(freezeBlock);
        }
        return result;
    }

    async Task Arrange(bool rightOnly = false)
    {
        if (Hand.Length < 2) return;
        var card = await Pick(rightOnly ? "选一张牌移到最右" : "选一张牌移到一端", Hand, true);
        if (card == null) return;
        bool right = rightOnly || await PickEdge(card) == 1;
        await Move(card, right ? Hand.Length - 1 : 0);
    }

    async Task SwapEnds()
    {
        var cards = Hand;
        if (cards.Length < 2) return;
        await Move(cards[^1], 0);
        await Move(cards[0], cards.Length - 1);
    }

    async Task Flip()
    {
        foreach (var card in Hand.Skip(1)) await Move(card, 0);
    }

    async Task AllDebuff(string kind, int amount)
    {
        foreach (var enemy in Enemies) await Buff(kind, amount, enemy);
    }

    public override async Task Play(string id, bool up)
    {
        // The game already moved the card out of the hand. Use the snapshot
        // taken before the play, including both edges on a singleton.
        var (cold, hot) = Edges(id, Index, HandSize);
        bool middle = Index > 0 && Index < HandSize - 1;
        int previousHot = hotPlays;
        bool wasFrozen = kept.Contains(Current);
        bool hadFrozen = frozen.Count > 0;
        if (cold) coldPlays++;
        if (hot) hotPlays++;
        if (middle) middlePlays++;
        bool madeContrast = !contrast && coldPlays > 0 && hotPlays > 0;
        contrast |= madeContrast;

        // Spend once per card, keeping the bonus for every hit and follow-up.
        int bonus = hot && Attack ? nextAttack : 0;
        if (bonus > 0) nextAttack = 0;
        Creature? victim = Target != null && Enemies.Contains(Target) ? Target : Lowest;
        bool Alive() => victim != null && Enemies.Contains(victim);
        async Task Strike(int damage, int times = 1)
        {
            if (times > 0 && Alive()) await Hit(damage + bonus, times, victim);
        }
        async Task Sweep(int damage)
        {
            if (Enemies.Length > 0) await Area(damage + bonus);
        }
        async Task Debuff(string kind, int amount)
        {
            if (Alive()) await Buff(kind, amount, victim);
        }

        switch (id)
        {
            case "T01":
                await Arrange();
                if (up) await Draw(1);
                break;
            case "B01": await Strike(V(6, 9)); break;
            case "B02": await Guard(V(5, 8)); break;
            case "B03": await Guard(V(4, 6)); await Arrange(); break;
            case "B04":
                await Strike(V(9, 12));
                if (cold) await Guard(4);
                if (hot) await Strike(4);
                break;

            case "C01": await Strike(V(7, 10)); if (cold) await Debuff("weak", 1); break;
            case "C02": await Strike(V(7, 10) + (hot ? 11 : 0)); break;
            case "C03": await Strike(V(7, 10)); if (hot) { nextAttack += 8; await Draw(1); } break;
            case "C04": await Strike(V(3, 5) + (hadFrozen ? 4 : 0)); break;
            case "C05":
                await Strike(V(7, 10));
                if (cold) await Freeze(1);
                if (hot) await Debuff("vulnerable", 1);
                break;
            case "C06": await Sweep(V(7, 10) + (contrast ? 2 : 0)); break;
            case "C07":
                await Strike(V(8, 11));
                if (hot) await Draw(1);
                if (madeContrast) await Draw(1);
                break;
            case "C08": await Strike(V(4, 6)); if (cold) await SwapEnds(); break;
            case "C09": await Strike(V(16, 21)); if (previousHot > 0) await Strike(12); break;
            case "C10": await Strike(V(5, 6), 2); break;
            case "C11": await Sweep(V(12, 16)); break;
            case "C12": await Strike(V(9, 12)); if (cold) await Draw(1); break;
            case "C13": await Guard(V(8, 11)); if (cold) await Freeze(1); break;
            case "C14": await Guard(V(3, 5)); await Flip(); break;
            case "C15": await Guard(V(7, 10)); await SwapEnds(); break;
            case "C16": await Guard(V(5, 8)); if (await Freeze(1) > 0) await Draw(1); break;
            case "C17": await Guard(V(6, 9) + (hot ? 5 : 0)); if (hot) await Draw(1); break;
            case "C18": await Draw(V(2, 3) + (middle ? 1 : 0)); break;
            case "C19": await Guard(V(8, 11)); if (contrast) await Freeze(2); break;
            case "C20":
                if (Hand.Length > 1) await Move(Hand[0], Hand.Length - 1);
                await Guard(V(2, 5));
                break;

            case "U01": await Strike(V(8, 11)); if (contrast) await Strike(8); break;
            case "U02": await Strike(V(6, 9) + Math.Min(frozen.Count, 3) * 3); break;
            case "U03": await Strike(V(7, 9), hot ? 3 : 2); break;
            case "U04": await Strike(V(8, 12)); if (wasFrozen) await Debuff("weak", 2); break;
            case "U05": await Sweep(V(7, 10)); if (hot) await AllDebuff("vulnerable", 2); break;
            case "U06": await Strike(V(4, 7)); if (cold) await Strike(madeContrast ? 7 : 3); break;
            case "U07": await Strike(V(8, 11) + (wasFrozen ? 7 : 0) + (hot ? 3 : 0)); break;
            case "U08":
                await Strike(V(14, 19));
                if (cold) await Strike(7);
                if (hot) await Freeze(2);
                break;
            case "U09": await Strike(V(6, 10)); await Draw(1); break;
            case "U10":
                await Strike(V(9, 12));
                if (cold) await Guard(4);
                if (contrast) await Guard(4);
                break;
            case "U11":
                await Strike(V(7, 10));
                await Flip();
                if (hot) nextAttack += madeContrast ? 8 : 4;
                break;
            case "U12":
                if (Alive()) await CreatureCmd.LoseBlock(Ctx, victim!, victim!.Block, Me);
                await Strike(V(15, 21));
                break;
            case "U13": await Draw(V(2, 3)); await Freeze(2); break;
            case "U14": if (await Freeze(1) > 0) await Guard(V(4, 7)); break;
            case "U15": await Guard(V(12, 17) + 4 * Math.Min(3, kept.Length)); break;
            case "U16":
                await Draw(V(2, 3));
                await Flip();
                if (cold) await Draw(1);
                if (madeContrast) await Mana(1);
                break;
            case "U17": await Guard(V(7, 10) + Math.Min(previousHot, 3) * 4); break;
            case "U18": await Draw(V(1, 2)); if (contrast) await Mana(1); break;
            case "U19":
                if (cold) await Draw(2);
                if (hot) await Freeze(2);
                await Guard(V(6, 9));
                break;
            case "U20": await Draw(V(2, 3)); await Arrange(); break;
            case "U21": await AllDebuff("weak", V(2, 3)); if (hot) await Splash(6); break;
            case "U22":
                await Guard(V(8, 12));
                if (cold) await Draw(1);
                if (madeContrast) await Freeze(1);
                break;
            case "U23": await Buff("nextEnergy", 1); await Freeze(V(1, 2)); break;
            case "U24": await Guard(V(7, 10)); await SwapEnds(); if (contrast) await Guard(7); break;
            case "U25": await Guard(V(15, 20)); await AllDebuff("weak", 1); break;
            case "U26":
                if (Hand.Length > 1) await Move(Hand[^1], 0);
                await Draw(V(2, 3));
                break;
            case "R01": await Sweep(V(10, 14) + Math.Min(frozen.Count, 3) * 5); break;
            case "R02": await Strike(V(14, 19) + Math.Min(previousHot, 3) * 6); break;
            case "R03": await Strike(V(9, 11), madeContrast ? 3 : hot ? 2 : 1); break;
            case "R04": await Strike(V(15, 19), wasFrozen ? 2 : 1); break;
            case "R05":
                await Sweep(V(13, 17));
                if (hadFrozen) await Sweep(6);
                if (hot) await AllDebuff("weak", 2);
                break;
            case "R06": await Strike(V(9, 11), hot ? 4 : 3); if (contrast) await Guard(8); break;
            case "R07":
                await Strike(V(10, 15));
                if (cold) await Freeze(1);
                if (madeContrast) await Debuff("str", -2);
                break;
            case "R08": await Strike(V(10, 13), 1 + Math.Min(2, Math.Min(coldPlays, hotPlays))); break;
            case "R09":
                await Guard(V(8, 12));
                int count = await Freeze(3);
                for (int i = 0; i < count; i++) await Guard(3);
                break;
            case "R10": nextAttack += V(12, 17); await Arrange(true); break;
            case "R11":
                await Draw(V(2, 3));
                if (hadFrozen) await Mana(Math.Min(2, frozen.Count));
                break;
            case "R12": await Draw(V(3, 4)); if (contrast) await Mana(2); break;
            case "R13":
                var attack = await Pick("取回一张攻击", Discard.Where(c => c.Type == CardType.Attack));
                if (attack != null)
                {
                    await ToHand(attack);
                    if (Hand.Contains(attack))
                    {
                        await Move(attack, Hand.Length - 1);
                        if (contrast) await Free(attack);
                    }
                }
                break;
            case "R14":
                await Guard(V(10, 13));
                if (contrast) await Buff("nextBlock", V(10, 13));
                break;
            case "R15":
                await Draw(V(1, 2));
                if (cold) await Draw(1);
                if (hot) await Mana(1);
                break;
            case "R16": await Heal(V(4, 6)); await Guard(7); break;
            case "R17":
                for (int i = 0; i < 2 && Hand.Length > 0; i++)
                {
                    var chosen = await Pick($"消耗一张牌，抽两张（还可选 {2 - i} 张）", Hand, true);
                    if (chosen == null) break;
                    await Remove(chosen);
                    await Draw(2);
                }
                break;

            case "A01":
                await Strike(V(12, 17));
                await Guard(8);
                if (cold) await Freeze(1);
                if (hot) await Strike(6);
                break;

            case "M01": await Guard(V(8, 12), Ally); await Freeze(1); break;
            case "M02":
                await Strike(V(10, 14));
                if (hot) foreach (var friend in Friends) await Guard(4, friend);
                break;
            case "M03":
                await Draw(1);
                await Draw(1, Ally);
                if (contrast)
                {
                    await Guard(V(5, 8));
                    await Guard(V(5, 8), Ally);
                }
                break;
            case "M04":
                await Mana(1, Ally);
                if (cold) await Guard(10, Ally);
                if (hot) await Draw(2, Ally);
                break;
        }

        // Only 使徒的菜单 grants these bonuses, from stacks earned on prior plays.
        if (kitchenBonus > 0)
        {
            if (cold) await Guard(kitchenBonus);
            if (hot && Lowest is { } enemy) await Fixed(kitchenBonus, enemy);
        }
        if (cold && coldPlays == 1)
        {
            if (coldDraw > 0) await Draw(coldDraw);
            if (quench > 0) await Guard(quench);
        }
        if (hot && hotPlays == 1)
        {
            nextAttack += butter;
            if (hadFrozen && peach > 0) await Buff("str", peach);
            if (quench > 0) await Guard(quench);
        }
        if (hot && hotPlays == 2)
        {
            if (fryingPan > 0) { await Guard(panGuard); await Splash(fryingPan); }
            if (contrast && refill > 0)
            {
                await Draw(refill * 2);
                await Mana(refill);
            }
        }
        if (hot && hotPlays <= 3 && preheat > 0 && Lowest != null) await Fixed(preheat, Lowest);
        if (middle && middlePlays == 1 && stars > 0) await Guard(stars);
        if (madeContrast)
        {
            if (soda > 0) await Splash(soda);
            if (contrastBlock > 0) await Guard(contrastBlock);
            if (queenDraw > 0) await Draw(queenDraw);
            if (queenEnergy > 0) await Mana(queenEnergy);
            if (hadFrozen && cycle > 0) await Buff("dex", cycle);
            if (dinner > 0) foreach (var friend in Friends) await Draw(dinner, friend);
            kitchenBonus += menu;
        }

        // A power cannot trigger retroactively on its own play.
        switch (id)
        {
            case "U27": freezeBlock += V(4, 6); break;
            case "U28": fryingPan += V(7, 10); panGuard += 4; break;
            case "U29": soda += V(5, 8); break;
            case "U30": coldDraw += V(1, 2); break;
            case "U31": butter += V(5, 8); break;
            case "U32": coldPlate += V(6, 9); break;
            case "U33": peach++; if (up) await Buff("str", 1); break;
            case "U34": contrastBlock += V(5, 8); break;
            case "U35": stars += V(4, 7); break;
            case "R18": queenDraw += V(1, 2); queenEnergy++; break;
            case "R19": slowCook++; break;
            case "R20": preheat += V(5, 7); break;
            case "R21": cycle++; if (up) await Buff("dex", 1); break;
            case "R22": quench += V(5, 7); break;
            case "R23": refill++; break;
            case "R24": if (up) spatulaPlus++; else spatula++; break;
            case "R25": await Buff("machineLearning", 1); break;
            case "A02": menu++; if (up) kitchenBonus++; break;
            case "M05": dinner++; break;
        }
    }
}
