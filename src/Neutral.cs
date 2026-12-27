using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace Tea;

// Ordinary colorless rewards and event-only cards deliberately use separate pools.
public abstract class NeutralTeaCard : CustomCardModel
{
    public static IReadOnlyList<CardModel> Rewards =>
        [ModelDb.Card<TeaDuet>(), ModelDb.Card<TeaMisread>(), ModelDb.Card<TeaSwapPlates>(),
         ModelDb.Card<TeaJointShop>(), ModelDb.Card<TeaFriendlyChat>()];

    protected NeutralTeaCard(int cost, CardType type, CardRarity rarity, TargetType target,
        HeroData hero, string title, string effect, bool exhaust = false) : base(cost, type, rarity, target)
    {
        _hero = hero;
        _title = title;
        _effect = effect;
        _exhaust = exhaust;
        // Keep the same numeric source as the offline card catalogue.
        var move = System.Text.RegularExpressions.Regex.Match(effect,
            @"\{IfUpgraded:show:(\d+)\|(\d+)\}(?= (伤害|格挡))");
        if (move.Success)
        {
            _move = (int.Parse(move.Groups[2].Value), int.Parse(move.Groups[1].Value));
            _effect = effect.Replace(move.Value, type == CardType.Attack ? "{Damage:diff()}" : "{Block:diff()}");
        }
        _effect = TeaCardText.Format(_effect);
    }
    private readonly HeroData _hero;
    private readonly string _title, _effect;
    private readonly bool _exhaust;
    private readonly (int Basic,int Upgraded)? _move;
    protected override IEnumerable<DynamicVar> CanonicalVars
    {
        get
        {
            if (_move is not { } move) yield break;
            if (Type==CardType.Attack) yield return new DamageVar(move.Basic, ValueProp.Move);
            else yield return new BlockVar(move.Basic, ValueProp.Move);
        }
    }
    public override IEnumerable<CardKeyword> CanonicalKeywords => _exhaust ? [CardKeyword.Exhaust] : [];
    public override bool GainsBlock => _effect.Contains("格挡");
    public override bool CanBeGeneratedInCombat => Rarity != CardRarity.Event;
    public override bool CanBeGeneratedByModifiers => CanBeGeneratedInCombat;
    public override Texture2D? CustomPortrait =>
        TeaArt.Portrait(_hero.Key, Rarity == CardRarity.Rare ? "R_shop" : "U_" + GetType().Name, _hero.Color);
    public override IEnumerable<string> AllPortraitPaths => [];
    public override List<(string,string)> Localization => new CardLoc(_title, _effect);
    protected override void OnUpgrade()
    {
        if (_move is { } move)
            DynamicVars[Type==CardType.Attack ? "Damage" : "Block"].UpgradeValueBy(move.Upgraded-move.Basic);
    }
    protected int V(int basic, int upgraded) => IsUpgraded ? upgraded : basic;
    private protected virtual CardCue Cue => CardCue.Normal;
    protected sealed override bool ShouldGlowGoldInternal => IsMutable && CombatState!=null &&
        Owner?.PlayerCombatState!=null && Cue==CardCue.Gold;
    protected sealed override bool ShouldGlowRedInternal => IsMutable && CombatState!=null &&
        Owner?.PlayerCombatState!=null && Cue==CardCue.Red;
    protected int OtherCards => Owner.PlayerCombatState!.Hand.Cards.Count(c=>c!=this);

    // The game records the current card immediately before OnPlay.
    protected IEnumerable<CardModel> Earlier(CardPlay? current = null) =>
        CombatManager.Instance.History.CardPlaysStarted
            .Where(entry => entry.Actor == Owner.Creature && entry.HappenedThisTurn(CombatState))
            .TakeWhile(entry => entry.CardPlay != current).Select(entry => entry.CardPlay.Card);

    protected Task BlockSelf(int amount, CardPlay play) =>
        CreatureCmd.GainBlock(Owner.Creature, amount, ValueProp.Move, play);
}

[Pool(typeof(ColorlessCardPool))]
public sealed class TeaDuet() : NeutralTeaCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy,
    HeroCatalog.Nano, "四手伴奏", "造成 {IfUpgraded:show:10|7} 伤害。若本回合上张牌是技能牌，抽 1 张牌。")
{
    bool FollowsSkill(CardPlay? current = null) => Earlier(current).LastOrDefault()?.Type == CardType.Skill;
    private protected override CardCue Cue => FollowsSkill() && Kit.CanDraw(Owner,this) ? CardCue.Gold : CardCue.Normal;

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        bool draw = FollowsSkill(play);
        if (play.Target is { IsHittable: true } target)
            await DamageCmd.Attack(V(7, 10)).FromCard(this, play).Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash").Execute(ctx);
        if (draw) await CardPileCmd.Draw(ctx, 1, Owner);
    }
}

