namespace Tea;

// All per-combat flags live on the combat kit. No global player references.
internal sealed partial class NanoKit
{
    int standTurn = -1;

    internal Task Tomato()
    {
        Both(5);
        return Task.CompletedTask;
    }

    void RewardFreeSwap()
    {
        if (standTurn == TurnNo || !Pair || P.GetRelic<BatMusicStand>() is not { } stand) return;
        standTurn = TurnNo;
        stand.Flash();
        Stitch(0, 1, false);
    }
}

internal sealed partial class KomoriKit
{
    bool badgeIssued;

    internal Task PenguinSoda()
    {
        Gain(3);
        return Draw(1);
    }

    async Task IssueBadgeCards()
    {
        if (badgeIssued || P.GetRelic<RourouBadge>() is not { } badge) return;
        badgeIssued = true;
        badge.Flash();
        await Add("T01");
        await Add("T02");
    }
}

internal sealed partial class RinKit
{
    bool keyUsed;

    internal async Task GrapeJuice()
    {
        bool lowBefore = Low;
        await Restore(6);
        if (lowBefore) await Buff("tempStr", 2);
    }

    async Task RewardKey()
    {
        if (keyUsed || P.GetRelic<StarlightKey>() is not { } key) return;
        keyUsed = true;
        key.Flash();
        await Mana(1);
        await Draw(1);
    }
}

internal sealed partial class AineKit
{
    bool gloveOffered;

    internal async Task IceSoda()
    {
        coldRewards = hotRewards = 0;
        if (Hand.Length >= 2 && await Choose("反转手牌？", "保持顺序", "反转") == 1)
            await Flip();
    }

    async Task<(bool, bool, bool)> GloveChoice()
    {
        if (gloveOffered || P.GetRelic<OvenGloves>() is not { } gloves) return (false, false, true);
        gloveOffered = true;
        gloves.Flash();
        int pick = await Choose("隔热手套 · 这张牌从哪里打出？", "中央", "最左 · 冷出", "最右 · 热出");
        return (pick == 1, pick == 2, pick is not (1 or 2));
    }
}

internal sealed partial class OtoKit
{
    internal async Task BottledPalace()
    {
        await GiftClaw(false);
        await GiftClaw(true);
    }

    internal Task RedeemReceipt() { Sharpen(2); return Task.CompletedTask; }
}

internal sealed partial class UruKit
{
    bool medalUsed;

    internal async Task PetFood()
    {
        int kind = await Choose("宠物罐头 · 召唤哪一种？", Names);
        if (kind >= 0 && kind < Names.Length) await Act(await Summon((Breed)kind));
    }

    Task RewardFirstEvoke()
    {
        if (medalUsed || P.GetRelic<StarBearMedal>() is not { } medal) return Task.CompletedTask;
        medalUsed = true;
        medal.Flash();
        return Draw(2);
    }
}

internal sealed partial class ShioriKit
{
    bool headphonesUsed;

    internal async Task ThroatTea()
    {
        await Gain(4);
        await Draw(1);
    }

    async Task RestoreHeadphones()
    {
        if (headphonesUsed || P.GetRelic<DreamHeadphones>() is not { } headphones) return;
        headphonesUsed = true;
        headphones.Flash();
        await Gain(3);
    }
}
