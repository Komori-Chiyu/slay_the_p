using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Tea;

// BaseLib registers events with no Acts override in the game's shared event pool.
// The native room queue records visited event IDs and owns the option history.
public abstract class TeaVisit(HeroData host, string title, string intro,
    string left, string leftText, string leftEnd,
    string right, string rightText, string rightEnd) : CustomEventModel
{
    protected Player Guest => Owner!;
    protected IReadOnlyList<CardModel> Deck => Guest.Deck.Cards;
    public override string CustomInitialPortraitPath => TeaIcons.Path(host,this);
    public override List<(string,string)> Localization => new EventLoc(title,
        new EventPageLoc("INITIAL", intro,
            new EventOptionLoc("LEFT", left, leftText),
            new EventOptionLoc("RIGHT", right, rightText),
            new EventOptionLoc("LEAVE", "离开", "继续爬塔。")),
        new EventPageLoc("LEFT", leftEnd),
        new EventPageLoc("RIGHT", rightEnd),
        new EventPageLoc("LEAVE", "你向" + host.Name + "道别，沿着台阶往上走。"));
    protected virtual bool LeftOpen => true;
    protected virtual bool RightOpen => true;
    protected abstract Task Left();
    protected abstract Task Right();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [Choice("LEFT", LeftOpen, Left), Choice("RIGHT", RightOpen, Right),
         Choice("LEAVE", true, () => Task.CompletedTask)];

    private EventOption Choice(string key, bool available, Func<Task> perform)
    {
        async Task Select()
        {
            await perform();
            SetEventFinished(PageDescription(key));
        }
        return new EventOption(this, available ? Select : null, Id.Entry + ".pages.INITIAL.options." + key);
    }

    protected async Task<CardModel?> Pick(Func<CardModel, bool> filter, string key)
    {
        var prefs = new CardSelectorPrefs(GetOptionTitle(Id.Entry + ".pages.INITIAL.options." + key)!, 1)
            { RequireManualConfirmation = true };
        return (await CardSelectCmd.FromDeckGeneric(Guest, prefs, filter)).FirstOrDefault();
    }

    protected Task Pay(int amount) => PlayerCmd.LoseGold(amount, Guest, GoldLossType.Spent);
    protected async Task Give(CardModel card) =>
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck));
}

public sealed class TeaHalfPrice() : TeaVisit(HeroCatalog.Nano, "隔壁薯片半价",
    "菜羽指着隔壁店的招牌。她已经买了三包，还拿着一把剪刀，问你有没有用不上的牌。",
    "添一包", "花 24 金，升级一张打击或防御。", "菜羽把最后一片留给了你。油纸袋里还夹着一张磨得发亮的牌。",
    "借用剪刀", "花 58 金，移除一张可移除的非诅咒牌。", "咔嚓。菜羽这次剪掉了你指定的那一张。")
{
    private static bool Basic(CardModel c) => c.IsUpgradable &&
        (c.Tags.Contains(CardTag.Strike) || c.Tags.Contains(CardTag.Defend)) && c.Rarity == CardRarity.Basic;
    private static bool Cut(CardModel c) => c.IsRemovable && c.Type != CardType.Curse;
    protected override bool LeftOpen => Guest.Gold >= 24 && Deck.Any(Basic);
    protected override bool RightOpen => Guest.Gold >= 58 && Deck.Any(Cut);
    protected override async Task Left()
    {
        if (await Pick(Basic, "LEFT") is not { } card) return;
        await Pay(24);
        CardCmd.Upgrade(card);
    }
    protected override async Task Right()
    {
        if (await Pick(Cut, "RIGHT") is not { } card) return;
        await Pay(58);
        await CardPileCmd.RemoveFromDeck(card);
    }
}

