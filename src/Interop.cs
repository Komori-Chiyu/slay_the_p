using MegaCrit.Sts2.Core.Commands.Builders;

namespace Tea;

// The native kits already apply their own form modifiers and count their own
// hits. These hooks cover only colorless cards and cards borrowed from other pools.
public abstract partial class TeaRelic
{
    private bool IsForeign(CardModel card) => card is not TeaCard tea || tea.D.Hero != Info;
    private static bool IsMove(ValueProp props) =>
        props.HasFlag(ValueProp.Move) && !props.HasFlag(ValueProp.Unpowered);

    public override async Task AfterAttack(PlayerChoiceContext ctx, AttackCommand command)
    {
        if (Live is not RinKit rin || command.Attacker != Owner.Creature ||
            command.ModelSource is not CardModel { Type: CardType.Attack } source ||
            !IsForeign(source) || !IsMove(command.DamageProps)) return;
        // One result group per executed hit, containing one result per target.
        // A fully blocked hit counts. Empty groups and hits skipped on death don't.
        int segments = command.Results.Count(group => group.Count > 0);
        if (segments == 0) return;
        var previous = rin.Ctx;
        rin.Ctx = ctx;
        try { await rin.CountHits(segments); }
        finally { rin.Ctx = previous; }
        // Wine accrues on the third hit. AfterCardPlayed applies any
        // first-batch bonuses after all segments of the attack resolve.
    }
}
