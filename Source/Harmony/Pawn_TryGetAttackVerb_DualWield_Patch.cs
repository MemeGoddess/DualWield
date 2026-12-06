using DualWield.Extensions;
using HarmonyLib;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Pawn), nameof(Pawn.TryGetAttackVerb))]
public static class Pawn_TryGetAttackVerb_DualWield_Patch
{
    [HarmonyPrefix]
    public static bool Prefix(Pawn __instance, Thing target, bool allowManualCastWeapons, bool allowTurrets, ref Verb __result)
    {
        var component = DualWieldUtility.Component;
        if (component == null)
        {
            return true;
        }

        if (component.TryGetReadyRangedVerb(__instance, target, allowManualCastWeapons, out var readyVerb))
        {
            __result = readyVerb;
            return false;
        }

        return true;
    }
}