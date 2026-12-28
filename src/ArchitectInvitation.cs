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

// Shared events have a single page index for the entire team. The native
// synchronizer reads the canonical model (no owner), while the buttons read
// each player's copy. Keep both in agreement until this room is left.
[HarmonyPatch(typeof(EventModel),nameof(EventModel.IsShared),MethodType.Getter)]
internal static class ArchitectVote
{
    internal static bool AtLastBoss(IRunState? state) =>
        state is RunState {CurrentActIndex:2, CurrentRoom:EventRoom {CanonicalEvent:TheArchitect}} run &&
        run.CurrentMapCoord==(run.Map.SecondBossMapPoint??run.Map.BossMapPoint).coord;

    static void Postfix(EventModel __instance,ref bool __result)
    {
        if(__instance is not TheArchitect)return;
        // Each mutable copy has an owner before its event RNG is seeded.
        // The synchronizer queries the canonical model when processing votes.
        var player=__instance.Owner ?? RunManager.Instance.EventSynchronizer?.Events.FirstOrDefault()?.Owner;
        if(player?.RunState is RunState {Players.Count:>1} run && AtLastBoss(run) &&
            (TeaRoute.Available(player) || run.Acts[^1] is TeaAct))
            __result=true;
    }
}

// The Architect normally selects character-specific lines using each peer's
// local save. Those dialogues have different page counts. Open the shared
// invitation directly so the same vote index means the same option for all.
[HarmonyPatch(typeof(TheArchitect),"LoadDialogue")]
internal static class ArchitectSharedPage
{
    static bool Prefix(TheArchitect __instance)=>!__instance.IsShared;
}

// The Architect can replace the buttons after each dialogue line. Add the
// invitation only on the page with the native victory option.
[HarmonyPatch(typeof(EventModel),"SetEventState")]
internal static class ArchitectInvitation
{
    static bool CanOffer(TheArchitect host)
    {
        var manager=RunManager.Instance;
        return host.Owner is {} p && !host.IsFinished &&
            !manager.IsCleaningUp && !manager.HasRunEnded && TeaRoute.Available(p) &&
            ArchitectVote.AtLastBoss(p.RunState) && manager.EventSynchronizer.Events.Contains(host);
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
        // The shared vote executes once per party member on each machine.
        // Only the local callback waits for the vote animation and transitions.
        if(host!=RunManager.Instance.EventSynchronizer.GetLocalEvent())
        {
            Finish(host);
            return Task.CompletedTask;
        }
        // EventRoom.Exit awaits every pending option callback, including ours.
        // Finish this callback before requesting the room change.
        TaskHelper.RunSafely(EnterAfterChoice(host));
        return Task.CompletedTask;
    }

    static void Finish(TheArchitect host) =>
        AccessTools.PropertySetter(typeof(EventModel),nameof(EventModel.IsFinished)).Invoke(host,[true]);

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
        Finish(host);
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
        if(__instance.Owner?.Character is TeaHero || __instance.IsShared)
            ____dialogue??=new AncientDialogue(""){EndAttackers=ArchitectAttackers.Architect};
    }
}
