using HarmonyLib;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Tea;

public abstract partial class TeaRelic
{
    // Store only the permanent bonus on the mutable relic. Zero is omitted
    // from saves, including for every other character's starter.
    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public int WineBonus { get; set; }

    public override bool ShowCounter => Info.Key == "Rin" && WineBonus > 0;
    public override int DisplayAmount => WineBonus;

    internal void RaiseCellar(int amount)
    {
        WineBonus = amount;
        InvokeDisplayAmountChanged();
        Flash();
    }
}

internal sealed partial class RinKit
{
    private TeaRelic? ring;
    internal void BindRing(TeaRelic relic)
    {
        ring = relic;
        WineBonus = relic.WineBonus;
    }
    partial void SaveWineBonus(int amount) => ring?.RaiseCellar(amount);
}

// Touch of Orobas obtains a new mutable relic. Carry the run counter across
// the actual swap, without touching the canonical preview model.
[HarmonyPatch(typeof(RelicCmd),nameof(RelicCmd.Replace))]
internal static class RinWineUpgrade
{
    [HarmonyPrefix]
    static void CopyBonus(RelicModel __0, RelicModel __1)
    {
        if (__0 is RinRelic old && __1 is RefinedRin { IsMutable: true } upgraded)
            upgraded.WineBonus = old.WineBonus;
    }
}
