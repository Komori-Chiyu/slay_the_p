using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Tea;

// The yellow stars behind the crate fall directly beneath the event text.
[HarmonyLib.HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Events.NEventLayout),"SetDescription")]
internal static class MissingPetCaption
{
    static void Postfix(EventModel ____event, Godot.Control ____description)
    {
        if(____event is not TeaMissingPet || ____description==null)return;
        ____description.AddThemeConstantOverride("outline_size",5);
        ____description.AddThemeColorOverride("font_outline_color",new Godot.Color("101c2b"));
    }
}

// BaseLib registers events with no Acts override in the game's shared event pool.
// The native room queue records visited event IDs and owns the option history.
public abstract class TeaVisit(HeroData host, string title, string intro,
    string left, string leftText, string leftEnd,
    string right, string rightText, string rightEnd,
    params (string Hero, string Intro, string Left, string Right, string Leave)[] stories) : CustomEventModel
{
    protected Player Guest => Owner!;
    protected IReadOnlyList<CardModel> Deck => Guest.Deck.Cards;
    public override string CustomInitialPortraitPath => TeaIcons.Path(host,this);
    // Register all pages on the canonical event. Choose the narrator only on
    // the live event, where Owner is known. Choices keep their original keys.
    public override List<(string,string)> Localization => new EventLoc(title, [
        new EventPageLoc("INITIAL", intro,
            new EventOptionLoc("LEFT", left, leftText),
            new EventOptionLoc("RIGHT", right, rightText),
            new EventOptionLoc("LEAVE", "离开", "继续爬塔。")),
        new EventPageLoc("LEFT", leftEnd),
        new EventPageLoc("RIGHT", rightEnd),
        new EventPageLoc("LEAVE", "你向" + host.Name + "道别，沿着台阶往上走。"),
        ..stories.SelectMany(s => new EventPageLoc[] {
            new(StoryKey("INITIAL",s.Hero),s.Intro),
            new(StoryKey("LEFT",s.Hero),s.Left),
            new(StoryKey("RIGHT",s.Hero),s.Right),
            new(StoryKey("LEAVE",s.Hero),s.Leave)
        })
    ]);
    private static string StoryKey(string page, string hero) => page + "_" + hero.ToUpperInvariant();
    private LocString Story(string page) => PageDescription(
        Owner?.Character is TeaHero player && stories.Any(s => s.Hero == player.Info.Key)
            ? StoryKey(page, player.Info.Key) : page);
    public override LocString InitialDescription => Story("INITIAL");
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
            SetEventFinished(Story(key));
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
    "借用剪刀", "花 58 金，移除一张可移除的非诅咒牌。", "咔嚓。菜羽这次剪掉了你指定的那一张。",
    ("Nano", "隔壁店的薯片半价。你刚拆开第三包，两只牵丝蝠就叼着剪刀回来了。刀柄上挂着价签。",
        "你把最后两片分给它们。两只小蝠合力从袋底拖出一张磨得发亮的牌。",
        "你用指尖点了点那张牌。咔嚓！这回它们倒是合拍。", "你收好薯片，带着两只小蝠继续爬塔。"))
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
    "合并片尾", "选两张同名、可升级的未升级牌。先选保留并升级的，再选移除的。", "两份片尾合成了一份，最后还多出了一行特别鸣谢。",
    ("Komori", "你刚在片尾签下古守血遊，肉肉又递来一份。上面已经签好了小森千羽，笔迹眼熟得很。",
        "你翻过名牌，又签了一次。两张牌上的字迹果然一模一样。",
        "你把两份片尾订在一起，在特别鸣谢里写上肉肉。", "你向台下鞠了一躬，趁肉肉还没喊安可溜下了台。"))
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
    "盯紧屏幕", "获得无色牌《提前报点》。", "拐角的影子动了一下。你比鈴早半秒喊出了它的位置。",
    ("Rin", "监控室的屏幕上亮着下一层的走廊。你把毛毯往肩上一披，耳机里正好传来脚步声。",
        "脚步声越来越远。你醒来时，毛毯还缠在手腕上。",
        "「左边拐角，两个！」你报完点，屏幕上才冒出第二个脑袋。", "你叠好毛毯，记住了屏幕上的路线。"))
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
    "趁热吃", "接下来两场战斗首回合少 1 能量，但该回合第一张攻击牌的首段伤害加 12。", "这次放了几倍的蒜？你没听清，已经冲出了厨房。",
    ("Aine", "冷面刚过完冰水，烤箱也响了。你一手端着冷面，一手托着蒜香披萨，腾不出手来拿筷子。",
        "你用锅铲拌匀冷面，从盘底挑出一张冰凉的新牌。",
        "你咬了一大口，终于想起刚才那碗蒜泥已经倒过一次了。", "你把两份都放到料理台上，留给下一位客人。"))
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
    "当场提货", "付 44 金，增加 5 生命上限并回复 5 生命。", "乙女音收下金币，把一枚温热的龙鳞放到你手上。",
    ("Oto", "龙宫的预售单送到了。你往下翻了三页，终于在小字里找到返款的条件。还好，下一家商店就能兑。",
        "你在收据上按了个金色爪印，又算了一遍能赚多少。",
        "你数出金币，拆开包裹。龙鳞还是温热的。", "你把钱袋扎紧。今天一枚都没花。"))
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
    "宠物箱里传出细小的敲击声。星熊蹲在箱边，正冲你招手。「能帮我掰一下这个锁扣吗？」",
    "让它带路", "选一张可升级的未升级攻击牌。下一场战斗暂时不能用它，胜利后将它升级。", "MKK 抱着那张牌跑进了下一层。星熊向你保证，它一定会把牌送回来。",
    "撬开箱子", "失去 7 生命，获得遗物「备用插头」。已持有时改为获得 55 金。", "MKK 钻进了星熊的怀里。你把箱底的谢礼收进行囊。",
    ("Rin", "「左边，近点……箱子里！」你循声找到了卡住的宠物箱。一只 MKK 正贴着缝隙往外瞧。",
        "MKK 叼着牌从缝里挤了出去。前方传来两声轻响。好家伙，它还会报点！",
        "你用力一撬，锁扣划破了手套。MKK 跳到你肩上，指了指箱底的谢礼。",
        "你在地图上标出宠物箱的位置，把坐标发给了失主。"),
    ("Uru", "咚，咚咚。你一听就知道是哪只 MKK 掉了队。点名时总慢半拍的那个，这会儿正卡在宠物箱里。",
        "你把牌递进缝里。小家伙一把抱住，从另一头钻了出去。难怪每次点名都少一只！",
        "锁扣刮伤了手。你还没来得及喊疼，走失的 MKK 就一头扎进你怀里，爪子里还攥着宝贝。",
        "你敲了两下集合的暗号。箱子背后的小门开了，队尾多了一串轻快的脚步声。"),
    ("Nano", "两只牵丝蝠一齐停在半空。你敲了四拍，宠物箱里就回了四拍。箱盖卡住了，缝里露出一对小触角。",
        "你把牌从缝里递进去。MKK 带着它钻了出来，踩着拍子跑在最前面。",
        "箱盖弹开，擦过你的手背。两只牵丝蝠一左一右，帮 MKK 把谢礼抬到你面前。",
        "你给失主留了张字条，箱子里的小家伙还在打拍子。"),
    ("Komori", "肉肉趴在宠物箱上不肯走。你凑近一听，箱里有只 MKK 正隔着卡住的盖子跟它打招呼。",
        "MKK 抱着牌挤出缝隙，肉肉扑扇着翅膀给它送行。",
        "你撬开箱子，手心多了一道红印。肉肉和 MKK 已经一起滚到了地上，露出箱底的谢礼。",
        "你留了张字条，抱起还在跟 MKK 挥翅膀的肉肉。"),
    ("Aine", "你循着咚咚声找了半天。锅里的水还没开，倒是旁边的宠物箱卡住了，里面有只饿坏了的 MKK。",
        "「带路可以，别把牌吃了！」MKK 含着牌从缝里钻了出来，朝下一层跑去。",
        "你用锅铲撬开箱盖，震得虎口生疼。MKK 把箱底的宝贝推给了你。",
        "你往缝里塞了块饼干，给失主留了口信。"),
    ("Oto", "宠物箱里叮当作响。你以为是散落的金币，贴近才看清，一只 MKK 正拿小爪子敲那枚卡死的锁扣。",
        "MKK 从后门溜了出来，拿走你的牌作押金。你赶紧在账本上记了一笔。",
        "锁扣弹回来砸到了你的手。你甩着手往箱底一看，居然真的有谢礼。",
        "你把失物招领的纸条贴在箱盖上，没收手续费。"),
    ("Shiori", "宠物箱里传来一阵细碎的敲击声。你轻轻哼了两句，缝里探出一对小触角。MKK 还醒着，箱盖却卡住了。",
        "MKK 抱着牌溜出箱子，轻手轻脚地往前走。你跟着它，绕过了几个熟睡的家伙。",
        "你忍着疼把箱子撬开。MKK 打了个哈欠，把枕在脑袋下的宝贝递给了你。",
        "你把箱子挪到避风处，给失主留了张便条。"))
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
    "留到休息时", "进入下一个休息处时，额外回复 13 生命。", "栞用丝带系紧盒子，轻声提醒你在下一个休息处打开。",
    ("Shiori", "你把蛋糕切成八块。桌边明明只有七个人，最后一块却已经被垂耳兔拖到了画板后面。",
        "你拿回蛋糕。画板上画着刚才追兔子的你，手里还举着蛋糕刀。",
        "你用丝带系紧盒子，在上面写下「到休息处再打开」。", "你把最后一块留给兔子，轻轻带上门。"))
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
