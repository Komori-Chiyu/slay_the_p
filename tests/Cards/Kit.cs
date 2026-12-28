namespace Tea;

// Two targets and a teammate allow exercising all targeting modes offline.
enum CardType { Attack, Skill, Power }
enum CostModifiers { Local }
enum DamagePreviewTiming { None }
record CardPlay(bool IsAutoPlay = false, bool IsFirstInSeries = true);
readonly record struct Cost(int Value)
{
    public bool CostsX => Value == -1;
    public int GetResolved() => Value;
    public int GetWithModifiers(CostModifiers modifiers) => Value;
}

sealed class CardModel(string[] row, bool up)
{
    public string Id => row[0];
    public bool Up => up;
    public bool Retained, Free;
    public string Target => row[7];
    public bool Exhaust => row[8].Split(',').Contains("exhaust") && !(up && row[6].Contains("移除消耗"));
    public CardType Type => row[3] switch
    {
        "攻击" => CardType.Attack, "技能" => CardType.Skill, "能力" => CardType.Power,
        _ => throw new InvalidDataException(row[3])
    };
    public Cost EnergyCost => new(Free ? 0 : row[2] == "X" ? -1 :
        up && row[6].StartsWith("费用 ") ? int.Parse(row[6].Split(' ')[3].TrimEnd('。')) : int.Parse(row[2]));
    public int ResolveEnergyXValue() => EnergyCost.CostsX ? 3 : throw new InvalidOperationException(Id);
}

sealed class Creature(int hp)
{
    public int CurrentHp = hp, Block, Energy, Draws;
    public bool IsAlive => CurrentHp > 0;
    public bool IsDead => !IsAlive;
    public bool IsHittable => IsAlive;
    public bool IsPrimaryEnemy => true;
    public string Name => "靶子";
    public readonly Dictionary<string,int> Powers = new();
}
static class CreatureCmd
{
    public static Task LoseBlock(object ctx, Creature enemy, int amount, Creature source)
    {
        enemy.Block = Math.Max(0, enemy.Block - amount);
        return Task.CompletedTask;
    }
}

// No optional relics, potions or shop effects are equipped in these fixtures.
internal sealed partial class NanoKit
{
    void RewardFreeSwap() { }
    Task<int> PickBat(string prompt,string frontText,string? rearText,bool optional=false) =>
        Choose(prompt,[frontText,..(rearText==null?Array.Empty<string>():new[]{rearText}),..(optional?new[]{"保留"}:Array.Empty<string>())]);
}
internal sealed partial class KomoriKit { Task IssueBadgeCards() => Task.CompletedTask; }
internal sealed partial class RinKit
{
    Task RewardKey() => Task.CompletedTask;
    Task WithdrawWineStrength(int amount) => Buff("str", -amount);
}
internal sealed partial class AineKit
{
    Task<int> PickEdge(CardModel card) => Choose("移到哪一端？","左 · 冷冻","右 · 炙热");
}
internal sealed partial class UruKit { Task RewardFirstEvoke() => Task.CompletedTask; }
internal sealed partial class ShioriKit { Task RestoreHeadphones() => Task.CompletedTask; }

abstract partial class Kit
{
    const int DummyHp = 10000;
    protected object Ctx => this;
    public readonly Creature Me = new(70);
    protected readonly Creature[] Friends = [new(50)];
    protected Creature Ally => Friends[0];
    public readonly Creature[] Enemies = [new(DummyHp), new(DummyHp)];
    protected Creature? Target;
    protected Creature Lowest => Enemies.MinBy(e => e.CurrentHp)!;
    protected Creature Highest => Enemies.MaxBy(e => e.CurrentHp)!;
    protected Creature Aim => Target ?? Lowest;
    public int Damage => Enemies.Sum(e => DummyHp - e.CurrentHp);
    public int EnemyPower(string name)=>Enemies[0].Powers.GetValueOrDefault(name);
    public readonly List<CardModel> hand = [], deck = [], discard = [];
    protected CardModel[] Hand => hand.ToArray();
    protected CardModel[] Deck => deck.ToArray();
    protected CardModel[] Discard => discard.ToArray();
    protected CardPlay? Playing;
    protected CardModel Current = null!;
    protected string Id => Current.Id;
    protected bool Up => Current.Up;
    protected bool Attack => Current.Type == CardType.Attack;
    protected bool Skill => Current.Type == CardType.Skill;
    protected bool Power => Current.Type == CardType.Power;
    protected int V(int a, int b) => Up ? b : a;
    protected string Key(CardModel c) => c.Id;
    protected int Index, HandSize;
    public bool EnhancedStarter {get;set;}
    public int TurnNo, Gold = 99, MaxHP = 80;
    public int Energy => Me.Energy;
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
    public virtual int Price(string id,int amount) => amount;

