using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using DualWield.Extensions;
using DualWield.Storage;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras))]
public static class PawnRenderUtility_DrawEquipmentAndApparelExtras_DualWield_Patch
{
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var focusTargField = AccessTools.Field(typeof(Stance_Busy), nameof(Stance_Busy.focusTarg));
        var targetHasThingGetter = AccessTools.PropertyGetter(typeof(LocalTargetInfo), nameof(LocalTargetInfo.HasThing));
        var drawEquipmentAimingMethod = AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming), new[]
        {
            typeof(Thing),
            typeof(Vector3),
            typeof(float)
        });
        var rotatedByMethod = AccessTools.Method(typeof(Vector3Utility), nameof(Vector3Utility.RotatedBy), new[]
        {
            typeof(Vector3),
            typeof(float)
        });
        var vectorMultiplyMethod = AccessTools.Method(typeof(Vector3), "op_Multiply", new[]
        {
            typeof(Vector3),
            typeof(float)
        });
        var vectorAddMethod = AccessTools.Method(typeof(Vector3), "op_Addition", new[]
        {
            typeof(Vector3),
            typeof(Vector3)
        });
        var vectorConstructor = AccessTools.Constructor(typeof(Vector3), new[]
        {
            typeof(float),
            typeof(float),
            typeof(float)
        });
        var carryWeaponOpenlyMethod = AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.CarryWeaponOpenly), new[]
        {
            typeof(Pawn)
        });
        var drawCarriedWeaponMethod = AccessTools.Method(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawCarriedWeapon), new[]
        {
            typeof(ThingWithComps),
            typeof(Vector3),
            typeof(Rot4),
            typeof(float)
        });
        var tryGetArmAimDataMethod = AccessTools.Method(typeof(PawnRenderUtility_DrawEquipmentAndApparelExtras_DualWield_Patch), nameof(TryGetNextArmAimData));
        var tryGetNextCarriedWeaponMethod = AccessTools.Method(typeof(PawnRenderUtility_DrawEquipmentAndApparelExtras_DualWield_Patch), nameof(TryGetNextCarriedWeapon));

        var matcher = new CodeMatcher(instructions)
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldloc_3),
                new CodeMatch(ci => ci.LoadsField(focusTargField, byAddress: true)),
                new CodeMatch(ci => ci.Calls(targetHasThingGetter))
            );

        if (!matcher.IsValid)
        {
            Log.Warning("[Tacticowl] Failed to patch PawnRenderUtility.DrawEquipmentAndApparelExtras: warmup/cooldown target block not found.");
            return instructions;
        }

        var startPos = matcher.Pos;

        matcher.MatchStartForward(
            new CodeMatch(ci => ci.Calls(rotatedByMethod)),
            new CodeMatch(OpCodes.Ldloc_S),
            new CodeMatch(ci => ci.Calls(vectorMultiplyMethod))
        );
        if (!matcher.IsValid)
        {
            Log.Warning("[Tacticowl] Failed to patch PawnRenderUtility.DrawEquipmentAndApparelExtras: drawDistanceFactor local load not found.");
            return instructions;
        }

        var drawDistanceFactorOperand = matcher.InstructionAt(1).operand;

        matcher.MatchStartForward(
            new CodeMatch(ci => ci.Calls(drawEquipmentAimingMethod)),
            new CodeMatch(ci => ci.opcode == OpCodes.Br_S || ci.opcode == OpCodes.Br)
        );
        if (!matcher.IsValid)
        {
            Log.Warning("[Tacticowl] Failed to patch PawnRenderUtility.DrawEquipmentAndApparelExtras: DrawEquipmentAiming branch-out block not found.");
            return instructions;
        }

        var endPos = matcher.Pos + 1;
        var num2Operand = matcher.InstructionAt(-1).operand;
        var branchTarget = matcher.InstructionAt(1).operand;
        var armIndexLocal = generator.DeclareLocal(typeof(int));
        var baseDrawPosLocal = generator.DeclareLocal(typeof(Vector3));
        var armDrawPosLocal = generator.DeclareLocal(typeof(Vector3));

        matcher.Start().Advance(startPos);
        var startLabels = new List<Label>(matcher.Instruction.labels);
        matcher.Instruction.labels.Clear();

        matcher.RemoveInstructions(endPos - startPos + 1);
        var loopStartLabel = generator.DefineLabel();
        var drawLabel = generator.DefineLabel();
        var loopBreakLabel = generator.DefineLabel();

        matcher.Insert(
            new CodeInstruction(OpCodes.Ldc_I4_0) { labels = startLabels }, 
            new CodeInstruction(OpCodes.Stloc, armIndexLocal), 
            new CodeInstruction(OpCodes.Ldarg_1), 
            new CodeInstruction(OpCodes.Stloc, baseDrawPosLocal), 
            new CodeInstruction(OpCodes.Ldarg_0) { labels = new List<Label> { loopStartLabel } }, 
            new CodeInstruction(OpCodes.Ldloc_S, drawDistanceFactorOperand), 
            new CodeInstruction(OpCodes.Ldloc, baseDrawPosLocal), 
            
            // So Yayo's Animation finds the Vector3.RotatedBy in order to apply its patch 
            new CodeInstruction(OpCodes.Ldc_R4, 0f),
            new CodeInstruction(OpCodes.Call, rotatedByMethod),
            
            new CodeInstruction(OpCodes.Ldloca, armIndexLocal), 
            new CodeInstruction(OpCodes.Ldloca_S, num2Operand), 
            new CodeInstruction(OpCodes.Ldloca, armDrawPosLocal), 
            new CodeInstruction(OpCodes.Call, tryGetArmAimDataMethod), 
            new CodeInstruction(OpCodes.Dup), 
            new CodeInstruction(OpCodes.Brtrue_S, drawLabel), 
            new CodeInstruction(OpCodes.Pop), 
            new CodeInstruction(OpCodes.Br_S, loopBreakLabel), 
            new CodeInstruction(OpCodes.Nop) { labels = new List<Label> { drawLabel } }, 
            new CodeInstruction(OpCodes.Ldloc, armDrawPosLocal), 
            new CodeInstruction(OpCodes.Ldloc_S, num2Operand), 
            new CodeInstruction(OpCodes.Call, drawEquipmentAimingMethod), 
            new CodeInstruction(OpCodes.Br_S, loopStartLabel), 
            new CodeInstruction(OpCodes.Br_S, branchTarget) { labels = new List<Label> { loopBreakLabel } } 
        );

        matcher.Start().MatchStartForward(
            new CodeMatch(ci => ci.Calls(carryWeaponOpenlyMethod)),
            new CodeMatch(ci => ci.opcode == OpCodes.Brfalse_S || ci.opcode == OpCodes.Brfalse)
        );
        if (!matcher.IsValid)
        {
            Log.Warning("[Tacticowl] Failed to patch PawnRenderUtility.DrawEquipmentAndApparelExtras: DrawCarriedWeapon block not found.");
            return matcher.Instructions();
        }

        var carriedStartPos = matcher.Pos + 2;
        matcher.MatchStartForward(new CodeMatch(ci => ci.Calls(drawCarriedWeaponMethod)));
        if (!matcher.IsValid)
        {
            Log.Warning("[Tacticowl] Failed to patch PawnRenderUtility.DrawEquipmentAndApparelExtras: DrawCarriedWeapon call not found.");
            return matcher.Instructions();
        }

        var carriedEndPos = matcher.Pos;
        var carriedDrawDistanceFactorOperand = matcher.InstructionAt(-1).operand;
        var carriedArmIndexLocal = generator.DeclareLocal(typeof(int));
        var carriedFacingLocal = generator.DeclareLocal(typeof(Rot4));
        var carriedDrawPosLocal = generator.DeclareLocal(typeof(Vector3));
        matcher.Start().Advance(carriedStartPos);
        var carriedStartLabels = new List<Label>(matcher.Instruction.labels);
        matcher.Instruction.labels.Clear();
        matcher.RemoveInstructions(carriedEndPos - carriedStartPos + 1);
        var carriedLoopStartLabel = generator.DefineLabel();
        var carriedDrawLabel = generator.DefineLabel();
        var carriedLoopBreakLabel = generator.DefineLabel();
        var carriedEvenOffsetLabel = generator.DefineLabel();
        var carriedOffsetCompleteLabel = generator.DefineLabel();
        var offsetDrawPosMethod =
            AccessTools.Method(typeof(PawnRenderUtility_DrawEquipmentAndApparelExtras_DualWield_Patch),
                nameof(OffsetDrawPos));

        matcher.Insert(
            new CodeInstruction(OpCodes.Ldc_I4_0) { labels = carriedStartLabels },
            new CodeInstruction(OpCodes.Stloc, carriedArmIndexLocal),
            new CodeInstruction(OpCodes.Ldarg_0) { labels = new List<Label> { carriedLoopStartLabel } },
            new CodeInstruction(OpCodes.Ldloca, carriedArmIndexLocal),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Ldloca, carriedFacingLocal),
            new CodeInstruction(OpCodes.Call, tryGetNextCarriedWeaponMethod),
            new CodeInstruction(OpCodes.Dup),
            new CodeInstruction(OpCodes.Brtrue_S, carriedDrawLabel),
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Br_S, carriedLoopBreakLabel),
            new CodeInstruction(OpCodes.Nop) { labels = new List<Label> { carriedDrawLabel } },
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Stloc, carriedDrawPosLocal),

            new CodeInstruction(OpCodes.Ldloc, carriedArmIndexLocal),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldloc, carriedFacingLocal),
            new CodeInstruction(OpCodes.Call, offsetDrawPosMethod),
            // new CodeInstruction(OpCodes.Ldc_I4_1),
            // new CodeInstruction(OpCodes.And),
            // new CodeInstruction(OpCodes.Brfalse_S, carriedEvenOffsetLabel),
            
            // // Offset offhand
            // new CodeInstruction(OpCodes.Ldloc, carriedDrawPosLocal),
            // new CodeInstruction(OpCodes.Ldc_R4, 0.1f),
            // new CodeInstruction(OpCodes.Ldc_R4, 0f),
            // new CodeInstruction(OpCodes.Ldc_R4, 0f),
            // new CodeInstruction(OpCodes.Newobj, vectorConstructor),
            // new CodeInstruction(OpCodes.Call, vectorAddMethod),
            // new CodeInstruction(OpCodes.Stloc, carriedDrawPosLocal),
            // new CodeInstruction(OpCodes.Br_S, carriedOffsetCompleteLabel),
            //
            // // Offset mainhand
            // new CodeInstruction(OpCodes.Ldloc, carriedDrawPosLocal) { labels = new List<Label> { carriedEvenOffsetLabel } },
            // new CodeInstruction(OpCodes.Ldc_R4, -0.1f),
            // new CodeInstruction(OpCodes.Ldc_R4, 0f),
            // new CodeInstruction(OpCodes.Ldc_R4, 0f),
            // new CodeInstruction(OpCodes.Newobj, vectorConstructor),
            // new CodeInstruction(OpCodes.Call, vectorAddMethod),
            // new CodeInstruction(OpCodes.Stloc, carriedDrawPosLocal),
            // new CodeInstruction(OpCodes.Nop) { labels = new List<Label> { carriedOffsetCompleteLabel } },
            
            
            
            // new CodeInstruction(OpCodes.Ldloc, carriedDrawPosLocal),
            new CodeInstruction(OpCodes.Ldloc, carriedFacingLocal),
            new CodeInstruction(OpCodes.Ldloc_S, carriedDrawDistanceFactorOperand),
            new CodeInstruction(OpCodes.Call, drawCarriedWeaponMethod),
            new CodeInstruction(OpCodes.Ldloc, carriedArmIndexLocal),
            new CodeInstruction(OpCodes.Ldc_I4_1),
            new CodeInstruction(OpCodes.Add),
            new CodeInstruction(OpCodes.Stloc, carriedArmIndexLocal),
            new CodeInstruction(OpCodes.Br_S, carriedLoopStartLabel),
            new CodeInstruction(OpCodes.Nop) { labels = new List<Label> { carriedLoopBreakLabel } }
        );

        return matcher.Instructions();
    }

    private static Vector3 OffsetDrawPos(int armIndex, Vector3 drawPos, Rot4 facing)
    {
        drawPos += new Vector3(armIndex % 2 != 0 ? 0.1f : -0.1f, 0f, 0f);
        return drawPos;
    }

    private static ThingWithComps TryGetNextCarriedWeapon(Pawn pawn, ref int armIndex, Rot4 facing, out Rot4 armFacing)
    {
        armFacing = facing;
        var component = DualWieldUtility.Component;
        if (component == null || pawn?.equipment == null)
            return null;

        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        var armSlots = state.armSlots.Count;
        if (Flags.DrawExtraWeaponsOnBack)
            armSlots = Math.Min(armSlots, 2);

        for (; armIndex < armSlots; armIndex++)
        {
            var weaponId = state.armSlots[armIndex].boundEquipmentThingId;
            if (weaponId < 0)
                continue;

            var weapon = pawn.equipment.AllEquipmentListForReading
                .FirstOrDefault(x => x.thingIDNumber == weaponId);
            if (weapon == null)
                continue;
            
            return weapon;
        }

        return null;
    }

    private static Thing TryGetNextArmAimData(Pawn pawn, float drawDistanceFactor, Vector3 baseDrawPos, ref int armIndex, out float aimAngle, out Vector3 armDrawPos)
    {
        aimAngle = 0f;
        armDrawPos = baseDrawPos;
        var component = DualWieldUtility.Component;
        if (component == null || pawn?.equipment == null)
            return null;

        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        var nowTick = Find.TickManager?.TicksGame ?? 0;
        var anyFiring = state.armSlots.Any(x => x.reservationType != ReservationType.None);

        for (; armIndex < state.armSlots.Count; armIndex++)
        {
            var arm = state.armSlots[armIndex];
            if (!anyFiring)
                continue;

            if (arm.untilTick < nowTick && arm.renderUntilTick < nowTick)
                continue;
            
            var target = arm.Target == LocalTargetInfo.Invalid ? arm.PreviousTarget : arm.Target;
            if(target == LocalTargetInfo.Invalid)
                continue;

            var weapon = pawn.equipment.AllEquipmentListForReading
                .Find(x => x.thingIDNumber == arm.boundEquipmentThingId);
            if (weapon == null)
                continue;

            var targetPos = target.HasThing
                ? target.Thing.DrawPos
                : target.Cell.ToVector3Shifted();

            var num2 = 0f;
            if ((targetPos - pawn.DrawPos).MagnitudeHorizontalSquared() > 0.001f)
                num2 = (targetPos - pawn.DrawPos).AngleFlat();

            var aimOverride = arm.Verb?.AimAngleOverride;
            if (aimOverride.HasValue)
                num2 = aimOverride.Value;

            var activeCount = state.armSlots.Count;
            var activeOrdinal = armIndex;
            var fullSpread = activeCount * 10f;

            var spreadOffset = activeCount > 1
                ? Mathf.Lerp(-fullSpread, fullSpread, activeOrdinal / (float)(activeCount - 1))
                : 0f;
            var placementAngle = spreadOffset + num2;
            var radius = 0.6f + weapon.def.equippedDistanceOffset;
            var localOffset = new Vector3(0f, 0f, radius).RotatedBy(placementAngle) * drawDistanceFactor;
            armDrawPos = baseDrawPos + localOffset;
            aimAngle = num2;
            armIndex++;
            return weapon;
        }

        return null;
    }
}