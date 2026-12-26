using DualWield.Extensions;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(FloatMenuOptionProvider_Equip), "GetSingleOptionFor")]
public static class FloatMenuOptionProvider_Equip_GetSingleOptionFor_DualWield_Patch
{
    [HarmonyPostfix]
    public static void Postfix(Thing clickedThing, FloatMenuContext context, ref FloatMenuOption __result)
    {
        if (clickedThing?.def?.IsWeapon != true || __result == null)
            return;

        var pawn = context?.FirstSelectedPawn;
        if (pawn?.equipment == null)
            return;

        var component = DualWieldUtility.Component;
        if (component == null)
            return;

        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        if (state.armSlots.Count == 0)
            return;

        var armIndex = state.FindFreeArm(countSoftReservationsPawn: pawn);
        if (armIndex >= 0 && armIndex < state.armSlots.Count)
            __result.Label += " - " + state.armSlots[armIndex].Name;
    }
}