using DualWield.Extensions;
using HarmonyLib;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Pawn_StanceTracker), nameof(Pawn_StanceTracker.SetStance))]
public static class Pawn_StanceTracker_SetStance_DualWield_Patch
{
    [HarmonyPrefix]
    public static void Prefix(Pawn_StanceTracker __instance, ref Stance newStance)
    {
        var component = DualWieldUtility.Component;
        component?.TryApplyCooldownFromStance(__instance, ref newStance);
    }
}