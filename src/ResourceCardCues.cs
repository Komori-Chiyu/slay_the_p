namespace Tea;

internal sealed partial class OtoKit
{
    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState is not { } state) return CardCue.Normal;
        string id=card.D.Id;
        bool up=card.IsUpgraded;
        var draw=state.DrawPile.Cards;
        var discard=state.DiscardPile.Cards;
        bool CanBuy(int price) => Gold>=price && Me.CombatState?.HittableEnemies.Any()==true;
        bool Survivor() => Me.CombatState!.HittableEnemies
            .Any(e=>e.CurrentHp+e.Block>card.DynamicVars.Damage.PreviewValue);
        bool CanBuyFollowUp(int price) => Gold>=price && Survivor();
        // Buying block or a draw only requires combat to continue. The
        // original target need not survive if another enemy remains.
        bool CanBuyAfterHit(int price) => Gold>=price && (Me.CombatState!.HittableEnemies.Skip(1).Any() || Survivor());
        // 出爪时机 draws before retrieving. A reshuffle empties the
        // discard pile, and a full hand leaves nowhere to put the claw.
        bool CanRetrieveClaw()
        {
            int count=CanDrawAfter(card)?(up?3:2):0;
            int occupied=state.Hand.Cards.Count-(state.Hand.Cards.Contains(card)?1:0);
            return occupied+count<CardPile.MaxCardsInHand && draw.Count>=count &&
                discard.Any(c=>Key(c)=="C03");
        }

        // Some powers snapshot their rate on play. If that rate is zero,
        // lighting another scale later cannot rescue this copy.
        bool empty=id switch
        {
            "U27" or "U34" or "R19" or "R22" => scales==0,
            "U30" => scales<4,
            "R12" => scales<2,
            "R25" => scales<3,
            "U15" => !discard.Any(IsZeroAttack),
            "R15" => discard.Count==0,
            "C18" => !CanDrawAfter(card),
            "U19" => !CanDrawAfter(card) && !CanRetrieveClaw(),
            "U13" => !CanDrawAfter(card) && !CanBuy(8),
            "U24" => scales<3 && !CanDrawAfter(card),
            "U25" => !CanDrawAfter(card) && !state.Hand.Cards.Any(c=>c!=card),
            "R16" => scales<2 && !CanDrawAfter(card),
            "R17" => deals<2 && !CanDrawAfter(card),
            "M02" => groupOrders>=2 || (!CanDrawAfter(card) && !Friends.Any(f=>CanDraw(f.Player!,card))),
            "M05" => Friends.Length==0,
            _ => false
        };
        if (empty) return CardCue.Red;

        bool bonus=id switch
        {
            "B03" or "A01" => scales>0 || CanBuyAfterHit(4),
            "C01" or "C06" or "U01" or "R16" or "A02" => scales>=2,
            "C05" or "U24" => scales>=3,
            "C04" or "C13" or "U16" or "R09" or "M01" => scales>0,
            "C03" => clawBonus>0 || (!clawPlayed && fund>0),
            "C07" or "C17" or "U06" or "R24" or "M03" => zeroAttacks>0,
            "C09" or "U04" => deals>0,
            "C18" => (scales>=3 || deals>0) && CanDrawAfter(card,up?3:2),
            "U02" => scales>=2 && discard.Any(IsZeroAttack) && Survivor(),
            "U07" => deals==0,
            "U09" => zeroAttacks>=2,
            "U12" => Me.CombatState?.HittableEnemies.Any(e=>e.Block>0)==true,
            "U14" => scales>=2 && draw.Any(IsZeroAttack),
            "U19" => CanRetrieveClaw(),
            "U20" => discard.Any(IsZeroAttack),
            "R04" => discard.Any(IsZeroAttack) && Survivor(),
            "U21" => deals>0 && CanDrawAfter(card),
            "U26" => HP<MaxHP,
            "U27" or "R25" => deals==0,
            "U15" or "U30" or "U34" or "R12" or "R19" or "R22" => true,
            "R01" => scales>0 || zeroAttacks>0,
            "R06" => totalDeals>=2,
            "R07" => scales>0 || zeroAttacks>=2,
            "R13" => zeroAttacks>0 && HP<MaxHP,
            "R17" => deals>=2,

            // A purchase is still optional. Never issue Buy or reserve gold here.
            "C08" or "U08" => CanBuyFollowUp(4),
            "C14" => CanBuy(4) && CanDrawAfter(card),
            "C19" or "U17" => CanBuy(4),
            "U03" => CanBuyAfterHit(4) && CanDrawAfter(card),
            "U05" => scales>0 && CanBuyFollowUp(4),
            "U22" => scales>0 && CanBuy(4),
            "C02" or "C10" or "U10" or "R08" => CanBuyFollowUp(8),
            "U13" or "R14" or "R15" => CanBuy(8),
            "U18" => CanBuy(8) && CanDrawAfter(card) && state.Hand.Cards.Count<CardPile.MaxCardsInHand,
            "R05" => scales>=2 && CanBuyFollowUp(8),
            "R02" or "R03" => CanBuyFollowUp(12),
            "R11" => CanBuy(12),
            "M02" => CanBuy(4) && (CanDrawAfter(card,1) || Friends.Any(f=>CanDraw(f.Player!,card,1))),
            "M04" => Friends.Length>0 && CanBuyFollowUp(8),
            _ => false
        };
        return bonus ? CardCue.Gold : CardCue.Normal;
    }
}

