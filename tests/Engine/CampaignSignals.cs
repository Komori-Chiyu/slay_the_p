// One observation per encounter, using the same public combat snapshot as
// the player.  A condition being present, playing two categories of cards,
// and assembling the deck are intentionally three separate measurements.
namespace TeaForecast
{
    internal abstract partial class Kit
    {
        internal abstract bool Signal(string plan, bool ending);
    }
    internal sealed partial class NanoKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "养蝠" => rear >= 6,
            "离场" => departed > 0,
            "合奏" => duets > 0,
            _ => throw new ArgumentException(plan)
        };
    }
    internal sealed partial class KomoriKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "情绪" => swaps >= 2,
            "企鹅" => penguins > 0,
            "肉肉" => totalMinions >= 2,
            _ => throw new ArgumentException(plan)
        };
    }
    internal sealed partial class RinKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "卖血连击" => paidHits >= 3,
            "残血" => Low && hits > 0,
            "回血追击" => heals > 0 && hits > 0,
            _ => throw new ArgumentException(plan)
        };
    }
    internal sealed partial class AineKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "冷藏" => kept.Length > 0,
            "热端" => hotRewards >= 2,
            "温差" => contrast,
            _ => throw new ArgumentException(plan)
        };
    }
    internal sealed partial class OtoKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "存钱" => scales >= 3,
            "花钱" => totalDeals > 0,
            "物理" => zeroAttacks >= 2,
            _ => throw new ArgumentException(plan)
        };
    }
    internal sealed partial class UruKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "自动" => ending && line.Count >= 3,
            "轮换" => totalEvoked >= 2,
            "蓄力" => Strong?.Strength >= 5,
            _ => throw new ArgumentException(plan)
        };
    }
    internal sealed partial class ShioriKit
    {
        internal override bool Signal(string plan,bool ending) => plan switch {
            "催眠" => slept > 0,
            "物理" => spent > 0 && slept == 0 && attacks > 0,
            "持续" => ending && sleepy >= 8 && spent == 0,
            _ => throw new ArgumentException(plan)
        };
    }
}