[Pool(typeof(ColorlessCardPool))]
public sealed class TeaMisread() : NeutralTeaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self,
    HeroCatalog.Komori, "念错名字", "抽 {IfUpgraded:show:2|1} 张牌。可将 1 张手牌放回抽牌堆顶。", true)
{
    private protected override CardCue Cue => OtherCards==0 && !Kit.CanDraw(Owner,this) ? CardCue.Red : CardCue.Normal;
    public override List<(string,string)> Localization =>
        [..base.Localization, ("selectionPrompt", "选择一张手牌放到抽牌堆顶，或直接跳过。")];

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await CardPileCmd.Draw(ctx, V(1, 2), Owner);
        var prefs = new CardSelectorPrefs(new LocString("cards", Id.Entry + ".selectionPrompt"), 0, 1)
            { RequireManualConfirmation = true, Cancelable = true };
        var card = (await CardSelectCmd.FromHand(ctx, Owner, prefs, null, this)).FirstOrDefault();
        if (card != null) await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
    }
}

[Pool(typeof(ColorlessCardPool))]
public sealed class TeaSwapPlates() : NeutralTeaCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self,
    HeroCatalog.Aine, "交换餐盘", "交换两端的手牌。抽 {IfUpgraded:show:2|1} 张牌。", true)
{
    private protected override CardCue Cue => OtherCards>=2 ? CardCue.Gold :
        Kit.CanDraw(Owner,this) ? CardCue.Normal : CardCue.Red;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        var hand = Owner.PlayerCombatState!.Hand;
        var cards = hand.Cards;
        if (cards.Count >= 2)
        {
            var (first, last) = (cards[0], cards[^1]);
            hand.MoveToTopInternal(last);
            hand.MoveToBottomInternal(first);
            hand.InvokeContentsChanged();
            Kit.SyncHandOrder(Owner);
        }
        await CardPileCmd.Draw(ctx, V(1, 2), Owner);
    }
}

[Pool(typeof(ColorlessCardPool))]
public sealed class TeaJointShop() : NeutralTeaCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self,
    HeroCatalog.Oto, "合资开店", "获得 {IfUpgraded:show:14|10} 格挡。可支付 10 金获得 2 能量。", true)
{
    private protected override CardCue Cue => Owner.Gold>=10 ? CardCue.Gold : CardCue.Normal;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await BlockSelf(V(10, 14), play);
        if (Owner.Gold < 10) return;
        if (await CardSelectCmd.FromChooseACardScreen(ctx, [this], Owner, canSkip: true) == null) return;
        if (Owner.Gold < 10) return;
        await PlayerCmd.LoseGold(10, Owner);
        await PlayerCmd.GainEnergy(2, Owner);
    }
}

[Pool(typeof(ColorlessCardPool))]
public sealed class TeaFriendlyChat() : NeutralTeaCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy,
    HeroCatalog.Uru, "友好交流", "获得 {IfUpgraded:show:9|6} 格挡。若本回合未打出攻击牌，给予 1 层虚弱。")
{
    bool BeforeAttack(CardPlay? current=null) => !Earlier(current).Any(c=>c.Type==CardType.Attack);
    private protected override CardCue Cue => BeforeAttack() ? CardCue.Gold : CardCue.Normal;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await BlockSelf(V(6, 9), play);
        if (play.Target is { IsAlive: true } target && BeforeAttack(play))
            await PowerCmd.Apply<WeakPower>(ctx, target, 1, Owner.Creature, this);
    }
}

[Pool(typeof(EventCardPool))]
public sealed class TeaEarlyCall() : NeutralTeaCard(0, CardType.Skill, CardRarity.Event, TargetType.Self,
    HeroCatalog.Rin, "提前报点", "若有敌人打算攻击，获得 {IfUpgraded:show:8|5} 格挡，否则抽 2 张牌。", true)
{
    bool Incoming => CombatState!.HittableEnemies.Any(e=>e.Monster?.NextMove.Intents.Any(i=>i is AttackIntent)==true);
    private protected override CardCue Cue => Incoming ? CardCue.Gold :
        Kit.CanDraw(Owner,this) ? CardCue.Normal : CardCue.Red;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (Incoming)
            await BlockSelf(V(5, 8), play);
        else await CardPileCmd.Draw(ctx, 2, Owner);
    }
}

[Pool(typeof(EventCardPool))]
public sealed class TeaEighthSlice() : NeutralTeaCard(1, CardType.Skill, CardRarity.Event, TargetType.Self,
    HeroCatalog.Shiori, "第八块蛋糕", "获得 {IfUpgraded:show:11|8} 格挡。若是本回合第 3 张牌，回复 3 生命。", true)
{
    private protected override CardCue Cue => Earlier().Count()==2 && Owner.Creature.CurrentHp<Owner.Creature.MaxHp
        ? CardCue.Gold : CardCue.Normal;
    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        await BlockSelf(V(8, 11), play);
        if (Earlier(play).Count() == 2) await CreatureCmd.Heal(Owner.Creature, 3);
    }
}
