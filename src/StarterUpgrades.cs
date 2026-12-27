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
            .Replace("1 费、保留的《翻面》", "0 费、保留的《翻面＋》")
            .Replace("开战有 3 个宠物位", "开战有 4 个宠物位") + extra, "P塔高手 · " + Info.Name);
}

[Pool(typeof(NanoRelics))]
public sealed class RefinedNano() : RefinedTeaRelic(HeroCatalog.Nano,
    "打出《交换位置》后，若两只蝠都在，下一次蝠击额外结算 1 次。");
[Pool(typeof(KomoriRelics))]
public sealed class RefinedKomori() : RefinedTeaRelic(HeroCatalog.Komori,
    "");
[Pool(typeof(RinRelics))]
public sealed class RefinedRin() : RefinedTeaRelic(HeroCatalog.Rin,
    "满足连击条件时，若治疗会使生命超过半血，自动推迟至回合结束。");
[Pool(typeof(AineRelics))]
public sealed class RefinedAine() : RefinedTeaRelic(HeroCatalog.Aine,
    "每回合抽牌后获得一张 0 费的《转盘》。");
[Pool(typeof(OtoRelics))]
public sealed class RefinedOto() : RefinedTeaRelic(HeroCatalog.Oto,
    "开战时每 2 枚亮鳞使本场所有《龙爪》伤害增加 1，至少增加 1。");
[Pool(typeof(UruRelics))]
public sealed class RefinedUru() : RefinedTeaRelic(HeroCatalog.Uru,
    "开战再召唤一只护卫型 MKK。");
[Pool(typeof(ShioriRelics))]
public sealed class RefinedShiori() : RefinedTeaRelic(HeroCatalog.Shiori,
    "开战额外获得 3 层困意。");