public sealed class TeaTwoEndings() : TeaVisit(HeroCatalog.Komori, "两份片尾",
    "第一份片尾署名古守血遊，第二份却写着小森千羽。肉肉们已经在等第三次谢幕了。",
    "再印一份", "失去 5 生命上限，复制一张普通或罕见牌。", "古守和小森一人签了一份。你检查了半天，两张牌上的字迹完全一样。",
    "合并片尾", "选两张同名、可升级的未升级牌。先选保留并升级的，再选移除的。", "两份片尾合成了一份，最后还多出了一行特别鸣谢。")
{
    private static bool Copyable(CardModel c) => c.Rarity is CardRarity.Common or CardRarity.Uncommon;
    private static bool Plain(CardModel c) => c.IsUpgradable && !c.IsUpgraded;
    private static bool Mate(CardModel a, CardModel b) => a != b && b.Id == a.Id && b.IsRemovable && Plain(b);
    private bool Pair(CardModel c) => Plain(c) && Deck.Any(other => Mate(c, other));
    protected override bool LeftOpen => Guest.Creature.MaxHp > 5 && Deck.Any(Copyable);
    protected override bool RightOpen => Deck.Any(Pair);
    protected override async Task Left()
    {
        if (await Pick(Copyable, "LEFT") is not { } card) return;
        await CreatureCmd.LoseMaxHp(new BlockingPlayerChoiceContext(), Guest.Creature, 5, null);
        await Give(Guest.RunState.CloneCard(card));
    }
    protected override async Task Right()
    {
        if (await Pick(Pair, "RIGHT") is not { } keep) return;
        if (await Pick(c => Mate(keep, c), "RIGHT") is not { } remove) return;
        await CardPileCmd.RemoveFromDeck(remove);
        CardCmd.Upgrade(keep);
    }
}

public sealed class TeaBlanket() : TeaVisit(HeroCatalog.Rin, "鈴的毛毯",
    "监控室的门没关，屏幕上亮着下一层的走廊。鈴往旁边挪了挪，给你让出半条毛毯。",
    "睡一会儿", "回复 12 生命。下一场战斗首回合少抽 1 张。", "你睡得很香。起身时，毛毯还缠在手腕上。",
    "盯紧屏幕", "获得无色牌《提前报点》。", "拐角的影子动了一下。你比鈴早半秒喊出了它的位置。")
{
    protected override async Task Left()
    {
        await CreatureCmd.Heal(Guest.Creature, 12);
        await RelicCmd.Obtain<TeaSleepy>(Guest);
    }
    protected override Task Right() => Give(Guest.RunState.CreateCard<TeaEarlyCall>(Guest));
}

public sealed class TeaCooktop() : TeaVisit(HeroCatalog.Aine, "紫桃的料理台",
    "紫桃一手举着冰镇冷面，一手端着刚出炉的蒜香披萨。她把两边的盘子都往你面前推了推。",
    "凉拌", "将一张普通攻击牌变为一张随机的本色普通技能牌，并升级它。", "冰块一碰到盘子就裂开。你小心地从碗沿抽出新牌。",
    "趁热吃", "接下来两场战斗首回合少 1 能量，但该回合第一张攻击牌的首段伤害加 12。", "这次放了几倍的蒜？你没听清，已经冲出了厨房。")
{
    private static bool Ingredient(CardModel c) => c.Rarity == CardRarity.Common && c.Type == CardType.Attack && c.IsTransformable;
    private CardModel[] Skills => Guest.Character.CardPool.GetUnlockedCards(Guest.UnlockState, Guest.RunState.CardMultiplayerConstraint)
        .Where(c => c.Rarity == CardRarity.Common && c.Type == CardType.Skill && c.IsUpgradable).ToArray();
    protected override bool LeftOpen => Deck.Any(Ingredient) && Skills.Length > 0;
    protected override async Task Left()
    {
        if (await Pick(Ingredient, "LEFT") is not { } card || Rng.NextItem(Skills) is not { } skill) return;
        var result = Guest.RunState.CreateCard(skill, Guest);
        CardCmd.Upgrade(result);
        await CardCmd.Transform(card, result);
    }
    protected override Task Right() => RelicCmd.Obtain<TeaHotDish>(Guest);
}

