namespace Tea;

// No mid-run relics or potion use in a starter-only comparison.
abstract partial class Kit { protected bool EnhancedStarter => false; protected bool Late => false; }
internal sealed partial class NanoKit { void RewardFreeSwap() { } }
internal sealed partial class KomoriKit { Task IssueBadgeCards() => Task.CompletedTask; }
internal sealed partial class RinKit { Task RewardKey() => Task.CompletedTask; }
internal sealed partial class AineKit { Task<(bool, bool, bool)> GloveChoice() => Task.FromResult((false, false, true)); }
internal sealed partial class UruKit { Task RewardFirstEvoke() => Task.CompletedTask; }
internal sealed partial class ShioriKit { Task RestoreHeadphones() => Task.CompletedTask; }
