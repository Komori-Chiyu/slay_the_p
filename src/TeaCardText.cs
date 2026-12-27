using System.Text.RegularExpressions;

namespace Tea;

// Apply the Chinese card typography after binding numeric previews. In
// particular, never insert rich text between a verb and its DamageVar.
internal static class TeaCardText
{
    private const string Energy = "[img]res://images/packed/sprite_fonts/ironclad_energy_icon.png[/img]";
    private static readonly Regex EnergyAmount = new(@"(?<!\d)[1-3] 能量");
    private static readonly Regex Points = new(@"(?<=[0-9}]) (?=伤害|固定伤害|格挡|生命|(?:临时)?(?:力量|敏捷))");
    private static readonly Regex Break = new(@"(?<=。)(?!$)|(?<=叠加：)|(?=（同名牌)");
    private static readonly Regex Keywords = new(
        @"《[^》]+》|格挡|临时力量|临时敏捷|力量|敏捷|易伤|虚弱|人工制品|滑溜|超巨化|保留|消耗|虚无|弃牌堆|抽牌堆|手牌|固定伤害|" +
        HeroCatalog.KeywordPattern);

    internal static string Format(string effect)
    {
        string text = Points.Replace(effect, "点");
        text = EnergyAmount.Replace(text, m => string.Concat(Enumerable.Repeat(Energy, m.Value[0]-'0')));
        text = Break.Replace(text.Replace(" ", ""), "\n");
        return Keywords.Replace(text, "[gold]$0[/gold]");
    }
}
