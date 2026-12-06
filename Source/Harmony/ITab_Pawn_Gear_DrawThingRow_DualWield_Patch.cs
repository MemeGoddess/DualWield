using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DualWield.Extensions;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(ITab_Pawn_Gear), "DrawThingRow")]
public static class ITab_Pawn_Gear_DrawThingRow_DualWield_Patch
{
    private static readonly MethodInfo CurrentEvent = AccessTools.PropertyGetter(typeof(Event), nameof(Event.current));
    private static readonly MethodInfo Button = AccessTools.PropertyGetter(typeof(Event), nameof(Event.button));
    private static readonly MethodInfo ButtonInvisible = AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible));

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var truncateMethod = AccessTools.Method(typeof(GenText), nameof(GenText.Truncate), new[]
        {
            typeof(string), typeof(float), typeof(Dictionary<string, string>)
        });
        var labelMethod = AccessTools.Method(typeof(Widgets), nameof(Widgets.Label), new[] { typeof(Rect), typeof(string) });
        var rectWidthGetter = AccessTools.PropertyGetter(typeof(Rect), nameof(Rect.width));
        var selectedPawnGetter = AccessTools.PropertyGetter(typeof(ITab_Pawn_Gear), "SelPawnForGear");
        var appendArmMethod = AccessTools.Method(typeof(ITab_Pawn_Gear_DrawThingRow_DualWield_Patch), nameof(AppendArm));
        var mouseIsOverMethod = AccessTools.Method(typeof(Mouse), nameof(Mouse.IsOver), new[] { typeof(Rect) });
        var getTooltipMethod = AccessTools.Method(typeof(Thing), nameof(Thing.GetTooltip));
        var tipRegionMethod = AccessTools.Method(typeof(TooltipHandler), nameof(TooltipHandler.TipRegion),
            new[] { typeof(Rect), typeof(TipSignal) });
        var swapArmMenuMethod = AccessTools.Method(typeof(DualWieldUtility), nameof(DualWieldUtility.SwapArmMenu),
            new[] { typeof(Pawn), typeof(Thing) });
        var matcher = new CodeMatcher(instructions)
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldloc_3),
                new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Ldloca_S),
                new CodeMatch(ci => ci.Calls(rectWidthGetter)),
                new CodeMatch(OpCodes.Ldnull),
                new CodeMatch(ci => ci.Calls(truncateMethod)),
                new CodeMatch(ci => ci.Calls(labelMethod))
            );

        if (!matcher.IsValid)
        {
            Log.Warning("[Dual Wield] Gear-tab row label pattern was not found; arm labels and arm assignment menu are disabled.");
            return instructions;
        }

        var labelLocal = matcher.InstructionAt(1).operand;
        matcher.Insert(
            new CodeInstruction(OpCodes.Ldloc_S, labelLocal),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, selectedPawnGetter),
            new CodeInstruction(OpCodes.Ldarg_3),
            new CodeInstruction(OpCodes.Call, appendArmMethod),
            new CodeInstruction(OpCodes.Stloc_S, labelLocal)
        );

        matcher.MatchStartForward(
            new CodeMatch(OpCodes.Ldloc_1),
            new CodeMatch(ci => ci.Calls(mouseIsOverMethod)),
            new CodeMatch(ci => ci.opcode == OpCodes.Brfalse || ci.opcode == OpCodes.Brfalse_S),
            new CodeMatch(OpCodes.Ldloc_1),
            new CodeMatch(OpCodes.Ldloc_0),
            new CodeMatch(ci => ci.opcode == OpCodes.Ldfld),
            new CodeMatch(ci => ci.Calls(getTooltipMethod)),
            new CodeMatch(OpCodes.Call, tipRegionMethod)
        );
        if (!matcher.IsValid)
        {
            Log.Warning("[Dual Wield] Gear-tab tooltip pattern was not found; arm assignment menu is disabled.");
            return instructions;
        }

        var skipLabel = matcher.InstructionAt(2).operand is Label label ? label : default;
        matcher.Advance(8);
        matcher.InsertAndAdvance(
            new CodeInstruction(OpCodes.Call, CurrentEvent),
            new CodeInstruction(OpCodes.Call, Button),
            new CodeInstruction(OpCodes.Ldc_I4_1),
            new CodeInstruction(OpCodes.Ceq),
            new CodeInstruction(OpCodes.Brfalse, skipLabel),
            new CodeInstruction(OpCodes.Ldloc_1),
            new CodeInstruction(OpCodes.Ldc_I4_1),
            new CodeInstruction(OpCodes.Call, ButtonInvisible),
            new CodeInstruction(OpCodes.Brfalse_S, skipLabel),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, selectedPawnGetter),
            new CodeInstruction(OpCodes.Ldarg_3),
            new CodeInstruction(OpCodes.Call, swapArmMenuMethod)
        );

        return matcher.Instructions();
    }

    private static string AppendArm(string label, Pawn pawn, Thing thing)
    {
        var component = DualWieldUtility.Component;
        if (component == null || pawn == null || thing == null)
            return label;

        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        var armIndex = state.FindBoundArmIndex(thing.thingIDNumber);
        return armIndex < 0 ? label : label + " - " + state.armSlots[armIndex].Name;
    }
}