using DualWield.Extensions;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Hediff_MissingPart), nameof(Hediff_MissingPart.PostAdd))]
public static class Hediff_MissingPart_DropWeapon
{
    [HarmonyPostfix]
    public static void Postfix(Hediff_MissingPart __instance)
    {
        if (__instance?.Part?.def?.tags?.Contains(BodyPartTagDefOf.ManipulationLimbCore) != true)
            return;

        DualWieldUtility.Component?.NotifyLimbLost(__instance.pawn, __instance.Part);
    }
}