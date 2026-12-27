namespace Tea;

internal sealed partial class KomoriKit
{
    // Command is resolved after the played card leaves the hand. Other copies
    // of that card are still valid, but the two Rourou tokens never are.
    bool HasCommandTarget(TeaCard played)
    {
        if (P.PlayerCombatState is not { } state) return false;
        var hand = state.Hand.Cards;
        for (int i = 0; i < hand.Count; i++)
        {
            var other = hand[i];
            if (other != played && other.Type is (CardType.Attack or CardType.Skill or CardType.Power)
                && Key(other) is not ("T01" or "T02")) return true;
        }
        return false;
    }

    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState is not { } state) return CardCue.Normal;
        string id = card.D.Id;
        bool home = form == Form.Komori, mori = form == Form.Mori;
        switch (id)
        {
            case "C15" when !HasCommandTarget(card):
            case "U20" when !home && !HasCommandTarget(card):
            case "U14" when Penguin && !CanDrawAfter(card):
            case "M01" when Penguin && !CanDrawAfter(card) && !Me.CombatState!.Players.Any(p =>
                p != P && p.Creature.IsAlive && CanDraw(p,card)):
            case "U17" or "R15" when !CanDrawAfter(card) && !HasCommandTarget(card):
            case "R14" when swaps == 0 && !Penguin && !CanDrawAfter(card):
                return CardCue.Red;
        }

        bool bonus = id switch
        {
            // An actual switch earns charge. A repeated destination and a
            // locked penguin do not, but the rest of the card still works.
            "B03" or "C01" or "C07" or "U02" or "U06" => home,
            "B04" or "C04" or "C13" or "C16" or "U15" or "R07" => mori,
            "U14" or "R10" or "A01" or "M01" => !Penguin,
            "C02" => Penguin && glideDraws < 2 && CanDrawAfter(card),
            "C05" or "C09" or "U01" or "U21" or "R01" => swaps > 0,
            "C06" or "U03" or "U07" or "U16" or "R05" or "R17" => Penguin,
            "C10" or "U04" or "U09" or "R13" => minions > 0,
            "C12" => Penguin || points > 0,
            // Five points generate 企鹅登场 immediately, even when the
            // printed effect only mentions the points themselves.
            "C14" or "M03" => points >= 3,
            "C17" => points + (card.IsUpgraded ? 2 : 1) >= 5,
            "U19" => points + (card.IsUpgraded ? 3 : 2) >= 5,
            "M05" => home || points >= 3,
            "C19" or "U08" => home,
            "C15" or "U05" or "U17" or "R15" or "M04" => HasCommandTarget(card),
            "U12" => Penguin || state.Hand.Cards.Any(c => Key(c) == "T04"),
            "U18" => mori || minions > 0,
            "U20" or "R06" => home || HasCommandTarget(card),
            "U26" => HasCommandTarget(card) || points >= 3, // Gains 2 before Command.
            "U34" => !mori,
            "R02" => totalMinions > 0,
            "R03" => penguins > 0,
            "R04" => Penguin || swaps >= 2,
            "R12" => mori || HasCommandTarget(card),
            "R14" => swaps > 0 || Penguin,
            "T03" => points >= 4 || (swaps == 0 && points + 1 + 2 * premiere >= 5),
            "T01" or "T02" => minions == 1 || (Penguin && !penguinHelper && CanDrawAfter(card))
                || rallies > 0 || (minions < 3 && minionGuard > 0),
            _ => false
        };
        return bonus ? CardCue.Gold : CardCue.Normal;
    }
}

