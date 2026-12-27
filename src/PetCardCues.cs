using MegaCrit.Sts2.Core.Hooks;

namespace Tea;

internal sealed partial class NanoKit
{
    // Attack → skill and skill → attack both qualify. In particular,
    // 交换位置 is a skill and its alternation hit uses the NEW rear bat.
    bool DuetBonus(TeaCard card)
    {
        if (!Pair || !AlternatesWith(card.Type)) return false;
        return chain == 0 || (chain == 1 && (practice > 0 && CanDrawAfter(card) || melody > 0 && Math.Min(front,rear) < limit))
            || (duets < 2 && (pedal > 0 || piano > 0)) || (duets == 0 && tune > 0);
    }

    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState is not { } state) return CardCue.Normal;
        string id=card.D.Id;
        bool up=card.IsUpgraded;
        bool bat=front>0, canHeal=front<limit || rear<limit;
        var draw=state.DrawPile.Cards;
        var discard=state.DiscardPile.Cards;
        var hand=state.Hand.Cards;

        // Can() already covers the cards which cannot be played at all.
        // Thread can bring back a bat even when both positions are empty.
        bool empty=id switch
        {
            "U08" => !bat,
            "U14" or "U19" or "R10" => !canHeal,
            "U17" => !(Gone && canHeal) && !CanDrawAfter(card),
            "U21" => draw.Count==0,
            "U22" => !HasPreviousBonus(id) && !hand.Any(c=>c!=card && !c.ShouldRetainThisTurn),
            "C19" or "U25" or "R16" => !CanDrawAfter(card) && hand.Count<=1,
            "R09" => Pair,
            "R12" => !up && Hook.ModifyXValue(Me.CombatState!,card,Energy)<=0,
            "R13" => !draw.Any(c=>c.Type is CardType.Attack or CardType.Skill),
            "R15" => !discard.Any(c=>!c.EnergyCost.CostsX && c.Type is (CardType.Attack or CardType.Skill)),
            "R18" => limit==17 && !canHeal,
            "M01" => !Pair && !CanDrawAfter(card) && !Friends.Any(f=>CanDraw(f.Player!,card)),
            "M03" => Friends.Length==0,
            _ => false
        };
        if (empty) return CardCue.Red;

        bool bonus=id switch
        {
            "T01" => EnhancedStarter || wings>0 && swaps<2 ||
                standTurn!=TurnNo && rear<limit && P.GetRelic<BatMusicStand>()!=null,
            "B03" or "C07" or "C16" or "U19" or "R10" or "R18" => !Pair,
            "B04" => Pair || bat && (doubleBat || echo>0),
            "C01" or "C05" or "C08" or "C17" or "U01" or "U13" or "U18" or "R02" or "M01" => Pair,
            "C02" or "U20" => Gone,
            "C03" => bat && HasPreviousBonus(id),
            "C04" => canHeal && Me.CombatState?.HittableEnemies.Any(e=>card.DynamicVars.Damage.PreviewValue>e.Block)==true,
            "C06" or "C13" or "R01" or "R14" => bat,
            "C09" => HasPreviousBonus(id) && (bat || CanDrawAfter(card)),
            "C14" or "R03" or "R04" or "R09" or "R17" or "M02" => true,
            "C15" => HasPreviousBonus(id) && CanDrawAfter(card),
            "C18" or "U17" => Gone && canHeal,
            "C20" => swaps==0,
            "U02" => bat && !Pair,
            "U03" => front >= (up ? 4 : 6),
            "U04" => Gone || bat,
            "U05" => Pair || bat && (HasPreviousBonus(id) || doubleBat || echo>0),
            "U06" => chain>0,
            "U07" or "R07" => Gone || Pair,
            "U08" => doubleBat || echo>0 || canHeal && Me.CombatState?.HittableEnemies.Any(e=>
                e.IsPrimaryEnemy && e.CurrentHp+e.Block<=(up ? 14 : 10))==true,
            "U10" => Pair || bat && front<limit && Me.CombatState?.HittableEnemies.Any(e=>
                e.CurrentHp>=2 && card.DynamicVars.Damage.PreviewValue>=e.Block+2)==true,
            "U11" => HasPreviousBonus(id) && discard.Any(c=>c.Type==CardType.Skill),
            "U12" => Me.CombatState?.HittableEnemies.Any(e=>e.Block>0)==true,
            // With one bat, Thread can recall the second before equalization.
            "U14" => bat,
            "U16" => (front<=4 || Pair && rear<=4) && CanDrawAfter(card),
            "U22" => HasPreviousBonus(id),
            "R06" => chain>0 || HasPreviousBonus(id),
            "U24" => !attacked,
            "U28" or "R22" => Pair && duets<2,
            "U32" => !Gone && Math.Max(front,rear)>=6,
            "U34" => rear>=6,
            "R05" => departed>0,
            "R11" => Math.Max(front,rear)>=6,
            "R12" or "A01" => !Pair || doubleBat || echo>0,
            "R13" => hand.Count<CardPile.MaxCardsInHand && draw.Any(c=>c.Type==CardType.Skill)
                && draw.Any(c=>c.Type==CardType.Attack),
            "R15" => Gone,
            "R19" => Pair && duets==0,
            "R23" => Gone && Pair,
            "R24" => Pair && swaps<2,
            "M04" => Pair && Friends.Length>0,
            "M05" => Gone || !Pair,
            _ => false
        };
        return bonus || DuetBonus(card) || Cheaper(card) ? CardCue.Gold : CardCue.Normal;
    }
}

