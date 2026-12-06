using System.Collections.Generic;
using System.Linq;
using DualWield.Storage;
using RimWorld;
using Tacticowl.DualWield;
using UnityEngine;
using Verse;

namespace DualWield.Extensions;

public static class DualWieldUtility
{
	public static int ArmsRequired(this ThingDef def)
	{
		var selection = DualWield.Settings?.TwoHandSelection;
		return def != null && selection != null && selection.TryGetValue(def.defName, out var record) && record.isSelected ? 2 : 1;
	}

	public static int ArmsRequired(this ThingWithComps weapon) => weapon?.def.ArmsRequired() ?? 1;
	public static DualWieldGameComponent Component => Current.Game?.GetComponent<DualWieldGameComponent>();

	public static bool TryGetManagedVerbData(Verb verb, out Pawn pawn, out ThingWithComps equipment)
	{
		pawn = null;
		equipment = null;
		if (verb?.CasterPawn == null || verb.EquipmentSource == null)
			return false;

		pawn = verb.CasterPawn;
		if (pawn.health?.hediffSet == null)
		{
			pawn = null;
			return false;
		}

		equipment = verb.EquipmentSource;
		return equipment != null;
	}

	public static void SwapArmMenu(Pawn pawn, Thing thing)
	{
		if (thing is not ThingWithComps weapon)
			return;
		
		SwapArmMenu(pawn, weapon);
	}

	public static void SwapArmMenu(Pawn pawn, ThingWithComps weapon)
	{
		var component = Component;
		if (component == null || pawn?.equipment == null || weapon == null || !pawn.equipment.Contains(weapon))
			return;

		var state = component.GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
		var floatMenuOptions = new List<FloatMenuOption>();
		var equipment = pawn.equipment.AllEquipmentListForReading;
		foreach (var arm in state.armSlots)
		{
			var isThisArm = arm.boundEquipmentThingId == weapon.thingIDNumber;
			var label = arm.Name;
			if (isThisArm)
				label = label.Colorize(Color.gray);
			var thing = equipment.Find(x => x.thingIDNumber == arm.boundEquipmentThingId);
			floatMenuOptions.Add(thing == null
				? new FloatMenuOption(label, () => SwapArm(pawn, state, weapon, arm))
				: new FloatMenuOption(label, () => SwapArm(pawn, state, weapon, arm), thing.def));
		}

		Find.WindowStack.Add(new FloatMenu(floatMenuOptions));
	}

	public static void SwapArm(Pawn pawn, DualWieldPawnState state, ThingWithComps weapon, DualWieldArmSlot arm)
	{
		if (pawn?.equipment == null || state == null || weapon == null || arm == null || !pawn.equipment.Contains(weapon))
			return;

		state.RefreshFromPawn(pawn);
		var targetIndex = state.armSlots.FindIndex(x => x.partIndex == arm.partIndex);
		if (targetIndex < 0)
			return;

		var targetSlot = state.armSlots[targetIndex];
		var displacedId = targetSlot.boundAsSecondary != -1
			? targetSlot.boundAsSecondary
			: targetSlot.boundEquipmentThingId;
		var displacedWeapon = displacedId < 0
			? null
			: pawn.equipment.AllEquipmentListForReading.FirstOrDefault(x => x.thingIDNumber == displacedId);
		var displacedRoot = displacedId < 0 ? targetIndex : state.FindBoundArmIndex(displacedId);
		if (displacedRoot < 0)
			displacedRoot = targetIndex;

		var weaponId = weapon.thingIDNumber;
		if (displacedId == weaponId)
			return;

		var oldRoot = state.FindBoundArmIndex(weaponId);
		var weaponOldArms = state.GetBoundArmIndices(weaponId);
		var displacedOldArms = displacedId < 0 ? new List<int>() : state.GetBoundArmIndices(displacedId);
		state.UnbindEquipment(weaponId);
		if (displacedId >= 0)
			state.UnbindEquipment(displacedId);

		if (!state.BindEquipmentToArm(weapon, displacedRoot))
		{
			RestoreBinding(state, displacedWeapon, displacedOldArms);
			RestoreBinding(state, weapon, weaponOldArms);
			return;
		}

		if (displacedWeapon == null)
			return;

		var movedDisplaced = oldRoot >= 0 && state.BindEquipmentToArm(displacedWeapon, oldRoot);
		if (!movedDisplaced)
		{
			var freeArm = state.FindFreeArm(false);
			movedDisplaced = freeArm >= 0 && state.BindEquipmentToArm(displacedWeapon, freeArm);
		}

		if (movedDisplaced)
			return;

		if (pawn.equipment.TryDropEquipment(displacedWeapon, out _, pawn.Position))
		{
			state.UnbindEquipment(displacedId);
			return;
		}

		// Do not leave a half-completed swap if the displaced weapon cannot be dropped.
		state.UnbindEquipment(weaponId);
		RestoreBinding(state, displacedWeapon, displacedOldArms);
		RestoreBinding(state, weapon, weaponOldArms);
	}

	private static void RestoreBinding(DualWieldPawnState state, ThingWithComps weapon, IReadOnlyList<int> armIndices)
	{
		if (weapon != null && armIndices.Count > 0)
			state.BindEquipmentToArms(weapon, armIndices);
	}
}
