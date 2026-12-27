using MegaCrit.Sts2.Core.Commands.Builders;

namespace Tea;

// The native kits already apply their own form modifiers and count their own
// hits. These hooks cover only colorless cards and cards borrowed from other pools.
public abstract partial class TeaRelic
{
    private bool IsForeign(CardModel card) => card is not TeaCard tea || tea.D.Hero != Info;
    private static bool IsMove(ValueProp props) =>
        props.HasFlag(ValueProp.Move) && !props.HasFlag(ValueProp.Unpowered);

    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Player == Owner && IsForeign(play.Card) && Live is KomoriKit komori)
            komori.BeginForeign(play);
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayedLate(PlayerChoiceContext ctx, CardPlay play)
    {
        if (play.Player == Owner && IsForeign(play.Card) && Live is KomoriKit komori)
            komori.EndForeign(play);
        return Task.CompletedTask;
    }

    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner.Creature || block <= 0 || !IsMove(props) ||
            cardSource is not { IsMutable: true } || cardSource.Owner != Owner ||
            !IsForeign(cardSource) || Live is not KomoriKit komori) return 0;
        return komori.ForeignBlockBonus(cardSource, cardPlay);
    }

    public override Task AfterModifyingBlockAmount(decimal amount, CardModel? source, CardPlay? play)
    {
        if (play != null && source != null && Live is KomoriKit komori)
            komori.NoteForeignBlock(source, play);
        return Task.CompletedTask;
    }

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
        // AfterCardPlayed calls Resolve once the whole card finishes. Only that
        // final step may withdraw healing from the reserve.
    }
}

internal sealed partial class KomoriKit
{
    // Each replay gets a new CardPlay. A list also handles nested auto-plays
    // without resetting the outer card's previously consumed bonuses.
    private sealed class BorrowedPlay(CardPlay play)
    {
        public readonly CardPlay Play = play;
        public bool Hit, Block;
    }

    private readonly List<BorrowedPlay> borrowed = [];
    private BorrowedPlay? Lookup(CardModel source, CardPlay? play = null) =>
        borrowed.FindLast(state => state.Play.Card == source && (play == null || play == state.Play));

    internal void BeginForeign(CardPlay play) => borrowed.Add(new BorrowedPlay(play));
    internal void EndForeign(CardPlay play) => borrowed.RemoveAll(state => state.Play == play);

    // A null play is normally a hand preview. Never consume its displayed bonus.
    internal int ForeignAttackBonus(CardModel source, CardPlay? play) =>
        Lookup(source, play)?.Hit == true ? 0 : FirstBonus;
    internal int ForeignBlockBonus(CardModel source, CardPlay? play) =>
        form == Form.Komori && Lookup(source, play)?.Block != true ? 2 : 0;

    internal void NoteForeignHit(CardModel source)
    {
        // Called only after all targets in one damage segment were evaluated.
        if (Lookup(source) is { } state) state.Hit = true;
    }

    internal void NoteForeignBlock(CardModel source, CardPlay play)
    {
        if (Lookup(source, play) is { } state) state.Block = true;
    }
}
