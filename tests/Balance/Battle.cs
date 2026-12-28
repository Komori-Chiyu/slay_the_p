namespace Tea;

record Hero(string Key, string Name, int Hp, CardModel[] Deck,
    IReadOnlyDictionary<string,CardModel> Cards, Func<Kit> Create);
record Scenario(string Name, int Hp, bool Elite, params (int Hits, int Damage)[] Pattern);
record struct Events(int Primary, int Secondary);
record struct Outcome(int Turn, int Hp, int Remaining, int Coins, Events Events)
{
    public bool Won => Hp > 0 && Remaining == 0;

    public (int, int, int) Rank(int hpWeight) =>
        (Won ? 2 : Hp > 0 ? 1 : 0, Hp * hpWeight - Remaining * 10, Coins);
}

// A depth-first walk of all menus, including choices that appear only after another
// choice. Replaying the committed prefix avoids cloning private lists and pet state.
sealed class DecisionPath
{
    readonly int[] choices = new int[512], arity = new int[512], best = new int[512];
    int cursor, committed, saved;

    public int Next(int count)
    {
        if (count <= 1) return 0;
        if (cursor >= choices.Length || choices[cursor] >= count)
            throw new InvalidOperationException("选择路径溢出，或回放与原分支不一致");
        arity[cursor] = count;
        return choices[cursor++];
    }
    public void Save()
    {
        saved = cursor;
        Array.Copy(choices, best, saved);
    }
    public bool Advance()
    {
        int i = cursor;
        cursor = 0;
        while (i > committed)
        {
            --i;
            if (++choices[i] < arity[i]) return true;
            choices[i] = 0;
        }
        return false;
    }
    public void Commit()
    {
        committed = saved;
        Array.Copy(best, choices, saved);
    }
}

abstract partial class Kit
{
    readonly List<CardModel> hand = new(6), discard = new(10), deck = new(10);
    IReadOnlyDictionary<string,CardModel> cards = null!;
    Scenario scenario = null!;
    DecisionPath path = null!;
    Events events;
    uint rng;

    void Shuffle()
    {
        // Fisher-Yates with a fixed xorshift32 stream. Use independent copies of
        // the same starter shuffled order for all seven heroes within each seed.
        for (int i = deck.Count - 1; i > 0; i--)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            int j = (int)(rng % (uint)(i + 1));
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
    }

    protected Task Draw(int n, Creature? who = null)
    {
        for (int i = 0; i < n && hand.Count < 10; i++)
        {
            if (deck.Count == 0)
            {
                if (discard.Count == 0) break;
                deck.AddRange(discard);
                discard.Clear();
                Shuffle();
            }
            hand.Add(deck[^1]);
            deck.RemoveAt(deck.Count - 1);
        }
        return Task.CompletedTask;
    }

    int NextMove()
    {
        // Generated actions now occupy hand slots and pay their printed cost.
        // Aine must distinguish even two identical cards in different positions.
        Span<int> moves = stackalloc int[11];
        int n = 0;
        for (int i = 0; i < hand.Count; i++)
        {
            var c = hand[i];
            if (Price(c.Id, c.Cost) > Energy || !Can(c.Id, false)) continue;
            if (this is not AineKit && hand.FindIndex(x => x.Id == c.Id) != i) continue;
            moves[n++] = i;
        }
        moves[n++] = -1; // End turn
        return moves[path.Next(n)];
    }

    async Task PlayerTurn()
    {
        Me.Block = 0;
        Energy = 3;
        if (this is KomoriKit k) k.ExpireDex();
        await BeginTurnPowers();
        await Turn();
        await Draw(AdjustHandDraw(5));
        await Drawn();
        while (Foe.IsAlive)
        {
            int i = NextMove();
            if (i < 0) break;
            Index = i;
            HandSize = hand.Count;
            Current = hand[i];
            Target = Current.Target == "enemy" ? Foe : null;
            Playing = ManualPlay;
            Energy -= Price(Id, Current.Cost);
            hand.RemoveAt(i);
            if (this is ShioriKit shiori && Id == "B04" && shiori.CanTriggerPayment(Id,false)) events.Secondary++;
            await Play(Id, false);
            await After();
            // Starter-only fixtures have no oven gloves. Use the same
            // keyword and pre-play slot checks as the live card resolution.
            if (this is AineKit)
            {
                var (cold, hot) = AineKit.Edges(Id, Index, HandSize);
                if (cold) events.Primary++;
                if (hot) events.Secondary++;
            }
            if (!Current.Exhaust) discard.Add(Current);
            Target = null;
            Playing = null;
        }
        if (Foe.IsAlive) await End();
        foreach (var card in hand)
            if (!card.Retain && !card.Ethereal && keep?.Contains(card)!=true) discard.Add(card);
        hand.RemoveAll(c=>(!c.Retain && keep?.Contains(c)!=true) || c.Ethereal);
        keep?.Clear();
    }

    async Task EnemyTurn()
    {
        if (Asleep(Foe)) return;
        var (hits, damage) = scenario.Pattern[(TurnNo - 1) % scenario.Pattern.Length];
        for (int i = 0; i < hits && HP > 0; i++)
        {
            int incoming = weak>0 ? damage*3/4 : damage;
            int blocked = Math.Min(incoming, Block);
            Me.Block -= blocked;
            incoming -= blocked;
            if (this is KomoriKit k) incoming = k.Unblocked(incoming);
            if (this is NanoKit nano && incoming > 0)
            {
                int remaining = (int)nano.Preview(incoming, DamagePreviewTiming.None);
                if (incoming > remaining)
                {
                    events.Primary++;
                    events.Secondary += incoming - remaining;
                }
                await nano.Absorb();
                incoming = remaining;
            }
            Me.CurrentHp = Math.Max(0, HP - incoming);
        }
        if (weak>0) weak--;
        if (vulnerable>0) vulnerable--;
    }

    async Task<Outcome> Replay(Hero hero, Scenario enemy, int seed, DecisionPath decisions, int turns)
    {
        scenario = enemy;
        path = decisions;
        rng = (uint)seed;
        Foe = new Creature(enemy.Hp);
        MaxHP = hero.Hp;
        Me = new Creature(MaxHP);
        cards = hero.Cards;
        deck.AddRange(hero.Deck);
        Shuffle();
        await Start();
        while (TurnNo < turns && HP > 0 && Foe.IsAlive)
        {
            TurnNo++;
            await PlayerTurn();
            if (Foe.IsAlive) await EnemyTurn();
            else await Win();
        }
        if (this is KomoriKit k) events = new Events(k.Switches,k.Entries);
        return new Outcome(TurnNo, HP, Foe.CurrentHp, Gold, events);
    }

    public static Outcome Simulate(Hero hero, Scenario enemy, int seed, int hpWeight)
    {
        var path = new DecisionPath();
        Outcome? best = null;
        for (int turn = 1; turn <= 20; turn++)
        {
            best = null;
            do
            {
                var result = hero.Create().Replay(hero, enemy, seed, path, turn).GetAwaiter().GetResult();
                if (best == null || result.Rank(hpWeight).CompareTo(best.Value.Rank(hpWeight)) > 0)
                {
                    path.Save();
                    best = result;
                }
            } while (path.Advance());
            path.Commit();
            if (best.Value.Won || best.Value.Hp <= 0) break;
        }
        return best!.Value;
    }
}
