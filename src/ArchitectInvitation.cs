using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace Tea;

// The Architect can replace the buttons after each dialogue line. Add the
// invitation only on the page with the native victory option.
[HarmonyPatch(typeof(EventModel),"SetEventState")]
internal static class ArchitectInvitation
{
    static bool CanOffer(TheArchitect host)
    {
        var manager=RunManager.Instance;
        return host.Owner is {} p && !host.IsFinished && manager.IsSingleplayerOrFakeMultiplayer &&
            !manager.IsCleaningUp && !manager.HasRunEnded && TeaRoute.Available(p) &&
            p.RunState is RunState {CurrentActIndex:2, CurrentRoom:EventRoom { CanonicalEvent:TheArchitect }} run &&
            manager.EventSynchronizer.Events.Contains(host) &&
            run.CurrentMapCoord==(run.Map.SecondBossMapPoint??run.Map.BossMapPoint).coord;
    }

    static void Prefix(EventModel __instance,ref IEnumerable<EventOption> __1)
    {
        if(__instance is not TheArchitect host || !CanOffer(host))return;
        var options=__1.ToList();
        string id=ModelDb.Act<TeaAct>().Id.Entry;
        string invite=id+".invite";
        if(options.FirstOrDefault(o=>o.TextKey=="PROCEED") is not {} end ||
            options.Any(o=>o.TextKey==invite))return;
        // Preserve the native button, callback and choice history. Its usual
        // title "继续" would be ambiguous when a second path is available.
        AccessTools.PropertySetter(typeof(EventOption),nameof(EventOption.Title))
            .Invoke(end,[new LocString("acts",id+".end.title")]);
        options.Add(new EventOption(host,()=>Accept(host),new LocString("acts",invite+".title"),
            new LocString("acts",invite+".description"),invite,[]).ThatWontSaveToChoiceHistory());
        __1=options;
    }

    static Task Accept(TheArchitect host)
    {
        // EventRoom.Exit awaits every pending option callback, including ours.
        // Finish this callback before requesting the room change.
        TaskHelper.RunSafely(EnterAfterChoice(host));
        return Task.CompletedTask;
    }

    static async Task EnterAfterChoice(TheArchitect host)
    {
        await Task.Yield();
        if(!CanOffer(host))return;
        var manager=RunManager.Instance;
        var session=manager.EventSynchronizer;
        var run=(RunState)host.Owner!.RunState;
        TeaRoute.Join(host.Owner);
        // Mark the event finished without spawning a second proceed button.
        // EventRoom.Exit performs the regular cleanup.
        AccessTools.PropertySetter(typeof(EventModel),nameof(EventModel.IsFinished)).Invoke(host,[true]);
        manager.WinTime=0; // The third act's final boss stopped the run clock.
        await manager.EnterNextAct();
        // The next native checkpoint would be the first camp. Save the choice
        // even when the player exits while looking at the new map.
        if(manager.ShouldSave && !manager.HasRunEnded && manager.EventSynchronizer==session &&
            run.Act is TeaAct && run.CurrentRoom is MapRoom && run.CurrentMapCoord==null)
            await SaveManager.Instance.SaveRun(null);
    }
}

// The native event handles a missing character dialogue when building options,
// but dereferences Dialogue.EndAttackers on victory. Supply the fallback here,
// after the dialogue UI is done, for both the original ending and the epilogue.
[HarmonyPatch(typeof(TheArchitect),"WinRun")]
internal static class ArchitectEnding
{
    static void Prefix(TheArchitect __instance,ref AncientDialogue? ____dialogue)
    {
        if(__instance.Owner?.Character is TeaHero)
            ____dialogue??=new AncientDialogue(""){EndAttackers=ArchitectAttackers.Architect};
    }
}
