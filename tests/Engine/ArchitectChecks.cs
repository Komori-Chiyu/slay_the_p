using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using Tea;

internal static class ArchitectChecks
{
    static SceneTree Tree=>(SceneTree)Engine.GetMainLoop();
    static async Task Delay(double seconds)=>await Tree.ToSignal(Tree.CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("architect: "+reason);
    }
    internal static async Task Until(Func<bool> ready,string reason)
    {
        for(int i=0;i<150 && !ready();i++)await Delay(.1);
        Check(ready(),reason);
    }

    // Force lethal only after the real encounter is live. The engine must
    // still record victory, mark the room complete and stop its own clock.
    internal static async Task Defeat(Player p,MapPoint point)
    {
        await RunManager.Instance.EnterMapCoord(point.coord);
        var room=(CombatRoom)p.RunState.CurrentRoom!;
        var cm=CombatManager.Instance;
        await Until(()=>cm.IsInProgress && p.PlayerCombatState?.Phase==PlayerTurnPhase.Play,"boss did not start");
        GD.Print("TEATEST architect boss "+room.Encounter.Id);
        await CreatureCmd.Kill(p.Creature.CombatState!.HittableEnemies.ToArray(),true);
        await cm.CheckWinCondition();
        await Until(()=>!cm.IsInProgress && room.IsPreFinished,"boss did not finish");
        await Delay(.8);
    }

    internal static async Task<TheArchitect> Visit(RunState run,int expected)
    {
        await RunManager.Instance.EnterNextAct();
        Check(run.CurrentRoom is EventRoom {CanonicalEvent:TheArchitect},"wrong victory room");
        var host=(TheArchitect)((EventRoom)run.CurrentRoom!).LocalMutableEvent;
        await Until(()=>host.CurrentOptions.Count==expected &&
            NEventRoom.Instance?.Layout?.OptionButtons.Count()==expected,"wrong number of options");
        Check(host.CurrentOptions[0].TextKey=="PROCEED" && !host.IsFinished,"missing native ending");
        await Delay(.8);
        return host;
    }

    public static async Task Run(Player p,bool decline,Func<string,Task> capture)
    {
        var manager=RunManager.Instance;
        var run=(RunState)p.RunState;
        await manager.EnterAct(2,false);
        var original=run.Acts.Select(a=>(a.BossEncounter.Id,a.SecondBossEncounter?.Id)).ToArray();
        Check(original.Length==3,"joined before invitation");
        if(run.AscensionLevel==10)Check(run.Map.SecondBossMapPoint!=null,"missing second boss");
        await Defeat(p,run.Map.BossMapPoint);
        if(run.Map.SecondBossMapPoint is {} second)
        {
            Check(run.Acts.Count==3 && manager.WinTime==0,"early ending at first boss");
            await Defeat(p,second);
        }
        Check(manager.WinTime>0,"clock not stopped by last boss");
        var host=await Visit(run,2);
        Check(run.Acts.Count==3 && !manager.HasRunEnded,"choice committed before click");
        var invite=host.CurrentOptions[1];
        Check(host.CurrentOptions[0].Title.GetFormattedText()=="结束旅程" &&
            invite.Title.GetFormattedText()=="参加茶会" && invite.Description.GetFormattedText().Contains("太阳神帕里"),
            "wrong option labels");
        await capture("architect");
        if(!decline)
        {
            // Enable the private test profile only around the transition.
            // No test data is uploaded by the final victory handler.
            var saveSwitch=AccessTools.PropertySetter(typeof(RunManager),nameof(RunManager.ShouldSave));
            saveSwitch.Invoke(manager,[true]);
            NEventRoom.Instance!.OptionButtonClicked(invite,1);
            await Until(()=>run.Act is TeaAct && run.CurrentRoom is MapRoom,"fourth act did not load");
            var saves=SaveManager.Instance;
            await Until(()=>saves.HasRunSave && saves.CurrentRunSaveTask==null,"no map checkpoint");
            saveSwitch.Invoke(manager,[false]);
            var read=saves.LoadRunSave();
            Check(read.Success && read.SaveData is {CurrentActIndex:3,WinTime:0} &&
                read.SaveData.VisitedMapCoords.Count==0,"checkpoint did not resume at act four map");
            var restored=RunState.FromSerializable(read.SaveData!);
            Check(restored.Act is TeaAct && restored.Act.BossEncounter is TeaFinale &&
                restored.Acts.Take(3).Select(a=>(a.BossEncounter.Id,a.SecondBossEncounter?.Id)).SequenceEqual(original),
                "original boss order changed on disk");
            Check(host.IsFinished && !manager.HasRunEnded && manager.WinTime==0,"premature victory");
            await invite.Chosen();
            Check(run.Acts.Count==4 && run.CurrentActIndex==3,"duplicate invitation");
            GD.Print("TEATEST architect map checkpoint restored");
            await Defeat(p,run.Map.BossMapPoint);
            host=await Visit(run,1);
        }
        Check(manager.WinTime>0 && !manager.HasRunEnded,"invalid state before victory");
        NEventRoom.Instance!.OptionButtonClicked(host.CurrentOptions[0],0);
        await Until(()=>host.IsFinished && manager.HasRunEnded,"native ending did not complete");
        Check(run.Acts.Count==(decline?3:4) && run.CurrentRoom?.IsVictoryRoom==true,"wrong ending");
        GD.Print($"TEATEST PASS architect acts={run.Acts.Count} ascension={run.AscensionLevel}");
        Tree.Quit();
    }
}