    public Queue<int> Choices = new();
    public bool LastChoice;
    public Task<int> Choose(string prompt, params string[] options)
    {
        int n = Choices.Count > 0 ? Choices.Dequeue() : LastChoice ? options.Length - 1 : 0;
        if (n < 0 || n >= options.Length) throw new InvalidOperationException(prompt);
        return Task.FromResult(n);
    }
    protected async Task<CardModel?> Pick(string prompt, IEnumerable<CardModel> cards, bool optional = false, bool revealOrder = false)
    {
        var a = cards.ToArray();
        if (a.Length == 0) return null;
        var ids = a.Select(c => c.Id).ToList();
        if (optional) ids.Add("跳过");
        return a.ElementAtOrDefault(await Choose(prompt, ids.ToArray()));
    }
    protected Task<CardModel?> PickGenerated(string prompt, params string[] ids) =>
        Pick(prompt, ids.Select(id=>Card(id)), optional:true);
    protected Task AddGenerated(CardModel card) { Give(card); return Task.CompletedTask; }

    public CardModel Card(string id, bool up = false) => new(Program.Rows[id], up);
    public async Task Begin()
    {
        TurnNo++;
        Me.Energy = 3;
        if (this is KomoriKit k) k.ExpireDex();
        await BeginTurnPowers();
        await Turn();
        // Fixtures supply their own opening hand. Draw just the extras.
        await Draw(AdjustHandDraw(0));
        await Drawn();
    }
    public async Task Use(string id, bool up = false, int at = 0, CardPlay? play = null)
    {
        hand.Insert(at, Card(id, up));
        await PlayAt(at, play);
    }
    public async Task PlayAt(int at, CardPlay? play = null)
    {
        Current = hand[at];
        if (!Can(Id, Up)) throw new InvalidOperationException($"出牌条件未满足 {Id} {Status}");
        Playing = play ?? new CardPlay();
        Index = at;
        HandSize = hand.Count;
        hand.RemoveAt(at);
        Target = Current.Target switch
        {
            "enemy" => Enemies[0], "ally" => Ally, "self" or "all" => null,
            _ => throw new InvalidDataException(Current.Target)
        };
        await Play(Id, Up);
        await After();
        if (Current.Type != CardType.Power && !Current.Exhaust) discard.Add(Current);
        Current.Free = false;
        Playing = null;
        Target = null;
        if (HP <= 0 || HP > MaxHP || Gold < 0 || hand.Count > 10 || Enemies.Any(e=>!e.IsAlive))
            throw new InvalidOperationException(Status);
    }

