using DualWield.Extensions;
using HarmonyLib;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Verb), nameof(Verb.Reset))]
public static class Verb_Reset_DualWield_Patch
{
    [HarmonyPostfix]
    public static void Postfix(Verb __instance)
    {
        DualWieldUtility.Component?.ClearReservationForVerb(__instance);
    }
}