public sealed class TeaDragonSale() : TeaVisit(HeroCatalog.Oto, "龙宫预售",
    "乙女音用龙爪在收据上按下一个金色的印子。她说，下一家商店会认得龙宫的印章。",
    "预订", "付 60 金，下一次进入商店时领取 90 金。没进店就没有返款。", "收据贴在钱袋上，金色的爪印闪了一下。",
    "当场提货", "付 44 金，增加 5 生命上限并回复 5 生命。", "乙女音收下金币，把一枚温热的龙鳞放到你手上。")
{
    protected override bool LeftOpen => Guest.Gold >= 60;
    protected override bool RightOpen => Guest.Gold >= 44;
    protected override async Task Left() { await Pay(60); await RelicCmd.Obtain<TeaReceipt>(Guest); }
    protected override async Task Right()
    {
        await Pay(44);
        // The native command already heals by the actual increase.
        await CreatureCmd.GainMaxHp(Guest.Creature, 5);
    }
}

public sealed class TeaMissingPet() : TeaVisit(HeroCatalog.Uru, "走失的 MKK",
    "宠物箱里传出细小的敲击声。星熊认得这个节奏，可是箱子卡住了。",
    "让它带路", "选一张可升级的未升级攻击牌。下一场战斗暂时不能用它，胜利后将它升级。", "MKK 抱着那张牌跑进了下一层。星熊向你保证，它一定会把牌送回来。",
    "撬开箱子", "失去 7 生命，获得遗物「备用插头」。已持有时改为获得 55 金。", "MKK 钻进了星熊的怀里。你把箱底的谢礼收进行囊。")
{
    private static bool Eligible(CardModel c) => c.Type == CardType.Attack && !c.IsUpgraded && c.IsUpgradable;
    protected override bool LeftOpen => Deck.Any(Eligible);
    protected override bool RightOpen => Guest.Creature.CurrentHp > 7;
    protected override async Task Left()
    {
        if (await Pick(Eligible, "LEFT") is not { } card) return;
        var tag = (TeaPetErrand)ModelDb.Relic<TeaPetErrand>().ToMutable();
        tag.Mark(card, Deck);
        await RelicCmd.Obtain(tag, Guest);
    }
    protected override async Task Right()
    {
        await CreatureCmd.Damage(new BlockingPlayerChoiceContext(), Guest.Creature, 7,
            ValueProp.Unblockable | ValueProp.Unpowered, null, null, null);
        if (Guest.Relics.Any(r => r is SparePlug)) await PlayerCmd.GainGold(55, Guest);
        else await RelicCmd.Obtain<SparePlug>(Guest);
    }
}

public sealed class TeaBirthday() : TeaVisit(HeroCatalog.Shiori, "每月二十七日",
    "栞把蛋糕切成八块。桌边只有七个人，最后一块却已经被垂耳兔拖到了画板后面。",
    "追上兔子", "回复 7 生命，获得无色牌《第八块蛋糕》。", "你拿回蛋糕。画板上画的，竟然是刚才推门进来的你。",
    "留到休息时", "进入下一个休息处时，额外回复 13 生命。", "栞用丝带系紧盒子，轻声提醒你在下一个休息处打开。")
{
    protected override async Task Left()
    {
        await CreatureCmd.Heal(Guest.Creature, 7);
        await Give(Guest.RunState.CreateCard<TeaEighthSlice>(Guest));
    }
    protected override Task Right() => RelicCmd.Obtain<TeaPackedCake>(Guest);
}

// The delayed choices are visible, saved event relics. They expire on use, so
// loading a game never requires replaying the event or maintaining static state.
public abstract class TeaPromise(HeroData hero, string name, string text) : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool IsAllowedInShops => false;
    public override bool IsAllowedAtNeow(Player player) => false;
    public override string PackedIconPath => TeaIcons.Path(hero,this);
    protected override string PackedIconOutlinePath => TeaIcons.Path(hero,this);
    protected override string BigIconPath => TeaIcons.Path(hero,this);
    public override List<(string,string)> Localization => new RelicLoc(name, text, "小菜茶会 · " + hero.Name);
}

[Pool(typeof(EventRelicPool))]
public sealed class TeaSleepy() : TeaPromise(HeroCatalog.Rin, "裹着毛毯", "下一场战斗首回合少抽 1 张。")
{
    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player == Owner && player.PlayerCombatState?.TurnNumber == 1 ? Math.Max(count - 1, 0) : count;
    public override Task AfterCombatVictory(CombatRoom room) => RelicCmd.Remove(this);
}

