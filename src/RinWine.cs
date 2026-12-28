using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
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

    // Withdrawing a conditional bonus isn't a new debuff. A negative
    // PowerCmd.Apply would spend Artifact and permanently retain the bonus.
    private async Task WithdrawWineStrength(int amount)
    {
        if (Me.IsDead || Me.CombatState == null) return;
        if (Me.GetPower<StrengthPower>() is { } strength)
        {
            strength.SetAmount(strength.Amount - amount);
            if (strength.ShouldRemoveDueToAmount()) await PowerCmd.Remove(strength);
        }
        else
        {
            // A prior enemy debuff may have cancelled all visible Strength.
            ModelDb.Power<StrengthPower>().ToMutable().ApplyInternal(Me, -amount);
        }
    }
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