    protected Task Hit(int n, int times = 1, Creature? target = null)
    {
        var e = target ?? Aim;
        if (!Enemies.Contains(e) || n < 0 || times < 0) throw new InvalidOperationException("伤害参数错误");
        e.CurrentHp -= AttackDamage(n) * times;
        return Task.CompletedTask;
    }
    protected Task Fixed(int n, Creature? target = null) { (target ?? Aim).CurrentHp -= n; return Task.CompletedTask; }
    private int AttackDamage(int n) => this is KomoriKit k ?
        k.AttackAmount(n+Me.Powers.GetValueOrDefault("str")) : n;
    protected Task Area(int n, int times=1) => Splash(AttackDamage(n)*times);
    protected Task Splash(int n) { foreach(var e in Enemies) e.CurrentHp -= n; return Task.CompletedTask; }
    protected Task FixedBlock(int n) { Me.Block += n; return Task.CompletedTask; }
    protected Task Guard(int n, Creature? who=null)
    {
        if (n > 0 && (who ?? Me) == Me && Playing != null && this is KomoriKit k) n += k.TempDex;
        (who ?? Me).Block += n;
        return Task.CompletedTask;
    }
    protected Task Mana(int n, Creature? who=null) { (who ?? Me).Energy += n; return Task.CompletedTask; }
    protected Task Heal(int n, Creature? who=null)
    {
        var e = who ?? Me;
        e.CurrentHp = Math.Min(MaxHP, e.CurrentHp + n);
        return e == Me && this is RinKit r ? r.OnHeal(n) : Task.CompletedTask;
    }
    protected Task Lose(int n)
    {
        if (n >= HP) throw new InvalidOperationException("致命付血");
        Me.CurrentHp -= n;
        return this is RinKit r ? r.OnHeal(-n) : Task.CompletedTask;
    }
    protected Task Spend(int n)
    {
        if (n > Gold) throw new InvalidOperationException("余额不足");
        Gold -= n;
        return Task.CompletedTask;
    }
    protected Task Earn(int n) { Gold += n; return Task.CompletedTask; }
    protected Task Buff(string name, int n, Creature? who=null)
    {
        if ((who ?? Me) == Me && ApplyTurnPower(name,n)) return Task.CompletedTask;
        if (this is KomoriKit k && (who ?? Me) == Me && k.ApplyFormPower(name,n)) return Task.CompletedTask;
        if (name is not ("str" or "dex" or "tempStr" or "tempDex" or "thorns" or "weak" or
            "vulnerable" or "artifact" or "regen" or "plated" or "stun" or "poison"))
            throw new NotSupportedException(name);
        var powers = (who ?? Me).Powers;
        powers[name] = powers.GetValueOrDefault(name) + n;
        return Task.CompletedTask;
    }
    protected void QueueAllyAttack(Creature c,int n) => c.Powers["next"] = n;
    readonly Dictionary<Creature,int> slept = new();
    protected bool Asleep(Creature? e) => e != null && slept.GetValueOrDefault(e) == TurnNo;
    protected bool CanSleep(Creature? e) => e != null && Enemies.Contains(e) && !Asleep(e);
    protected Task Sleep(Creature e) { slept[e] = TurnNo; return Task.CompletedTask; }

    protected Task Draw(int n, Creature? who = null)
    {
        var owner = who ?? Me;
        owner.Draws += n;
        if (owner == Me)
            for (int i=0; i<n && deck.Count>0 && hand.Count<10; i++)
            {
                hand.Add(deck[0]);
                deck.RemoveAt(0);
            }
        return Task.CompletedTask;
    }
    void Give(CardModel c) => (hand.Count < 10 ? hand : discard).Add(c);
    protected Task Add(string id, int count = 1, bool upgraded = false)
    {
        for(int i=0; i<count; i++) Give(Card(id,upgraded));
        return Task.CompletedTask;
    }
    static void Take(List<CardModel> pile, CardModel c)
    {
        if (!pile.Remove(c)) throw new InvalidOperationException($"牌堆内找不到 {c.Id}");
    }
    protected Task Remove(CardModel c) { Take(hand,c); return Task.CompletedTask; }
    protected Task Move(CardModel c,int i) { Take(hand,c); hand.Insert(i,c); return Task.CompletedTask; }
    protected Task Keep(CardModel c) { c.Retained=true; return Task.CompletedTask; }
    protected Task Toss(CardModel c) { Take(hand,c); discard.Add(c); return Task.CompletedTask; }
    protected Task Free(CardModel c) { c.Free=true; return Task.CompletedTask; }
    protected Task ToHand(CardModel c)
    {
        if (!discard.Remove(c)) Take(deck,c);
        Give(c);
        return Task.CompletedTask;
    }
    protected Task PutOnTop(CardModel c) { Take(discard,c); deck.Insert(0,c); return Task.CompletedTask; }
    protected void ReorderDeck(CardModel c,int i) { Take(deck,c); deck.Insert(i,c); }
}
