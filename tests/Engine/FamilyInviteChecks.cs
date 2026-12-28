using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using Tea;

public static partial class Probe
{
    static async Task CheckFamilyInvite(IReadOnlyList<TeaHero> heroes)
    {
        // Use a vanilla local character with a multi-line Architect dialogue
        // and a remote TeaParty character with no native dialogue.
        var party=await StartFamily(ModelDb.Character<Ironclad>(),heroes.Single(h=>h.Info.Key=="Uru"));
        var manager=RunManager.Instance;
        var run=(RunState)party[0].RunState;
        // Avoid Test Subject's delayed revivals in this one-hit victory check.
        run.Acts[2].SetBossEncounter(ModelDb.Encounter<QueenBoss>());
        await manager.EnterAct(2,false);
        Check(!ModelDb.Event<TheArchitect>().IsShared,"shared outside the final event");
        await ArchitectChecks.Defeat(party[0],run.Map.BossMapPoint);
        foreach(var player in party)player.Creature.SetCurrentHpInternal(player.Creature.MaxHp-12);
        var local=await ArchitectChecks.Visit(run,2);
        var sync=manager.EventSynchronizer;
        var copies=sync.Events.ToArray();
        Check(sync.IsShared && copies.Length==2 && copies.All(e=>
            e is TheArchitect && e.IsShared && e.CurrentOptions.Count==2 &&
            e.CurrentOptions[0].TextKey=="PROCEED" &&
            e.CurrentOptions[1].Title.GetFormattedText()=="参加茶会"),"party invitation page mismatch");
        NEventRoom.Instance!.OptionButtonClicked(local.CurrentOptions[1],1);
        await Delay(.7);
        Check(sync.GetPlayerVote(party[0])==1 && sync.GetPlayerVote(party[1])==null &&
            !local.IsFinished && run.Acts.Count==3 && !manager.HasRunEnded,"invitation accepted before all votes");
        // NetSingleplayerGameService has no remote peer. Deliver its vote
        // through the native host's vote handler, then let the event resolve.
        AccessTools.Method(sync.GetType(),"PlayerVotedForSharedOptionIndex").Invoke(sync,[party[1],1u,0u]);
        await ArchitectChecks.Until(()=>run.Act is TeaAct && run.CurrentRoom is MapRoom,"team did not enter act four");
        Check(run.Acts.Count==4 && run.CurrentActIndex==3 && manager.WinTime==0 &&
            !manager.HasRunEnded && copies.All(e=>e.IsFinished),"shared choice applied incorrectly");
        Check(party.All(p=>p.Creature.CurrentHp==p.Creature.MaxHp),"party inter-act healing");
        Check(!ModelDb.Event<TheArchitect>().IsShared,"shared flag persisted after act change");
        GD.Print("TEATEST family-invite advancing through act four");
        await Delay(.9);
        await ArchitectChecks.Defeat(party[0],run.Map.BossMapPoint);
        GD.Print("TEATEST family-invite Paryi defeated");
        await manager.EnterNextAct();
        Check(run.CurrentRoom is EventRoom {CanonicalEvent:TheArchitect},"missing architect after Paryi");
        var final=(TheArchitect)((EventRoom)run.CurrentRoom!).LocalMutableEvent;
        Check(!final.IsShared && !manager.EventSynchronizer.IsShared,"second shared invitation");
        for(int i=0;i<7 && !manager.HasRunEnded;i++)
        {
            await ArchitectChecks.Until(()=>final.CurrentOptions.Count==1 && NEventRoom.Instance!.Layout!.OptionButtons.Count()==1,"expected one dialogue option");
            await Delay(1.2);
            var button=final.CurrentOptions.Single();
            GD.Print("TEATEST final dialogue "+button.TextKey);
            NEventRoom.Instance!.OptionButtonClicked(button,0);
            if(button.TextKey=="PROCEED")break;
            await ArchitectChecks.Until(()=>final.CurrentOptions.SingleOrDefault()!=button,"dialogue blocked");
        }
        await ArchitectChecks.Until(()=>manager.HasRunEnded && final.IsFinished,"native ending did not complete");
        Check(run.Acts.Count==4 && run.CurrentRoom?.IsVictoryRoom==true,"wrong ending");
        GD.Print("TEATEST PASS family-invite act 4 complete, native ending");
        Tree.Quit();
    }
}
