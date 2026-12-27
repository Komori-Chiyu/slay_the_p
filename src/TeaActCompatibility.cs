using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models.Relics;

namespace Tea;

// v0.115 marks third-act rooms by (column,row). The two combat callbacks
// compare only that coordinate, even after the map has changed. Hide those
// marks on the added map only. Never alter the stored marks or enemy HP.
[HarmonyPatch(typeof(FurCoat), nameof(FurCoat.GetMarkedCoords))]
internal static class TeaActFurCoat
{
    static void Postfix(FurCoat __instance, ref List<MapCoord>? __result)
    {
        if (__result is not { Count: > 0 }) return;
        var run = __instance.Owner?.RunState;
        if (run?.Act is TeaAct && run.CurrentActIndex != __instance.FurCoatActIndex)
            __result = null;
    }
}
