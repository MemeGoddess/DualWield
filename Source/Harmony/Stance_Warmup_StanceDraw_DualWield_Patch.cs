using System.Collections.Generic;
using System.Reflection;
using DualWield.Extensions;
using DualWield.Storage;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch]
public static class Stance_Warmup_StanceDraw_DualWield_Patch
{
    [HarmonyTargetMethods]
    public static IEnumerable<MethodInfo> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Stance_Warmup), nameof(Stance_Warmup.StanceDraw));
        yield return AccessTools.Method(typeof(Stance_Cooldown), nameof(Stance_Cooldown.StanceDraw));
    }
    [HarmonyPostfix]
    public static void Postfix(Stance_Busy __instance)
    {
        var pawn = __instance.stanceTracker.pawn;
        var state = DualWieldUtility.Component.GetOrCreatePawnState(pawn);
        var nowTick = Find.TickManager.TicksGame;
        foreach (var arm in state.armSlots)
        {
            if(arm.reservationType == ReservationType.None)
                continue;
			
            if(__instance.verb == arm.Verb)
                continue;
            
            if(arm.Target == LocalTargetInfo.Invalid)
                continue;

            var ticksLeft = arm.untilTick - nowTick;
            switch (arm.reservationType)
            {
                case ReservationType.Warmup:
                    if(arm.Verb.verbProps.drawAimPie && Find.Selector.IsSelected(pawn))
                        GenDraw.DrawAimPie(pawn, arm.Target, (int)((double)ticksLeft * 1f), 0.2f);
                    break;
				
                case ReservationType.Cooldown:
                    if(ticksLeft < 0)
                        continue;
                    if(Find.Selector.IsSelected(pawn))
                        GenDraw.DrawCooldownCircle(pawn.Drawer.DrawPos + new Vector3(0.0f, 0.2f, 0.0f), Mathf.Min(0.5f, ticksLeft * (1f / 500f)));
                    break;
            }
        }
    }
}