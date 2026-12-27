namespace Tea;

// Deliberately narrow adapter for the starting deck only. Unsupported commands fail
// loudly if a future starter begins using them. No game assemblies or assets are loaded.
enum CardType { Attack, Skill, Power }
enum CostModifiers { Local }
readonly record struct SimEnergy(int Base)
{
    public bool CostsX => false;
    public int GetWithModifiers(CostModifiers modifiers) => Base;
    public int GetResolved() => Base;
}
enum DamagePreviewTiming { None }
record CardPlay(bool IsAutoPlay = false, bool IsFirstInSeries = true);
record CardModel(string Id, int Cost, CardType Type, string Target, bool Retain, bool Exhaust, bool Ethereal)
{
    public static CardModel Read(string[] row)
    {
        var keywords=row[8].Split(',');
        return new CardModel(row[0],int.Parse(row[2]),
            row[3]=="攻击" ? CardType.Attack : CardType.Skill,row[7],
            keywords.Contains("retain"),keywords.Contains("exhaust"),keywords.Contains("ethereal"));
    }
    public SimEnergy EnergyCost => new(Cost);
    public int ResolveEnergyXValue() => throw new NotSupportedException();
}

sealed class Creature(int hp)
{
    public int CurrentHp = hp;
    public int Block;
    public bool IsAlive => CurrentHp > 0;
    public bool IsDead => !IsAlive;
    public bool IsHittable => IsAlive;
    public bool IsPrimaryEnemy => true;
    public string Name => "练习靶";
}
static class CreatureCmd
{
    public static Task LoseBlock(object context, Creature enemy, int n, Creature source)
        => throw new NotSupportedException();
}

abstract partial class Kit
{
    static readonly CardPlay ManualPlay = new();
    protected object Ctx => this;
    protected Creature Me = null!, Foe = null!;
    protected Creature? Target;
    protected Creature? Lowest => Foe.IsAlive ? Foe : null;
    protected Creature? Highest => Lowest;
    protected Creature[] Enemies => Foe.IsAlive ? [Foe] : [];
    protected Creature[] Friends => [];
    protected Creature Ally => throw new NotSupportedException();
    protected Creature Aim => Foe;
    protected CardModel[] Hand => hand.ToArray();
    protected CardModel[] Deck => deck.ToArray();
    protected CardModel[] Discard => discard.ToArray();
    protected CardPlay? Playing;
    protected CardModel Current = null!;
    protected string Id => Current.Id;
    protected bool Up => false;
    protected bool Attack => Current.Type == CardType.Attack;
    protected bool Skill => Current.Type == CardType.Skill;
    protected bool Power => Current.Type == CardType.Power;
    protected int V(int normal, int upgraded) => normal;
    protected string Key(CardModel card) => card.Id;
    protected int Index, HandSize;
    public int TurnNo, Energy, Gold = 99, MaxHP;
    public int HP => Me.CurrentHp;
    public int Block => Me.Block;
    public virtual string Status => "";
    public virtual Task Start() => Task.CompletedTask;
    public virtual Task Turn() => Task.CompletedTask;
    public virtual Task Drawn() => Task.CompletedTask;
    public virtual Task End() => Task.CompletedTask;
    public virtual Task Win() => Task.CompletedTask;
    public virtual bool Can(string id, bool up) => true;
    public abstract Task Play(string id, bool up);
    public virtual Task After() => Task.CompletedTask;
    public virtual int Price(string id, int amount) => amount;

    int strength;
    protected Task Hit(int damage, int times = 1, Creature? target = null)
    {
        if ((target ?? Target ?? Foe) != Foe) throw new InvalidOperationException();
        int amount = damage + strength;
        if (this is KomoriKit k) amount = k.AttackAmount(amount);
        Foe.CurrentHp = Math.Max(0, Foe.CurrentHp - amount * times);
        return Task.CompletedTask;
    }

    protected Task Fixed(int damage, Creature? target = null)
    {
        if (!Foe.IsAlive) return Task.CompletedTask;
        if (this is AineKit) events.Secondary++;
        if (this is UruKit)
        {
            events.Primary++;
            events.Secondary += Math.Min(damage, Foe.CurrentHp);
        }
        if ((target ?? Foe) != Foe) throw new InvalidOperationException();
        Foe.CurrentHp = Math.Max(0, Foe.CurrentHp - damage);
        return Task.CompletedTask;
    }

