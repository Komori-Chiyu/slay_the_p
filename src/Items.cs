using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Tea;

// Use the same HeroData and pool classes as the starter relics. The game controls
// the actual roll, inventory, potion consumption and save/load cycle.
public abstract class TeaDrink(HeroData hero, string name, string text) : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override List<(string,string)> Localization => new PotionLoc(name, text);
    public override string CustomPackedImagePath => TeaIcons.Path(hero,this);
    public override string CustomPackedOutlinePath => TeaIcons.Path(hero,this);
    public override string CustomLargeImagePath => TeaIcons.Path(hero,this);

    internal abstract Task Apply(Kit kit);
    protected sealed override async Task OnUse(PlayerChoiceContext ctx, Creature? target)
    {
        var kit = Kit.For(Owner, hero);
        var prior = kit.Ctx;
        kit.Ctx = ctx;
        try { await Apply(kit); }
        finally
        {
            kit.Ctx = prior;
            Hud.Refresh(kit);
        }
    }
}

[Pool(typeof(NanoPotions))]
public sealed class TomatoJuice() : TeaDrink(HeroCatalog.Nano, "番茄原汁", "两个位置各牵丝 5。溢出的生命不会转给菜羽。")
{
    internal override Task Apply(Kit kit) => ((NanoKit)kit).Tomato();
}

[Pool(typeof(KomoriPotions))]
public sealed class PenguinSoda() : TeaDrink(HeroCatalog.Komori, "企鹅汽水", "获得 3 点cup值，抽 1 张牌。")
{
    internal override Task Apply(Kit kit) => ((KomoriKit)kit).PenguinSoda();
}

[Pool(typeof(RinPotions))]
public sealed class DoubleGrapeJuice() : TeaDrink(HeroCatalog.Rin, "双倍葡萄汁", "回复 6 生命。若饮用前生命不高于上限的一半，本回合获得 2 力量。")
{
    public override bool CanBeGeneratedInCombat => false;
    internal override Task Apply(Kit kit) => ((RinKit)kit).GrapeJuice();
}

[Pool(typeof(AinePotions))]
public sealed class CrushedIceSoda() : TeaDrink(HeroCatalog.Aine, "碎冰苏打", "可反转手牌顺序。将一张升级版《锅铲》加入手牌。")
{
    internal override Task Apply(Kit kit) => ((AineKit)kit).IceSoda();
}

[Pool(typeof(OtoPotions))]
public sealed class BottledPalace() : TeaDrink(HeroCatalog.Oto, "瓶装龙宫", "将两张《龙爪》加入手牌，其中一张已升级。")
{
    internal override Task Apply(Kit kit) => ((OtoKit)kit).BottledPalace();
}

[Pool(typeof(UruPotions))]
public sealed class PetCannedFood() : TeaDrink(HeroCatalog.Uru, "宠物罐头", "选择一种 MKK 召唤，令它立刻额外行动一次。")
{
    internal override Task Apply(Kit kit) => ((UruKit)kit).PetFood();
}

[Pool(typeof(ShioriPotions))]
public sealed class ThroatTea() : TeaDrink(HeroCatalog.Shiori, "润喉糖茶", "获得 4 层困意，抽 1 张牌。")
{
    internal override Task Apply(Kit kit) => ((ShioriKit)kit).ThroatTea();
}

public abstract class TeaKeepsake(HeroData hero, string name, string text, string flavor) : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override List<(string,string)> Localization => new RelicLoc(name, text, flavor);
    public override string PackedIconPath => TeaIcons.Path(hero,this);
    protected override string PackedIconOutlinePath => TeaIcons.Path(hero,this);
    protected override string BigIconPath => TeaIcons.Path(hero,this);
}

[Pool(typeof(NanoRelics))]
public sealed class BatMusicStand() : TeaKeepsake(HeroCatalog.Nano, "蝙蝠谱架",
    "每回合首次打出《交换位置》后，新的前蝠回复 1 生命。", "两只小蝙蝠挤在同一行五线谱上。");

