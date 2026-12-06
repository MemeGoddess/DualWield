using System.Collections.Generic;
using System.Reflection.Emit;
using DualWield.Extensions;
using HarmonyLib;
using Verse;

namespace DualWield.Harmony;

// [61 9 - 61 78]
// IL_0050: ldarg.1      // drawPos
// IL_0051: ldsfld       valuetype [UnityEngine.CoreModule]UnityEngine.Vector3 Verse.PawnRenderUtility::EqLocSouth
// IL_0056: ldarg.3      // equipmentDrawDistanceFactor
// IL_0057: call         valuetype [UnityEngine.CoreModule]UnityEngine.Vector3 [UnityEngine.CoreModule]UnityEngine.Vector3::op_Multiply(valuetype [UnityEngine.CoreModule]UnityEngine.Vector3, float32)
// IL_005c: call         valuetype [UnityEngine.CoreModule]UnityEngine.Vector3 [UnityEngine.CoreModule]UnityEngine.Vector3::op_Addition(valuetype [UnityEngine.CoreModule]UnityEngine.Vector3, valuetype [UnityEngine.CoreModule]UnityEngine.Vector3)
// IL_0061: starg.s      drawPos
[HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawCarriedWeapon))]
public static class PawnRenderUtility_DrawCarriedWeapon_AddAngle
{
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var matcher = new CodeMatcher(instructions);
        
        var fieldSouth = AccessTools.Field(typeof(PawnRenderUtility), "EqLocSouth");
        var fieldNorth  = AccessTools.Field(typeof(PawnRenderUtility), "EqLocNorth");
        var method = AccessTools.Method(typeof(PawnRenderUtility_DrawCarriedWeapon_AddAngle), nameof(UpdateAngle));
        
        matcher.MatchEndForward([
            new(OpCodes.Ldarg_1),
            new(OpCodes.Ldsfld, fieldNorth),
            new(OpCodes.Ldarg_3),
            new(OpCodes.Call),
            new(OpCodes.Call),
            new(OpCodes.Starg_S)
        ]);
        
        matcher.InsertAndAdvance([
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldloca_S, 0),
            new CodeInstruction(OpCodes.Call, method)
        ]);
        
        matcher.MatchEndForward([
            new(OpCodes.Ldarg_1),
            new(OpCodes.Ldsfld, fieldSouth),
            new(OpCodes.Ldarg_3),
            new(OpCodes.Call),
            new(OpCodes.Call),
            new(OpCodes.Starg_S)
        ]);

        matcher.InsertAndAdvance([
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldloca_S, 0),
            new CodeInstruction(OpCodes.Call, method)
        ]);

        return matcher.Instructions();
    }

    public static void UpdateAngle(ThingWithComps weapon, ref int angle)
    {
        var equipment = weapon.holdingOwner.Owner as Pawn_EquipmentTracker;
        var pawn = equipment.pawn;
        var state = DualWieldUtility.Component.GetOrCreatePawnState(pawn);
        var index = state.armSlots.FindIndex(x => x.boundEquipmentThingId == weapon.thingIDNumber);
        
        if(index == -1)
        {
            Log.WarningOnce("Attempted to render an unequipped weapon", 532897);
            return;
        }

        var settings = DualWield.Settings;
        var isMelee = IsMeleeWeapon(weapon);
        var isOffhand = index % 2 != 0; 
        angle = isMelee ? settings.MeleeAngle : settings.RangedAngle;
        if(isOffhand && ((isMelee && settings.MeleeMirrored) || settings.RangedMirrored))
            angle = 360 - angle;
    }
    
    private static bool IsMeleeWeapon(ThingWithComps eq)
    {
        if (!(eq?.TryGetComp<CompEquippable>() is CompEquippable ceq)) return false;

        return ceq.PrimaryVerb.IsMeleeAttack;
    }
}