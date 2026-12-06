using System.Collections.Generic;
using System.Linq;
using DualWield.Extensions;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DualWield.Harmony;

[HarmonyPatch(typeof(Pawn_EquipmentTracker), "AddEquipment")]
public static class Pawn_EquipmentTracker_AddEquipment_DualWield_Patch
{
    private static readonly AccessTools.FieldRef<Pawn_EquipmentTracker, ThingOwner<ThingWithComps>> EquipmentFieldRef =
        AccessTools.FieldRefAccess<Pawn_EquipmentTracker, ThingOwner<ThingWithComps>>("equipment");
    private static readonly AccessTools.FieldRef<ThingOwner<ThingWithComps>, List<ThingWithComps>> InnerListFieldRef =
        AccessTools.FieldRefAccess<ThingOwner<ThingWithComps>, List<ThingWithComps>>("innerList");

    [HarmonyPrefix]
    public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps newEq)
    {
        var component = DualWieldUtility.Component;
        if (component == null || __instance?.pawn == null || newEq == null ||
            newEq.def.equipmentType != EquipmentType.Primary)
            return true;

        var pawn = __instance.pawn;
        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        if (state.FreeArms() < newEq.ArmsRequired())
            return true;

        var equipmentOwner = EquipmentFieldRef(__instance);
        if (!equipmentOwner.TryAdd(newEq))
            return true;

        component.TryFinalizeEquip(pawn, newEq);
        var nowTick = Find.TickManager?.TicksGame ?? 0;
        InnerListFieldRef(equipmentOwner).SortBy(weapon => state.ResolveArmForEquipment(weapon, nowTick, requireBound: true));
        return false;
    }
}

[HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.Primary), MethodType.Getter)]
public static class Pawn_EquipmentTracker_Primary_DualWield_Patch
{
    [HarmonyPrefix]
    public static bool Prefix(Pawn_EquipmentTracker __instance, ref ThingWithComps __result)
    {
        if (__instance?.pawn == null)
            return true;

        var component = DualWieldUtility.Component;
        if (component == null)
            return true;

        var state = component.GetOrCreatePawnState(__instance.pawn);
        if (state.armSlots.Count == 0)
            return true;

        var primaryArm = state.armSlots[0];
        var primaryThingId = primaryArm.boundEquipmentThingId != -1
            ? primaryArm.boundEquipmentThingId
            : primaryArm.boundAsSecondary;
        if (primaryThingId == -1)
            primaryThingId = state.armSlots.FirstOrDefault(x => x.boundEquipmentThingId != -1)?.boundEquipmentThingId ?? -1;

        __result = __instance.AllEquipmentListForReading.FirstOrDefault(x =>
            x.thingIDNumber == primaryThingId);
        return false;
    }
}

[HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.MakeRoomFor), typeof(ThingWithComps))]
public static class Pawn_EquipmentTracker_MakeRoomFor_DualWield_Patch
{
    [HarmonyPrefix]
    public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps eq)
    {
        var component = DualWieldUtility.Component;
        if (component == null || __instance?.pawn == null || eq == null ||
            eq.def.equipmentType != EquipmentType.Primary)
            return true;

        var pawn = __instance.pawn;
        var state = component.GetOrCreatePawnState(pawn);
        state.RefreshFromPawn(pawn);
        var requiredArms = eq.ArmsRequired();
        if (state.FreeArms() >= requiredArms)
            return false;

        var equipment = __instance.AllEquipmentListForReading;
        var weaponsToDrop = new HashSet<int>();
        foreach (var arm in state.GetArmsInReplacementOrder().Where(x => x.isFilled))
        {
            if (state.FreeArms() >= requiredArms)
                break;

            var weaponId = arm.boundAsSecondary != -1 ? arm.boundAsSecondary : arm.boundEquipmentThingId;
            if (weaponId < 0 || !weaponsToDrop.Add(weaponId))
                continue;

            var weapon = equipment.FirstOrDefault(x => x.thingIDNumber == weaponId);
            if (weapon == null || !__instance.TryDropEquipment(weapon, out var dropped, pawn.Position))
                continue;

            dropped?.SetForbidden(false);
            state.UnbindEquipment(weaponId);
        }

        // Let vanilla finish making room if a drop was blocked or the state was incomplete.
        return state.FreeArms() < requiredArms;
    }
}
