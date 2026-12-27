using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.TestSupport;
using Tea;

// Rendered combat probes keep the engine's normal player-choice signalling.
// Only the human click is replaced. Prefer the claw for the recovery scenario.
internal sealed class ProbeChoices : ICardSelector
{
    public int Count {get;private set;}
    public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> cards,int minSelect,int maxSelect)
    {
        var selected=cards.OrderByDescending(c=>c is OtoC03)
            .Take(Math.Clamp(1,minSelect,maxSelect)).ToArray();
        Count++;
        GD.Print("TEATEST native choice "+string.Join(",",selected.Select(c=>c.Title)));
        return Task.FromResult<IEnumerable<CardModel>>(selected);
    }
    public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> cards,
        IReadOnlyList<CardRewardAlternative> alternatives)=>new(){card=cards.FirstOrDefault()?.Card};
}

internal sealed partial class Campaign
{
    // The test selector receives the candidates synchronously but no prompt.
    // Scope the prompt to Tea picks so events and vanilla rewards never consume
    // a planned card index. The actual selection still goes through CardSelectCmd.
    string? nativePrompt;
    [HarmonyPatch]
    internal static class NativePick
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(KitType,"Pick");
            yield return AccessTools.Method(KitType,"PickGenerated");
            yield return AccessTools.Method(typeof(TeaHero).Assembly.GetType("Tea.NanoKit"),"PickBat");
        }
        [HarmonyPrefix]
        static void Capture(string __0,out string? __state)
        {
            __state=Current?.nativePrompt;
            if(Current!=null)Current.nativePrompt=__0;
        }
        [HarmonyPostfix]
        static void Reset(string? __state)
        {
            if(Current!=null)Current.nativePrompt=__state;
        }
    }
}
