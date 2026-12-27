using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;

namespace Tea;

internal enum CardCue { Normal, Gold, Red }

// One state per player and combat. Cards remain ordinary saved game models.
// Foreign cards can resolve without replacing the player's native state.
internal abstract class Kit
{
    static readonly ConditionalWeakTable<Player,Dictionary<HeroData,Kit>> states=new();
    // A vanilla character can obtain Tea cards from a foreign pool. There
    // is no Tea starter on that character to reset combat-local counters.
    ICombatState? encounter;
    public static Kit Reset(Player p,HeroData data) { states.Remove(p); return For(p,data); }
    public static Kit For(Player p,HeroData info)
    {
        var group=states.GetOrCreateValue(p);
        var combat=p.Creature.CombatState;
        if(!group.TryGetValue(info,out var result) || !ReferenceEquals(result.encounter,combat))
        {
            result=info.Factory(); result.P=p; result.Info=info; result.encounter=combat;
            group[info]=result;
        }
        return result;
    }
    public static Kit? Active(Player p) =>
        p.Character is TeaHero h && states.TryGetValue(p,out var kits) ? kits.GetValueOrDefault(h.Info) : null;
    public static void Finish(Player p) => states.Remove(p);
    public HeroData Info {get;private set;}=null!;
    public Player P {get;private set;}=null!;
    public Creature Me=>P.Creature;
    public PlayerChoiceContext Ctx=new BlockingPlayerChoiceContext();
    public int HP=>Me.CurrentHp;
    public int MaxHP=>Me.MaxHp;
    public int Block=>Me.Block;
    public int Energy=>P.PlayerCombatState?.Energy??0;
    public int Gold=>P.Gold;
    public int TurnNo {get;private set;}
    public bool IsInputTurn;
    public bool EnhancedStarter { get; internal set; }
    protected CardPlay? Playing {get;private set;}
    protected Creature? Target=>Playing?.Target;
    protected Creature Aim=>Target is { IsHittable:true, IsMonster:true } ? Target : Lowest!;
    protected Creature? Lowest=>Enemies.MinBy(c=>c.CurrentHp);
    protected Creature? Highest=>Enemies.MaxBy(c=>c.CurrentHp);
    protected Creature Ally=>Target?.Player!=null ? Target : Friends.FirstOrDefault()??Me;
    protected Creature[] Friends=>Me.CombatState?.Players.Where(p=>p!=P&&p.Creature.IsAlive).Select(p=>p.Creature).ToArray()??[];
    protected Creature[] Enemies=>Me.CombatState?.HittableEnemies.ToArray()??[];
    protected CardModel[] Hand=>P.PlayerCombatState?.Hand.Cards.ToArray()??[];
    protected CardModel[] Deck=>P.PlayerCombatState?.DrawPile.Cards.ToArray()??[];
    protected CardModel[] Discard=>P.PlayerCombatState?.DiscardPile.Cards.ToArray()??[];
    protected CardModel Current=>Playing!.Card;
    protected string Id=>Playing==null?"":Key(Current);
    protected string Key(CardModel card)=> card is TeaCard c && c.D.Hero==Info ? c.D.Id:"";
    protected bool Up=>Playing?.Card.IsUpgraded==true;
    protected bool Attack=>Playing?.Card.Type==CardType.Attack;
    protected bool Skill=>Playing?.Card.Type==CardType.Skill;
    protected bool Power=>Playing?.Card.Type==CardType.Power;
    protected int Index {get;private set;}=-1;
    protected int HandSize {get;private set;}
    protected int V(int normal,int upgraded)=>Up?upgraded:normal;
    readonly Dictionary<CardModel,(int,int)> positions=new();
    internal void SaveIndex(CardModel card)
    {
        var hand=Hand;
        positions[card]=(Array.IndexOf(hand,card),hand.Length);
    }
    internal void Begin(PlayerChoiceContext ctx) { TurnNo++; Ctx=ctx; IsInputTurn=false; positions.Clear(); }
    internal async Task Resolve(PlayerChoiceContext ctx,CardPlay play,string id)
    {
        var prev=(Ctx,Playing,Index,HandSize);
        var order=positions.GetValueOrDefault(play.Card,(-1,0));
        (Ctx,Playing,Index,HandSize)=(ctx,play,order.Item1,order.Item2);
        try
        {
            await Play(id,play.Card.IsUpgraded);
            await After();
        }
        finally
        {
            if(play.IsLastInSeries) positions.Remove(play.Card);
            (Ctx,Playing,Index,HandSize)=prev;
            Hud.Refresh(this);
        }
    }
    public virtual string Status=>"";
    internal abstract void ShowCounters(TeaCounterBar bar);
    public virtual Task Start()=>Task.CompletedTask;
    public virtual Task Turn()=>Task.CompletedTask;
    public virtual Task Drawn()=>Task.CompletedTask;
    public virtual Task End()=>Task.CompletedTask;
    public virtual Task Win()=>Task.CompletedTask;
    public virtual bool Can(string id,bool up)=>true;
    internal abstract CardCue Cue(TeaCard card);
    // The played card leaves the hand before the first draw. A preview may
    // also be requested for a newly created card that isn't in the hand yet.
    protected bool CanDrawAfter(TeaCard card,int drawn=0) => CanDraw(P,card,drawn);
    internal static bool CanDraw(Player player,CardModel card,int drawn=0)
    {
        if(player.PlayerCombatState is not {} state || player.Creature.HasPower<NoDrawPower>()) return false;
        int occupied=state.Hand.Cards.Count-(state.Hand.Cards.Contains(card)?1:0);
        return occupied+drawn<CardPile.MaxCardsInHand &&
            state.DrawPile.Cards.Count+state.DiscardPile.Cards.Count>drawn;
    }
    public abstract Task Play(string id,bool up);
    public virtual Task After()=>Task.CompletedTask;
    public virtual int Price(string id,int amount)=>amount;

