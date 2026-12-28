namespace Tea;

// No mid-run relics or potion use in a starter-only comparison.
abstract partial class Kit { protected bool EnhancedStarter => false; }
internal sealed partial class NanoKit
{
    void RewardFreeSwap() { }
    Task<int> PickBat(string prompt,string frontText,string? rearText,bool optional=false) =>
        Choose(prompt,[frontText,..(rearText==null?Array.Empty<string>():new[]{rearText}),..(optional?new[]{"保留"}:Array.Empty<string>())]);
}
internal sealed partial class KomoriKit { Task IssueBadgeCards() => Task.CompletedTask; }
internal sealed partial class RinKit
{
    Task RewardKey() => Task.CompletedTask;
    Task WithdrawWineStrength(int amount) => Buff("str", -amount);
}
internal sealed partial class AineKit
{
    Task<int> PickEdge(CardModel card) => Choose("移到哪一端？","左 · 冷冻","右 · 炙热");
}
internal sealed partial class UruKit { Task RewardFirstEvoke() => Task.CompletedTask; }
internal sealed partial class ShioriKit { Task RestoreHeadphones() => Task.CompletedTask; }
