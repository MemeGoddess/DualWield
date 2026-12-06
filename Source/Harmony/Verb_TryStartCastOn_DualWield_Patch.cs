using DualWield.Extensions;
using HarmonyLib;
using Verse;

// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Verb), nameof(Verb.TryStartCastOn), new[]
{
    typeof(LocalTargetInfo),
    typeof(LocalTargetInfo),
    typeof(bool),
    typeof(bool),
    typeof(bool),
    typeof(bool)
})]
public static class Verb_TryStartCastOn_DualWield_Patch
{
    [HarmonyPrefix]
    public static bool Prefix(Verb __instance, ref bool __result)
    {
        if (!DualWieldUtility.TryGetManagedVerbData(__instance, out _, out _))
        {
            return true;
        }

        var component = DualWieldUtility.Component;
        if (component == null)
        {
            return true;
        }

        if (component.TryReserveArmForVerb(__instance))
        {
            return true;
        }

        __result = false;
        return false;
    }
}