internal sealed partial class UruKit
{
    // Summon evokes the leftmost pet only when crossing capacity. Account
    // for effects which open new slots before adding one or more pets.
    bool SummonBonus(int count,int capacity) =>
        line.Count+count>capacity || (called==0 && firstCall>0);

    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState==null) return CardCue.Normal;
        string id=card.D.Id;
        bool up=card.IsUpgraded, pet=line.Count>0;
        bool empty=id switch
        {
            "C02" or "U14" or "R09" or "R12" => !pet,
            "U21" or "R15" => Strong==null,
            "U13" => line.Count<2 && !CanDrawAfter(card),
            "U22" => !up && line.Count<2 && (rehearsalDraws>=2 || !CanDrawAfter(card)),
            "R11" => !pet && !CanDrawAfter(card),
            "R17" => last==null && (!up || !CanDrawAfter(card)),
            "M05" => Friends.Length==0,
            _ => false
        };
        if (empty) return CardCue.Red;

        bool bonus=id switch
        {
            "B03" or "C01" or "C14" or "C19" or "U09" or "R07" or "M02" => SummonBonus(1,slots),
            "C07" or "C15" => initialCharge>0 || SummonBonus(1,slots),
            "C09" or "U19" => SummonBonus(2,slots),
            "R10" => SummonBonus(up ? 4 : 3,slots),
            "R13" => initialCharge>0 || SummonBonus(1,Math.Min(6,slots+2)),
            "R16" => initialCharge>0 || SummonBonus(up ? 3 : 2,slots),
            "A01" => SummonBonus(2,6),
            "B04" => line.Any(p=>p.Kind is Red or Green),
            "C06" or "C10" or "C12" or "C16" or "U01" or "U02" or "U04" or "U07"
                or "U25" or "U29" or "R01" or "R03" or "R04" or "R11" or "R19" or "M01" => pet,
            "C02" or "C13" or "U14" or "U18" or "U21" or "R09" or "R12" or "R15" or "R17" or "M03" => true,
            "C03" or "U12" => Full,
            "R25" => Full && line.Any(Attacks),
            "C04" => Diversity>=2 && peekDraws<2 && CanDrawAfter(card),
            "C17" => evoked>0 || SummonBonus(1,slots),
            "C05" or "U03" or "U26" => evoked>0,
            "C08" or "C18" or "U08" or "U17" or "U20" or "U34" or "R02" or "R08" => Strong!=null,
            "C11" => !Full,
            "C20" or "U13" => line.Count>=2,
            "U05" => pet || initialCharge>0 || called==0 && firstCall>0,
            "U06" or "U24" => Guards>0,
            "U10" => called>0,
            "U11" => Strong?.Strength>=5 && CanDrawAfter(card),
            "U15" => slots<6 || SummonBonus(1,6),
            "U16" => pet && CanDrawAfter(card),
            "U22" => rehearsalDraws<2 && CanDrawAfter(card) || line.Count>=2 && Right?.Kind==Green,
            "U23" => pet,
            "R05" => evoked>=2,
            "R06" => totalEvoked>0,
            "R14" => line.Any(p=>p.Kind==Red),
            "M04" => pet && Friends.Any(f=>CanDraw(f.Player!,card)),
            _ => false
        };
        return bonus ? CardCue.Gold : CardCue.Normal;
    }
}
