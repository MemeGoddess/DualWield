using DualWield.Extensions;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(JobGiver_ConfigurableHostilityResponse), "TryGetAttackNearbyEnemyJob")]
public static class JobGiver_ConfigurableHostilityResponse_TryGetAttackNearbyEnemyJob_DualWield_Patch
{
    [HarmonyPostfix]
    public static void Postfix(Pawn pawn, ref Job __result)
    {
        if (__result == null || pawn == null)
            return;

        var component = DualWieldUtility.Component;
        if (component == null)
            return;

        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        __result.maxNumStaticAttacks = state.armSlots.Count * 5;
    }
}