    protected async Task Hit(int damage,int times=1,Creature? target=null)
    {
        var enemy=target??Target??Lowest;
        if (enemy is not {IsHittable:true} || damage<0 || times<1) return;
        await DamageCmd.Attack(damage).FromCard(Current,Playing).Targeting(enemy)
            .WithHitCount(times).WithHitFx("vfx/vfx_attack_slash").Execute(Ctx);
    }
    protected async Task Area(int damage,int times=1)
    {
        if (Enemies.Length==0 || damage<0 || times<1) return;
        await DamageCmd.Attack(damage).FromCard(Current,Playing).TargetingAllOpponents(Me.CombatState!)
            .WithHitCount(times).WithHitFx("vfx/vfx_attack_blunt").Execute(Ctx);
    }
    protected async Task Fixed(int damage,Creature? target=null)
    {
        var enemy=target??Aim;
        if (enemy is {IsHittable:true} && damage>0)
            await CreatureCmd.Damage(Ctx,enemy,damage,ValueProp.Unpowered,Me,null,null);
    }
    protected async Task Splash(int damage)
    {
        if (Enemies.Length!=0 && damage>0)
            await CreatureCmd.Damage(Ctx,Enemies,damage,ValueProp.Unpowered|ValueProp.IsAoe,Me,null,null);
    }
    protected async Task Guard(int n,Creature? who=null)
    {
        if(n>0) await CreatureCmd.GainBlock(who??Me,n,Playing==null?ValueProp.Unpowered:ValueProp.Move,Playing);
    }
    protected async Task FixedBlock(int n)
    {
        if(n>0) await CreatureCmd.GainBlock(Me,n,ValueProp.Unpowered,null);
    }
    protected async Task Draw(int n,Creature? who=null)
    {
        if(n>0 && Me.CombatState!=null) await CardPileCmd.Draw(Ctx,n,who?.Player??P);
    }
    protected async Task Mana(int n,Creature? who=null)
    {
        if(n>0) await PlayerCmd.GainEnergy(n,who?.Player??P);
    }
    protected async Task Heal(int n,Creature? who=null)
    {
        if(n>0) await CreatureCmd.Heal(who??Me,n);
    }
    protected async Task Lose(int n)
    {
        n=Math.Min(n,HP-1);
        if(n>0) await CreatureCmd.Damage(Ctx,Me,n,ValueProp.Unblockable|ValueProp.Unpowered,null,Playing?.Card,Playing);
    }
    protected Task Spend(int gold)=>gold>0&&gold<=Gold?PlayerCmd.LoseGold(gold,P):Task.CompletedTask;
    protected Task Earn(int gold)=>gold>0?PlayerCmd.GainGold(gold,P):Task.CompletedTask;
    protected async Task Buff(string name,int n,Creature? who=null)
    {
        var recipient=who??Me;
        if(n==0 || recipient.IsDead || (who==null && name is "weak" or "vulnerable" or "poison")) return;
        Task Apply<T>() where T:PowerModel => PowerCmd.Apply<T>(Ctx,recipient,n,Me,Playing?.Card);
        await (name switch {
            "slippery"=>Apply<SlipperyPower>(), "triple"=>Apply<GigantificationPower>(),
            "demonForm"=>Apply<DemonFormPower>(), "machineLearning"=>Apply<MachineLearningPower>(),
            "nextBlock"=>Apply<BlockNextTurnPower>(), "nextEnergy"=>Apply<EnergyNextTurnPower>(),
            "nextDraw"=>Apply<DrawCardsNextTurnPower>(),
            "str"=>Apply<StrengthPower>(), "dex"=>Apply<DexterityPower>(), "tempStr"=>Apply<FlexPotionPower>(),
            "tempDex"=>Apply<SpeedPotionPower>(), "thorns"=>Apply<ThornsPower>(), "weak"=>Apply<WeakPower>(),
            "vulnerable"=>Apply<VulnerablePower>(), "artifact"=>Apply<ArtifactPower>(), "regen"=>Apply<RegenPower>(),
            "plated"=>Apply<PlatingPower>(), "stun"=>CreatureCmd.Stun(recipient), "poison"=>Apply<PoisonPower>(),
            _=>throw new ArgumentOutOfRangeException(nameof(name)) });
    }
    protected async Task Add(string id,int count=1,bool upgraded=false)
    {
        if(Me.CombatState is not {} state) return;
        for(int i=0;i<count;i++)
        {
            var card=state.CreateCard(Info.Get(id),P);
            if(upgraded) CardCmd.Upgrade(card);
            await AddGenerated(card);
        }
    }
    protected Task<int> Choose(string prompt,params string[] options)=>Hud.Choose(this,prompt,options);
    protected Task AddGenerated(CardModel card)=>CardPileCmd.AddGeneratedCardToCombat(card,PileType.Hand,P);
    protected async Task<CardModel?> PickGenerated(string prompt,params string[] ids)
    {
        if(ids.Length==0 || Me.CombatState is not {} state || Me.IsDead || CombatManager.Instance.IsOverOrEnding)
            return null;
        // The native choose-a-card screen supplies its own heading.
        var options=ids.Select(id=>state.CreateCard(Info.Get(id),P)).ToArray();
        return await CardSelectCmd.FromChooseACardScreen(Ctx,options,P,canSkip:true);
    }
    static LocString SelectionPrompt(string prompt)
    {
        // One template per locale. Never put the current prompt or its counters in the table.
        const string key="TEA_PARTY.PICK";
        var table=LocManager.Instance.GetTable("card_selection");
        if(!table.HasEntry(key)) table.MergeWith(new() {[key]="{TeaPrompt}"});
        var text=table.GetLocString(key);
        text.Add("TeaPrompt",prompt);
        return text;
    }
    protected async Task<CardModel?> Pick(string prompt,IEnumerable<CardModel> cards,bool optional=false,bool revealOrder=false)
    {
        var choices=cards.ToArray();
        if(choices.Length==0 || P.PlayerCombatState is not {} state || Me.IsDead || CombatManager.Instance.IsOverOrEnding)
            return null;
        // Only effects which explicitly inspect the top cards may show draw order.
        bool hideOrder=!revealOrder && state.DrawPile.Cards.Contains(choices[0]);
        var prefs=new CardSelectorPrefs(SelectionPrompt(optional?prompt+" · 可跳过":prompt),optional?0:1,1)
        {
            Cancelable=optional,
            Comparison=hideOrder ? CompareDrawCards : null
        };
        bool fromHand=choices.All(state.Hand.Cards.Contains);
        var selected=fromHand
            ? await CardSelectCmd.FromHand(Ctx,P,prefs,choices.Contains,Playing?.Card!)
            : await CardSelectCmd.FromSimpleGrid(Ctx,choices,P,prefs);
        var result=selected.FirstOrDefault();
        if(fromHand && result!=null && this is AineKit && Playing?.Card is {} source)
        {
            // Native selection temporarily detaches the chosen holder. It is
            // appended on ExecutionFinished, after Move has already resolved.
            // Run after the native listener, including on repeated selections.
            source.ExecutionFinished-=RestoreHandOrder;
            source.ExecutionFinished+=RestoreHandOrder;
        }
        return result;
    }
    static int CompareDrawCards(CardModel x,CardModel y)
    {
        int order=x.Rarity.CompareTo(y.Rarity);
        return order!=0 ? order : Comparer<CardModel>.Default.Compare(x,y);
    }
    protected Task Move(CardModel card,int index)
    {
        var pile=P.PlayerCombatState?.Hand;
        if(pile==null || !pile.Cards.Contains(card)) return Task.CompletedTask;
        index=Math.Clamp(index,0,pile.Cards.Count-1);
        if(index==0)pile.MoveToTopInternal(card);
        else if(index==pile.Cards.Count-1)pile.MoveToBottomInternal(card);
        else
        {
            pile.RemoveInternal(card,true);
            pile.AddInternal(card,index,true);
        }
        pile.InvokeContentsChanged();
        SyncHandOrder(P);
        return Task.CompletedTask;
    }
    static void RestoreHandOrder(AbstractModel source)
    {
        source.ExecutionFinished-=RestoreHandOrder;
        if(source is CardModel card)SyncHandOrder(card.Owner);
    }
    internal static void SyncHandOrder(Player player)
    {
        if(player.PlayerCombatState is not {} state || NPlayerHand.Instance is not {} node ||
            !LocalContext.IsMe(player))return;
        var holders=node.ActiveHolders;
        int slot=0;
        // Identity matters: two copies of a Strike have the same model ID.
        foreach(var card in state.Hand.Cards)
        {
            var holder=holders.FirstOrDefault(h=>ReferenceEquals(h.CardModel,card));
            if(holder==null)continue;
            if(holder.GetIndex()!=slot)node.CardHolderContainer.MoveChild(holder,slot);
            slot++;
        }
        node.ForceRefreshCardIndices();
        foreach(var holder in holders)holder.UpdateCard();
    }
    protected Task PutOnTop(CardModel c)=>CardPileCmd.Add(c,PileType.Draw,CardPilePosition.Top);
    protected void ReorderDeck(CardModel c,int i)
    {
        var pile=P.PlayerCombatState!.DrawPile;
        pile.RemoveInternal(c,true);
        pile.AddInternal(c,i,true);
    }
    internal readonly Dictionary<Creature,int> allyHits=new();
    protected void QueueAllyAttack(Creature who,int n)=>allyHits[who]=allyHits.GetValueOrDefault(who)+n;
    protected Task Keep(CardModel card) { CardCmd.ApplySingleTurnRetain(card); return Task.CompletedTask; }
    protected Task Toss(CardModel card)=>CardCmd.Discard(Ctx,card);
    protected Task Remove(CardModel card)=>CardCmd.Exhaust(Ctx,card);
    protected Task ToHand(CardModel card)=>CardPileCmd.Add(card,PileType.Hand);
    protected Task Free(CardModel card) {card.EnergyCost.SetThisTurnOrUntilPlayed(0);return Task.CompletedTask;}

    readonly Dictionary<Creature,int> sleepTurns=new();
    protected bool Asleep(Creature? e)=>e!=null && sleepTurns.TryGetValue(e,out var t) && t==TurnNo;
    protected int SleepCooldown(Creature e)
    {
        if(!sleepTurns.TryGetValue(e,out var last)) return 0;
        int cooldown=Me.CombatState?.Encounter?.RoomType is RoomType.Elite or RoomType.Boss?2:0;
        return Math.Max(0, last+cooldown+1-TurnNo);
    }
    protected bool CanSleep(Creature? e) =>
        e is {IsHittable:true} && !e.HasPower<ArtifactPower>() && SleepCooldown(e)==0;
    protected async Task Sleep(Creature e)
    {
        if(!CanSleep(e)) return;
        await CreatureCmd.Stun(e,(e.Monster as Paryi)?.WakeMove);
        sleepTurns[e]=TurnNo;
    }
}
