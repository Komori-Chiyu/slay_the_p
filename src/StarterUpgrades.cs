namespace Tea;

public abstract partial class TeaRelic
{
    // TouchOfOrobas asks BaseLib for a canonical replacement. The game clones
    // and replaces the relic in its original slot. Do not obtain another copy.
    public override RelicModel? GetUpgradeReplacement() => Info.Key switch
    {
        "Nano" => ModelDb.Relic<RefinedNano>(),
        "Komori" => ModelDb.Relic<RefinedKomori>(),
        "Rin" => ModelDb.Relic<RefinedRin>(),
        "Aine" => ModelDb.Relic<RefinedAine>(),
        "Oto" => ModelDb.Relic<RefinedOto>(),
        "Uru" => ModelDb.Relic<RefinedUru>(),
        "Shiori" => ModelDb.Relic<RefinedShiori>(),
        _ => null
    };

    private bool activeStarter;
    private bool ClaimStarter()
    {
        if (Owner.Character is not TeaHero hero || hero.Info != Info) return false;
        // Also tolerate copied relics supplied by another mod or a custom run.
        // Only the selected instance receives callbacks and resets the combat kit.
        var leader = Owner.Relics.OfType<TeaRelic>().Where(r => r.Info == Info && !r.IsMelted)
            .OrderByDescending(r => r is RefinedTeaRelic).FirstOrDefault();
        if (!ReferenceEquals(leader, this)) { activeStarter = false; return false; }
        if (activeStarter && Kit.Active(Owner) != null) return false;
        activeStarter = true;
        return true;
    }
}

public abstract class RefinedTeaRelic(HeroData hero, string extra) : TeaRelic
{
    public sealed override HeroData Info => hero;
    public override bool IsAllowedInShops => false;
    public override bool IsAllowedAtNeow(Player player) => false;
    public override List<(string,string)> Localization => new RelicLoc(Info.Relic + "＋",
        Info.Description.Replace("每战储存 6 治疗", "每战储存 9 治疗")
            .Replace("开战有 3 个宠物位", "开战有 4 个宠物位") + extra, "小菜茶会 · " + Info.Name);
}

[Pool(typeof(NanoRelics))]
public sealed class RefinedNano() : RefinedTeaRelic(HeroCatalog.Nano,
    "每回合免费换位后，若两只蝠都在，下一次蝠击额外结算 1 次。");
[Pool(typeof(KomoriRelics))]
public sealed class RefinedKomori() : RefinedTeaRelic(HeroCatalog.Komori,
    "进入企鹅时抽 2 张。退出时，将一张《肉肉掩护》加入手牌。");
[Pool(typeof(RinRelics))]
public sealed class RefinedRin() : RefinedTeaRelic(HeroCatalog.Rin,
    "每次满足连击条件时，可以将本次治疗推迟至回合结束。");
[Pool(typeof(AineRelics))]
public sealed class RefinedAine() : RefinedTeaRelic(HeroCatalog.Aine,
    "每回合可以免费将最左一张牌移到最右，或将最右一张移到最左。");
[Pool(typeof(OtoRelics))]
public sealed class RefinedOto() : RefinedTeaRelic(HeroCatalog.Oto,
    "开战时每 2 枚亮鳞使本场所有《龙爪》伤害增加 1，至少增加 1。");
[Pool(typeof(UruRelics))]
public sealed class RefinedUru() : RefinedTeaRelic(HeroCatalog.Uru,
    "开战再召唤一只护卫型 MKK。");
[Pool(typeof(ShioriRelics))]
public sealed class RefinedShiori() : RefinedTeaRelic(HeroCatalog.Shiori,
    "开战额外获得 3 层困意。");