internal sealed partial class ShioriKit
{
    internal override CardCue Cue(TeaCard card)
    {
        if (P.PlayerCombatState is not { } state) return CardCue.Normal;
        string id=card.D.Id;
        bool up=card.IsUpgraded;
        // 温柔一击 cannot put a lethal target to sleep.
        if (CanTriggerPayment(id,up) && (id!="U10" || Enemies.Any(e=>CanSleep(e) &&
            e.CurrentHp+e.Block>card.DynamicVars.Damage.PreviewValue))) return CardCue.Gold;

        bool overflowReward=(breeze>0 && overflow==0) || (rain>0 && overflow<3);
        bool canGain=sleepy<12 || overflowReward;
        bool CanKeep() => state.Hand.Cards.Any(c=>c!=card && !c.ShouldRetainThisTurn);
        bool empty=id switch
        {
            "C13" => !canGain,
            "C16" or "U13" => CanDrowse && !CanDrawAfter(card),
            "C18" => !canGain && !CanDrawAfter(card),
            "U15" => !canGain && !CanKeep() && !(up && bookmarkDraws<2 && CanDrawAfter(card)),
            "U19" => !canGain && (countingDraws>=2 || !CanDrawAfter(card)),
            "U21" => !CanDrawAfter(card) && !state.Hand.Cards.Any(c=>c!=card),
            "U24" => !state.DiscardPile.Cards.Any(c=>Key(c) is "B03" or "B04"),
            // 立体声 can overflow. 天使麦克风 only fills to the cap.
            "R10" => (sleepy==0 || !canGain) && !(up && CanDrawAfter(card)),
            "R12" => sleepy==12,
            "R14" => lastSpent<=sleepy && !CanDrawAfter(card),
            "R16" => state.DrawPile.Cards.Count==0,
            "M02" => !Sleeping && !Friends.Any(f=>CanDraw(f.Player!,card)),
            "M04" => Friends.Length==0,
            "M05" => CanDrowse && !Friends.Any(f=>CanDraw(f.Player!,card)),
            _ => false
        };
        if (empty) return CardCue.Red;

        // Targeted cards light up when at least one hittable enemy qualifies.
        // Eligibility-only cards have already passed Can() at the shared entry.
        bool bonus=id switch
        {
            "C01" or "C04" or "C05" or "U03" or "U05" or "R05" or "R13" or "R19" or "M02" => Sleeping,
            "C03" or "R15" or "R18" or "M03" => sleepy>0,
            "C07" => spent>0 && CanDrawAfter(card),
            "C08" => Sleeping && canGain,
            "C09" or "U04" => sleepy>=8,
            "C10" or "C14" => CanSpend && CanDrawAfter(card),
            "C15" or "U25" or "R07" => spent>0 && canGain,
            "C17" or "U27" => sleepy>=2,
            "C19" => !CanSpend,
            "C20" => Sleeping && CanDrawAfter(card),
            "U02" => lastSpent>0,
            "U06" => sleepy>=10,
            "U08" => (sleepy==12 || Sleeping) && CanDrawAfter(card),
            "U09" => sleepy+(up?4:2)>12,
            "U11" => Enemies.Any(e=>Asleep(e) && e.CurrentHp+e.Block>card.DynamicVars.Damage.PreviewValue),
            "U12" => CanSpend || spent>0,
            "U14" or "U17" or "U23" or "U24" or "R14" => true,
            "U15" => up && bookmarkDraws<2 && CanDrawAfter(card),
            "U16" => sleepy+(up?7:5)>12,
            "U19" => sleepy>=8 && countingDraws<2 && CanDrawAfter(card,1),
            "U26" => sleepy==12 && CanKeep(),
            "U32" => sleepy+TurnGain+extra>=8,
            "U33" => Sleeping && canGain,
            "R02" => sleepy==12 && Enemies.Any(e=>e.CurrentHp+e.Block>card.DynamicVars.Damage.PreviewValue),
            "R22" => sleepy==12,
            "R03" => Sleeping && sleepy<12,
            "R06" => CanSpend,
            "R08" => totalSpent>0,
            "M01" => sleepy>=3,
            _ => false
        };
        if (!bonus && overflowReward)
        {
            int gain=id switch
            {
                "C02" or "U15" or "U20" or "R13" => 2,
                "C12" => 3,
                "C13" => up?5:3,
                "C18" => up?3:1,
                "U19" => 4,
                "R10" => sleepy,
                _ => 0
            };
            bonus=sleepy+gain>12;
        }
        return bonus ? CardCue.Gold : CardCue.Normal;
    }
}
