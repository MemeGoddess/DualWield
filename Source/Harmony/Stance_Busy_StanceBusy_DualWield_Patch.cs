using DualWield.Extensions;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Stance_Busy), nameof(Stance_Busy.StanceBusy), MethodType.Getter)]
public static class Stance_Busy_StanceBusy_DualWield_Patch
{

    [HarmonyPostfix]
    public static void Postfix(Stance_Busy __instance, ref bool __result)
    {
        if (!__result)
            return;
		
        var comp = DualWieldUtility.Component;
        var verb = __instance?.verb;
        if (verb is not Verb_LaunchProjectile)
            return;
        
        var pawn = verb.CasterPawn;
        if (comp == null || pawn == null)
            return;

        // TODO Lol RunAndGun can be enabled with 1 check here
        if (!(CompatibilityHelper.RunAndGunInstalled && pawn.RunAndGunEnabled()) && (__instance.stanceTracker.pawn.CurJobDef == JobDefOf.Goto || pawn.pather.MovingNow))
            return;

        var state = comp.GetOrCreatePawnState(pawn);
        if (state.AnyFreeArms(Find.TickManager.TicksGame))
            __result = false;
    }
}