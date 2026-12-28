// Controlled, fresh-combat fixtures. Nothing from this file is linked into
// TeaParty.dll. No fixtures use the campaign result file or participate in rates.
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using Tea;

internal sealed partial class Campaign
{
    public static async Task CardChecks(TeaHero character)
    {
        SaveManager.Instance.SetFtuesEnabled(false);
        TestMode.IsOn=true;
        Engine.MaxFps=450;
        string key=character.Info.Key;
        var cards=character.CardPool.AllCards.OfType<TeaCard>().Where(c=>c.D.Id[0]!='M')
            .OrderBy(c=>c.D.Id,StringComparer.Ordinal).ToDictionary(c=>c.D.Id);
        var targets=cards.Values.Cast<CardModel>().ToList();
        if(key=="Nano")
        {
            targets.AddRange(ModelDb.CardPool<ColorlessCardPool>().AllCards.OfType<NeutralTeaCard>());
            // The two event rewards deliberately are not in the random pool.
            targets.Add(ModelDb.Card<TeaEarlyCall>());
            targets.Add(ModelDb.Card<TeaEighthSlice>());
        }
        if(targets.Select(c=>c.Id).Distinct().Count()!=targets.Count)throw new Exception("duplicate fixture");
        int count=0;
        foreach(var card in targets)
        foreach(bool upgraded in new[]{false,true})
        {
            string label=card.Id.Entry+(upgraded?"+":"");
            GD.Print("TEACARD "+label);
            Current=new(character,routes.Keys.First(k=>k.Item1==key).Item2,"CARDTEST");
            using var selector=CardSelectorStack.SetTestSelector(Current);
            try
            {
                await Current.CardCombat(card,upgraded,cards);
                count++;
            }
            catch(Exception problem) {throw new Exception("Card fixture "+label+" "+problem.Message,problem);}
            finally
            {
                RM.CleanUp(false);
                Current=null;
            }
        }
        if(count!=2*(key switch {"Nano"=>94,"Rin"=>91,"Komori"=>90,"Aine"=>87,_=>86}))throw new Exception("coverage "+count);
        GD.Print($"TEATEST PASS cards {key} {count}");
    }
    async Task CardCombat(CardModel subject,bool upgraded,Dictionary<string,TeaCard> cards)
    {
        RM.SetUpTest(run,new NetSingleplayerGameService());
        RM.GenerateRooms();
        await RM.FinalizeStartingRelics();
        RM.Launch();
        await RM.EnterAct(0,false);
        await RM.EnterRoomDebug(RoomType.Elite,model:ModelDb.Encounter<TeaGate>().ToMutable(),showTransition:false);
        await Wait(()=>p.PlayerCombatState?.Phase==PlayerTurnPhase.Play && !CM.PlayerActionsDisabled,"fixture opening");
        var state=p.PlayerCombatState!;
        var combat=self.CombatState!;
        if(subject is not RinR27)self.SetCurrentHpInternal(upgraded?self.MaxHp/2:self.MaxHp-4);
        await PlayerCmd.SetGold(upgraded?244:99,p);
        await PlayerCmd.GainEnergy(5,p);
        async Task Issue(CardModel model,bool upgrade=false,int target=0)
        {
            var c=combat.CreateCard(model,p);
            if(upgrade)CardCmd.Upgrade(c);
            if(state.Hand.Cards.Count>=10)throw new Exception("fixture hand full");
            await CardPileCmd.AddGeneratedCardToCombat(c,PileType.Hand,p);
            var colors=(c.ShouldGlowGold,c.ShouldGlowRed);
            if(colors==(true,true) || colors!=(c.ShouldGlowGold,c.ShouldGlowRed))
                throw new Exception("unstable or conflicting hand cues "+c.Id);
            var aim=c.TargetType==TargetType.AnyEnemy?combat.HittableEnemies.ElementAt(target):null;
            if(!c.CanPlay(out var reason,out var preventer) || !c.TryManualPlay(aim))
                throw new Exception("refused "+model.Id+" "+reason+" "+preventer);
            await RM.ActionExecutor.FinishedExecutingActions();
            if(!CM.History.CardPlaysFinished.Any(entry=>entry.CardPlay.Card==c))
                throw new Exception("no resolution recorded "+model.Id);
        }
        var id=(subject as TeaCard)?.D.Id;
        if(Info.Key=="Nano" && id=="R15")await Issue(cards["C14"]);
        if(Info.Key=="Nano" && id=="R17")
        {
            await Issue(cards["B01"]);await Issue(cards["B02"]);await Issue(cards["B01"]);
        }
        if(Info.Key=="Uru" && id is "U18" or "R17")await Issue(cards["C13"]);
        if(Info.Key=="Shiori")
        {
            await Issue(cards["C13"],true);
            if(id is "U14" or "U17" or "U18" or "R14")await Issue(cards["U13"]);
        }
        if(subject is RinU38)
        {
            await Issue(subject,upgraded);
            if(self.GetPowerAmount<StrengthPower>()!=2)
                throw new Exception("missing strength on six wine");
            // Test both loss of the last stack and an enemy cancelling the
            // bonus before the player drinks. The latter must expose -2.
            if(upgraded)
                await PowerCmd.Apply<StrengthPower>(new BlockingPlayerChoiceContext(),self,-2,
                    combat.HittableEnemies.First(),null);
            await Issue(cards["U22"]);
            await Issue(cards["U36"]);
            if(self.GetPowerAmount<StrengthPower>()!=(upgraded?-2:0) || self.GetPowerAmount<ArtifactPower>()!=1)
                throw new Exception("drinking changed the enemy debuff or consumed Artifact");
            await Issue(cards["R17"]);
            if(self.GetPowerAmount<StrengthPower>()!=(upgraded?0:2))
                throw new Exception("refilling lost the original Strength offset");
        }
        else if(subject is RinR27)
        {
            // An external heal and two card heals at full HP count once each.
            // 满场欢呼 still scales only with actual HP restored.
            await CreatureCmd.Heal(self,5);
            await Issue(cards["U36"]);
            await Issue(cards["R26"]);
            var foe=combat.HittableEnemies.First();
            int before=foe.CurrentHp;
            await Issue(cards["R03"]);
            if(self.CurrentHp!=self.MaxHp || before-foe.CurrentHp!=12)
                throw new Exception("overhealing increased the amount healed");
            before=foe.CurrentHp;
            await Issue(subject,upgraded);
            if(before-foe.CurrentHp!=4*(upgraded?5:4))
                throw new Exception($"full-health volley dealt {before-foe.CurrentHp} instead of four hits");
        }
        else await Issue(subject,upgraded,id=="U18" && Info.Key=="Shiori"?1:0);
        if(CM.IsInProgress)
        {
            PlayerCmd.EndTurn(p,false);
            await RM.ActionExecutor.FinishedExecutingActions();
            await Wait(()=>!CM.IsInProgress || self.IsDead ||
                combat.RoundNumber>1 && state.Phase==PlayerTurnPhase.Play && !CM.PlayerActionsDisabled,"fixture next turn");
        }
        if(self.IsDead)throw new Exception("unexpected death during fixture");
        if(CM.IsInProgress)
        {
            await CreatureCmd.Kill(combat.HittableEnemies.ToArray(),true);
            await CM.CheckWinCondition();
            await Wait(()=>!CM.IsInProgress,"fixture victory");
        }
    }
}