[Pool(typeof(KomoriRelics))]
public sealed class RourouBadge() : TeaKeepsake(HeroCatalog.Komori, "肉肉的工牌",
    "每场战斗第一次切到小森时，将一张肉肉进攻和一张肉肉掩护加入手牌。", "上面写着两份工作，只开一份工资。");

[Pool(typeof(RinRelics))]
public sealed class StarlightKey() : TeaKeepsake(HeroCatalog.Rin, "星沙杯的钥匙",
    "每场战斗首次从不高于半血回复至高于半血时，获得 1 能量，抽 1 张牌。战后回复不触发。", "颁奖台下，有人还想再打一局。");

[Pool(typeof(AineRelics))]
public sealed class OvenGloves() : TeaKeepsake(HeroCatalog.Aine, "隔热手套",
    "每场战斗的第一个回合开始时，将一张《锅铲》加入手牌。", "左手端冷面，右手接烤盘。")
{
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext ctx, Player player)
    {
        if (player != Owner || Kit.Active(player) is not AineKit { TurnNo: 1 } ||
            player.Creature.CombatState is not { } state) return;
        Flash();
        var card = state.CreateCard(ModelDb.Card<AineB03>(), player);
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
    }
}

[Pool(typeof(OtoRelics))]
public sealed class HeartCurl() : TeaKeepsake(HeroCatalog.Oto, "心形呆毛",
    "商店实际消费后，下一场战斗中所有《龙爪》伤害增加 2。多次消费和多个商店不叠加。", "买了东西还会有找零。")
{
    // This is the only item in this group whose state crosses a room boundary.
    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public bool HasReceipt { get; set; }
    public override bool ShowCounter => true;
    public override int DisplayAmount => HasReceipt ? 2 : 0;

    public override Task AfterItemPurchased(Player player, MerchantEntry itemPurchased, int goldSpent)
    {
        if (player == Owner && goldSpent > 0 && !HasReceipt)
        {
            HasReceipt = true;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task BeforeCombatStartLate()
    {
        if (!HasReceipt || Kit.Active(Owner) is not OtoKit kit) return;
        HasReceipt = false;
        InvokeDisplayAmountChanged();
        Flash();
        await kit.RedeemReceipt();
        Hud.Refresh(kit);
    }
}

[Pool(typeof(UruRelics))]
public sealed class StarBearMedal() : TeaKeepsake(HeroCatalog.Uru, "星星熊徽章",
    "每场战斗首次激发 MKK 后，抽 2 张牌，并获得 1 点母星信号，持续至战斗结束。MKK 的伤害与格挡各加 1。", "投票时，熊团子也投给了星星熊。");

[Pool(typeof(ShioriRelics))]
public sealed class DreamHeadphones() : TeaKeepsake(HeroCatalog.Shiori, "守夢人的耳机",
    "每场战斗首次释梦后，恢复 3 层困意。", "那句晚安好像还在耳边。");

// Shared items also work on base-game characters, without relying on a Tea Kit.
[Pool(typeof(SharedRelicPool))]
public sealed class SeventhChair() : TeaKeepsake(HeroCatalog.Komori, "第七把椅子",
    "每场战斗手动打出第 7 张牌后，获得 7 格挡，抽 1 张牌。", "人齐了，开茶会吧。")
{
    int plays;
    public override RelicRarity Rarity => RelicRarity.Common;
    public override bool ShowCounter => true;
    public override int DisplayAmount => plays;

    public override Task BeforeCombatStart()
    {
        plays = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Player != Owner || play.IsAutoPlay || !play.IsFirstInSeries) return;
        plays++;
        InvokeDisplayAmountChanged();
        if (plays != 7) return;
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, 7, ValueProp.Unpowered, null);
        await CardPileCmd.Draw(ctx, 1, Owner);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        plays = 0;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }
}