[Pool(typeof(EventRelicPool))]
public sealed class TeaReceipt() : TeaPromise(HeroCatalog.Oto, "龙宫收据", "进入下一家商店时领取 90 金。")
{
    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not MerchantRoom) return;
        await PlayerCmd.GainGold(90, Owner);
        await RelicCmd.Remove(this);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class TeaPackedCake() : TeaPromise(HeroCatalog.Shiori, "打包的蛋糕", "进入下一个休息处时回复 13 生命。")
{
    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not RestSiteRoom) return;
        await CreatureCmd.Heal(Owner.Creature, 13);
        await RelicCmd.Remove(this);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class TeaHotDish() : TeaPromise(HeroCatalog.Aine, "蒜香披萨",
    "下两场战斗首回合少 1 能量。该回合第一张攻击牌的首段伤害加 12。")
{
    [SavedProperty] public int BattlesLeft { get; set; } = 2;
    public override bool ShowCounter => true;
    public override int DisplayAmount => BattlesLeft;
    private bool ready;
    private CardPlay? first;

    public override Task BeforeCombatStart()
    {
        ready = true;
        first = null;
        return Task.CompletedTask;
    }

    private bool Opening => Owner.PlayerCombatState?.TurnNumber == 1;
    public override Task AfterEnergyReset(Player player) =>
        player == Owner && Opening ? PlayerCmd.LoseEnergy(1, player) : Task.CompletedTask;

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (ready && Opening && cardPlay.Player == Owner && cardPlay.Card.Type == CardType.Attack)
        {
            ready = false;
            first = cardPlay;
        }
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource?.Type != CardType.Attack || dealer != Owner.Creature || !Opening ||
            !props.HasFlag(ValueProp.Move)) return 0;
        return (ready && cardPlay == null) || (first != null && first == cardPlay) ? 12 : 0;
    }

    public override Task AfterDamageGiven(PlayerChoiceContext ctx, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        // This callback runs after damage has been calculated for every target of a hit.
        if (first != null && dealer == Owner.Creature && cardSource == first.Card && props.HasFlag(ValueProp.Move))
            first = null;
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay cardPlay)
    {
        if (first == cardPlay) first = null;
        return Task.CompletedTask;
    }

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        BattlesLeft--;
        InvokeDisplayAmountChanged();
        if (BattlesLeft <= 0) await RelicCmd.Remove(this);
    }
}

[Pool(typeof(EventRelicPool))]
public sealed class TeaPetErrand() : TeaPromise(HeroCatalog.Uru, "MKK 的差事",
    "选中的攻击牌缺席下一场战斗，胜利后升级归还。")
{
    [SavedProperty] public int DeckIndex { get; set; }
    [SavedProperty] public string CardEntry { get; set; } = "";
    [SavedProperty] public int AcquiredOn { get; set; }
    private CardModel? marked;
    private CardModel? absent;

    public void Mark(CardModel card, IReadOnlyList<CardModel> cards)
    {
        marked = card;
        DeckIndex = cards.ToList().IndexOf(card);
        CardEntry = card.Id.Entry;
        AcquiredOn = card.FloorAddedToDeck ?? -1;
    }

    public override async Task BeforeCombatStart()
    {
        // Remove only the combat copy. The permanent card, including enchantments
        // and its original floor, stays in the deck even if the run is interrupted.
        var deck = Owner.Deck.Cards;
        bool Match(CardModel c) => c.Id.Entry == CardEntry && (c.FloorAddedToDeck ?? -1) == AcquiredOn;
        var original = marked ?? deck.ElementAtOrDefault(DeckIndex);
        if (original == null || !Match(original)) original = deck.FirstOrDefault(Match);
        if (original == null || !deck.Contains(original)) return;
        var copy = Owner.PlayerCombatState?.AllCards.FirstOrDefault(c => c.DeckVersion == original);
        if (copy == null) return;
        await CardPileCmd.RemoveFromCombat(copy, skipVisuals: true);
        absent = original;
    }

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (absent is { IsUpgradable: true, IsUpgraded: false } && Owner.Deck.Cards.Contains(absent))
            CardCmd.Upgrade(absent);
        await RelicCmd.Remove(this);
    }
}