    protected Task Guard(int n, Creature? who = null)
    {
        if (who != null && who != Me) throw new NotSupportedException();
        // With five drawn and at most four starter plays there is no singleton.
        // Left rewards resolve before printed block, even on skills.
        if (Playing != null && this is AineKit && Index == 0 && firstGuard && coldRewards < 2)
        {
            coldRewards++;
            events.Primary++;
        }
        firstGuard = false;
        if (n > 0 && Playing != null && this is KomoriKit k) n += k.TempDex;
        Me.Block += n;
        return Task.CompletedTask;
    }

    protected Task Heal(int n, Creature? who = null)
    {
        int restored = Math.Min(MaxHP - HP, n);
        if (this is RinKit)
        {
            if (Playing != null) events.Primary++;
            events.Secondary += restored;
        }
        Me.CurrentHp += restored;
        return Task.CompletedTask;
    }

    protected Task Lose(int n)
    {
        if (n >= HP) throw new InvalidOperationException("不能支付致命生命值");
        Me.CurrentHp -= n;
        return Task.CompletedTask;
    }

    protected Task Mana(int n, Creature? who = null) { Energy += n; return Task.CompletedTask; }

    protected Task Spend(int amount)
    {
        if (Gold < amount) throw new InvalidOperationException("不能透支");
        Gold -= amount;
        events.Secondary += amount;
        return Task.CompletedTask;
    }
    protected Task Earn(int n) { Gold += n; return Task.CompletedTask; }

    protected Task<int> Choose(string prompt, params string[] options)
    {
        int result = path.Next(options.Length);
        if (result > 0)
        {
            if (this is OtoKit) events.Primary++;
            if (this is ShioriKit && Id == "B04") events.Secondary++;
        }
        return Task.FromResult(result);
    }

    protected Task<CardModel?> Pick(string prompt, IEnumerable<CardModel> cards, bool optional = false, bool revealOrder = false)
    {
        var list = cards.ToArray();
        int i = path.Next(list.Length + (optional ? 1 : 0));
        return Task.FromResult(list.ElementAtOrDefault(i));
    }
    private CardModel Create(string id) => cards[id] with { };
    protected Task<CardModel?> PickGenerated(string prompt, params string[] ids) =>
        Pick(prompt,ids.Select(Create),optional:true);
    protected Task AddGenerated(CardModel card)
    {
        (hand.Count<10 ? hand : discard).Add(card);
        return Task.CompletedTask;
    }
    protected Task Move(CardModel card, int index)
    {
        // Multiple strikes can have the same data. Move the exact selected card.
        int i = hand.FindIndex(c => ReferenceEquals(c, card));
        hand.RemoveAt(i);
        hand.Insert(index, card);
        return Task.CompletedTask;
    }

    int sleepTurn = -100;
    protected bool Asleep(Creature? e) => e == Foe && sleepTurn == TurnNo;
    protected bool CanSleep(Creature? e) =>
        e == Foe && Foe.IsAlive && TurnNo - sleepTurn > (scenario.Elite ? 2 : 0);
    protected Task Sleep(Creature enemy)
    {
        if (CanSleep(enemy)) { sleepTurn = TurnNo; events.Primary++; }
        return Task.CompletedTask;
    }

    protected Task Area(int damage, int times = 1) => Hit(damage,times,Foe);
    protected Task Splash(int n) => throw new NotSupportedException();
    protected Task Buff(string name, int n, Creature? who = null)
    {
        if ((who??Me)==Me && ApplyTurnPower(name,n)) return Task.CompletedTask;
        if ((who??Me)==Me && this is KomoriKit k && k.ApplyFormPower(name,n)) return Task.CompletedTask;
        if (name!="str" || (who??Me)!=Me) throw new NotSupportedException(name);
        strength+=n;
        return Task.CompletedTask;
    }
    protected async Task Add(string id, int n = 1, bool up = false)
    {
        if (up) throw new NotSupportedException("起手模拟不允许生成升级牌");
        for(int i=0; i<n; i++) await AddGenerated(Create(id));
    }
    protected Task Keep(CardModel c) => throw new NotSupportedException();
    protected Task Toss(CardModel c) => throw new NotSupportedException();
    protected Task ToHand(CardModel c) => throw new NotSupportedException();
    protected Task Remove(CardModel c)
    {
        hand.RemoveAt(hand.FindIndex(item=>ReferenceEquals(item,c)));
        return Task.CompletedTask;
    }
    protected Task Free(CardModel c) => throw new NotSupportedException();
    protected Task PutOnTop(CardModel c) => throw new NotSupportedException();
    protected void ReorderDeck(CardModel c, int i) => throw new NotSupportedException();
    protected void QueueAllyAttack(Creature c, int n) => throw new NotSupportedException();
}