[Pool(typeof(SharedRelicPool))]
public sealed class SparePlug() : TeaKeepsake(HeroCatalog.Uru, "备用插头",
    "每场战斗首次主动结束回合且至少剩余 1 能量时，下回合额外获得 1 能量。", "这次拔掉插头也不会立刻下播。")
{
    bool triggered, pending;

    public override Task BeforeCombatStart()
    {
        triggered = pending = false;
        return Task.CompletedTask;
    }

    public override Task AfterAutoPostPlayPhaseEntered(PlayerChoiceContext ctx, Player player)
    {
        // The player end-turn action is reversible. Forced endings are marked as
        // non-reversible before entering the automatic end-of-turn phase.
        if (player == Owner && !triggered && player.PlayerCombatState?.Energy >= 1 &&
            CombatManager.Instance.CanUnEndTurn(player))
        {
            triggered = pending = true;
            Flash();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner || !pending) return;
        pending = false;
        await PlayerCmd.GainEnergy(1, Owner);
    }
}

[Pool(typeof(SharedRelicPool))]
public sealed class ChocolateRadio() : TeaKeepsake(HeroCatalog.Oto, "巧克电台",
    "每场战斗首次在同一回合打出攻击、技能和能力三种牌后，抽 2 张牌，获得 1 能量。", "今天的三个频道都有人在听。")
{
    public override RelicRarity Rarity => RelicRarity.Rare;
    bool triggered;
    int types;

    public override Task BeforeCombatStart()
    {
        triggered = false;
        types = 0;
        return Task.CompletedTask;
    }

    public override Task AfterEnergyReset(Player player)
    {
        if (player == Owner) types = 0;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Player != Owner || triggered) return;
        types |= play.Card.Type switch
        {
            CardType.Attack => 1,
            CardType.Skill => 2,
            CardType.Power => 4,
            _ => 0
        };
        if (types != 7) return;
        triggered = true;
        Flash();
        await CardPileCmd.Draw(ctx, 2, Owner);
        await PlayerCmd.GainEnergy(1, Owner);
    }
}

public abstract class SharedTeaDrink(HeroData art) : CustomPotionModel
{
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override string CustomPackedImagePath => TeaIcons.Path(art,this);
    public override string CustomPackedOutlinePath => TeaIcons.Path(art,this);
    public override string CustomLargeImagePath => TeaIcons.Path(art,this);
}

[Pool(typeof(SharedPotionPool))]
public sealed class WakeUpTea() : SharedTeaDrink(HeroCatalog.Shiori)
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override List<(string,string)> Localization => new PotionLoc("提神红茶",
        "从弃牌堆选一张非能力牌放到抽牌堆顶，再抽 1 张牌。没有可选牌时直接抽牌。",
        ("selectionScreenPrompt","选一张非能力牌放到抽牌堆顶。"));

    protected override async Task OnUse(PlayerChoiceContext ctx, Creature? target)
    {
        if (Owner.PlayerCombatState is not { } state) return;
        static bool Eligible(CardModel card) => card.Type != CardType.Power;
        if (state.DiscardPile.Cards.Any(Eligible))
        {
            var picks = await CardSelectCmd.FromCombatPile(ctx, state.DiscardPile, Owner,
                new CardSelectorPrefs(SelectionScreenPrompt, 1), Eligible);
            if (picks.FirstOrDefault() is { } card)
                await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
        }
        await CardPileCmd.Draw(ctx, 1, Owner);
    }
}

[Pool(typeof(SharedPotionPool))]
public sealed class RainbowSoda() : SharedTeaDrink(HeroCatalog.Aine)
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override List<(string,string)> Localization => new PotionLoc("七色气泡水",
        "从三张随机茶会无色牌中选择一张加入手牌。本回合免费，打出后消耗。手牌已满时不能使用。");
    public override bool PassesCustomUsabilityCheck =>
        !IsMutable || Owner?.PlayerCombatState?.Hand.Cards.Count < CardPile.MaxCardsInHand;

    protected override async Task OnUse(PlayerChoiceContext ctx, Creature? target)
    {
        var offers = CardFactory.GetDistinctForCombat(Owner, NeutralTeaCard.Rewards,
            3, Owner.RunState.Rng.CombatCardGeneration).ToList();
        foreach (var card in offers)
        {
            card.SetToFreeThisTurn();
            card.AddKeyword(CardKeyword.Exhaust);
        }
        var pick = await CardSelectCmd.FromChooseACardScreen(ctx, offers, Owner);
        if (pick != null) await CardPileCmd.AddGeneratedCardToCombat(pick, PileType.Hand, Owner);
    }
}
