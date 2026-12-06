using DualWield.Extensions;
using HarmonyLib;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Verb), nameof(Verb.Notify_EquipmentLost))]
public static class Verb_NotifyEquipmentLost_DualWield_Patch
{
    [HarmonyPostfix]
    public static void Postfix(Verb __instance)
    {
        DualWieldUtility.Component?.NotifyEquipmentLost(__instance);
    }
}