internal sealed partial class RinKit
{
    // Count the segments the card offers, just as damage previews do.
    // Settlement still waits for the attack to actually reach its targets.
    private bool CompletesBatch(TeaCard card, bool low)
    {
        string id = card.D.Id;
        if (card.Type != CardType.Attack || pending == 0 && Cost(id, card.IsUpgraded) == 0)
            return false;
        int segments = id switch
        {
            "C01" or "U03" or "U04" or "R02" or "R05" or "M03" => 3,
            "C03" when heals > 0 || reserve >= 9 => 3,
            "C04" or "A01" => low ? 3 : 2,
            "C05" or "C08" or "U01" or "U08" or "U12" => 2,
            "C11" or "U07" when paid => 2,
            "C12" when HP < MaxHP => 2,
            "U06" or "R04" when low => 2,
            "U10" => reserve >= 2 ? 3 : 2,
            "U11" when heals > 0 => 2,
            "R06" => 1 + (paid ? 1 : 0) + (heals > 0 ? 1 : 0),
            _ => 1
        };
        return paidHits + segments >= 3;
    }

    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState is not { } state) return CardCue.Normal;
        string id = card.D.Id;
        // Pay precedes the low-health check, including on the attack that
        // crosses the threshold. Losing HP never counts as a heal.
        bool low = (HP - Cost(id, card.IsUpgraded)) * 2 <= MaxHP;
        bool wounded = HP < MaxHP;
        bool healed = heals > 0;
        switch (id)
        {
            case "U25" or "R13" when !state.DiscardPile.Cards.Any(c => c.Type == CardType.Attack):
                return id == "U25" && card.IsUpgraded ? CardCue.Normal : CardCue.Red;
            case "C14" when !CanDrawAfter(card):
            case "C15" when !wounded && !CanDrawAfter(card):
            case "U17" when !CanDrink(2) && !CanDrawAfter(card):
            case "R09" when !CanDrink(3) && !CanDrawAfter(card):
            case "U15" when !low && paid && !CanDrawAfter(card):
            case "U21" when !healed && reserve < 8 && !CanDrawAfter(card):
            case "R15" when !wounded:
            case "M02" when !wounded && !Me.CombatState!.Players.Any(p =>
                p != P && p.Creature.IsAlive && p.Creature.CurrentHp < p.Creature.MaxHp):
                return CardCue.Red;
        }

        bool bonus = id switch
        {
            "B04" or "U18" => paid && CanDrawAfter(card),
            "C02" or "C04" or "C07" or "C17" or "U02" or "U05" or "U06"
                or "U15" or "U16" or "U19" or "U20" or "R04" or "R05" or "R07"
                or "R12" or "R14" or "R15" or "A01" or "M01" => low,
            "C03" => healed || reserve >= 9,
            "C18" => (healed || reserve >= 8) && CanDrawAfter(card),
            "U21" => healed || reserve >= 8,
            "U04" or "U23" => healed,
            "C08" => healed && CanDrawAfter(card),
            "C11" or "C16" or "U01" or "U07" => paid,
            "C12" => wounded,
            "U10" => reserve >= 2,
            "U17" => CanDrink(2),
            "R09" => CanDrink(3),
            "R17" => !cellarRaised,
            "C14" => low && CanDrawAfter(card, 1),
            "U09" => low && CanDrawAfter(card),
            "U11" => low || healed,
            "U28" or "U32" or "R20" => low,
            "M05" => (low || healed) && Me.CombatState!.Players.Any(p => p.Creature.IsAlive && CanDraw(p,card)),
            "R01" => MaxHP - HP >= 4,
            "R03" => totalHealed > 0,
            "R06" or "R13" => paid || healed,
            "A02" => (paid && CanDrawAfter(card)) || (healed && landingRefunds < 2),
            _ => false
        };
        return bonus || CompletesBatch(card, low) ? CardCue.Gold : CardCue.Normal;
    }
}

internal sealed partial class AineKit
{
    bool HasFreezeTarget(TeaCard played)
    {
        if (P.PlayerCombatState is not { } state) return false;
        var hand = state.Hand.Cards;
        for (int i = 0; i < hand.Count; i++)
            if (hand[i] != played && !frozen.Contains(hand[i])) return true;
        return false;
    }

    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState is not { } state) return CardCue.Normal;
        var hand = state.Hand.Cards;
        if (hand.Count == 0 || !hand.Contains(card)) return CardCue.Normal;
        string id = card.D.Id;
        int index=hand[0]==card ? 0 : hand[^1]==card ? hand.Count-1 : 1;
        var (cold,hot)=Edges(id,index,hand.Count);
        bool middle=index>0 && index<hand.Count-1;
        bool both=contrast || (cold || coldPlays>0) && (hot || hotPlays>0);
        bool iced = frozen.Count > 0;
        int remaining = hand.Count - 1;
        switch (id)
        {
            case "T01" when remaining < 2 && !(card.IsUpgraded && CanDrawAfter(card)):
            case "C18" when !CanDrawAfter(card):
            case "U13" when !HasFreezeTarget(card) && !CanDrawAfter(card):
            case "U14" when !HasFreezeTarget(card):
            case "U16" when !cold && remaining < 2 && !CanDrawAfter(card):
            case "U18" or "R12" when !both && !CanDrawAfter(card):
            case "U20" or "U26" when remaining < 2 && !CanDrawAfter(card):
            case "R11" when !iced && !CanDrawAfter(card):
            case "R13" when !state.DiscardPile.Cards.Any(c => c.Type == CardType.Attack):
            case "R15" when !cold && !hot && !CanDrawAfter(card):
            case "R17" when remaining == 0:
            case "M03" when !both && !Me.CombatState!.Players.Any(p => p.Creature.IsAlive && CanDraw(p,card)):
            case "M05" when !Me.CombatState!.Players.Any(p => p != P && p.Creature.IsAlive):
                return CardCue.Red;
        }

        // Only cards with a printed effect can spend a hot attack bonus or
        // advance the two counts. Their positional triggers have no quota.
        if(cold || hot) return CardCue.Gold;
        bool bonus = id switch
        {
            "C04" or "U02" or "R01" or "R11" => iced,
            "C06" or "U01" or "U10" or "U18" or "U24" or "R06" or "R08" or "R12" or "R13" or "R14" or "M03" => both,
            "C09" or "R02" or "U17" => hotPlays > 0,
            "C16" => HasFreezeTarget(card) && CanDrawAfter(card),
            "C18" => middle && CanDrawAfter(card, card.IsUpgraded ? 3 : 2),
            "C19" => both && HasFreezeTarget(card),
            "U04" or "U07" or "R04" => kept.Contains(card),
            "U12" => Me.CombatState!.HittableEnemies.Any(e => e.Block > 0),
            "U14" => true,
            "U15" => kept.Length > 0,
            "R05" => iced,
            "R09" => HasFreezeTarget(card),
            _ => false
        };
        return bonus ? CardCue.Gold : CardCue.Normal;
    }
}
