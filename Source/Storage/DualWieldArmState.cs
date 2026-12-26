using System.Collections.Generic;
using System.Linq;
using DualWield.Extensions;
using RimWorld;
using Verse;

namespace DualWield.Storage;

public enum ReservationType { Warmup, Cooldown, None }
public class DualWieldArmSlot : IExposable
{
	private int _boundEquipmentThingId = -1;
	public int partIndex = -1;
	public int untilTick = -1;
	public int warmupTick = -1;
	public int boundAsSecondary = -1;
	public int otherHands;
	public Verb Verb;	
	public LocalTargetInfo Target;
	public ReservationType reservationType = ReservationType.None;
	public string Name;

	internal LocalTargetInfo PreviousTarget;
	internal int renderUntilTick = -1;
	
	
	public bool isFilled => boundEquipmentThingId != -1 || boundAsSecondary != -1;
	public bool isNonSecondaryFilled => boundEquipmentThingId != -1;
	public int boundEquipmentThingId => _boundEquipmentThingId;

	private ThingWithComps _boundWeapon;
	public ThingWithComps BoundWeapon
	{
		get => _boundWeapon;
		set
		{
			_boundWeapon = value;
			_boundEquipmentThingId = value?.thingIDNumber ?? -1;
		}
	}


#if DEBUG
	public string Weapon;
#endif
	
	public void ExposeData()
	{
		Scribe_Values.Look(ref partIndex, "partIndex", -1);
		Scribe_Values.Look(ref untilTick, "untilTick", 0);
		Scribe_References.Look(ref _boundWeapon, "boundEquipmentThingId");
		Scribe_Values.Look(ref boundAsSecondary, "boundAsSecondHandEquipmentThingId", -1);
		Scribe_Values.Look(ref otherHands, "otherHands");
		Scribe_References.Look(ref Verb, "verb");
		Scribe_TargetInfo.Look(ref Target, "target");
		Scribe_Values.Look(ref reservationType, "reservationType");
		Scribe_Values.Look(ref Name, "name");
		
		_boundEquipmentThingId = _boundWeapon?.thingIDNumber ?? -1;
	}

	public void ApplyWarmup(Stance_Warmup warmup, int nowTick)
	{
		Verb = warmup.verb;
		Target = warmup.focusTarg;
		untilTick = warmup.ticksLeft + nowTick;
		reservationType = ReservationType.Warmup;
		warmupTick = nowTick;
		PreviousTarget = LocalTargetInfo.Invalid;
		renderUntilTick = -1;
	}

	public void ApplyCooldown(Stance_Cooldown cooldown, int nowTick)
	{
		Verb = cooldown.verb;
		Target = cooldown.focusTarg;
		untilTick = cooldown.ticksLeft + nowTick;
		reservationType = ReservationType.Cooldown;
		warmupTick = -1;
		PreviousTarget = LocalTargetInfo.Invalid;
		renderUntilTick = -1;
	}

	public void Reset()
	{
		Verb = null;
		PreviousTarget = Target;
		renderUntilTick = untilTick + 5;
		Target = LocalTargetInfo.Invalid;
		untilTick = -1;
		reservationType = ReservationType.None;
		warmupTick = -1;
	}

	public void Clear()
	{
#if DEBUG
		Weapon = null;
#endif
		BoundWeapon = null;
		boundAsSecondary = -1;
		otherHands = 0;
		Reset();
		
	}
}

public class DualWieldPawnState : IExposable
{
	public List<DualWieldArmSlot> armSlots = new();

	public void ExposeData()
	{
		Scribe_Collections.Look(ref armSlots, "armSlots", LookMode.Deep);
		armSlots ??= [];
	}

	public void RefreshFromPawn(Pawn pawn)
	{
		if (pawn?.health?.hediffSet == null)
		{
			armSlots.Clear();
			return;
		}

		var hediffs = pawn.health.hediffSet;
		var arms = pawn.def.race.body
			.GetPartsWithTag(BodyPartTagDefOf.ManipulationLimbCore)
			.Where(x => !hediffs.HasMissingPartFor(x) || hediffs.AncestorHasDirectlyAddedParts(x))
			.ToList();
		
		var presentPartIndices = new HashSet<int>(arms.Select(part => part.Index));
		for (var i = armSlots.Count - 1; i > -1; i--)
		{
			var arm = armSlots[i];
			if(presentPartIndices.Contains(arm.partIndex))
				continue;

			var weapon = pawn.equipment.AllEquipmentListForReading
				.FirstOrDefault(x => x.thingIDNumber == arm.boundEquipmentThingId);
			armSlots.RemoveAt(i);
			if (weapon != null)
				pawn.equipment.TryDropEquipment(weapon, out var _, pawn.Position);
		}
		var newArms = arms
			.Where(presentPart => armSlots.All(arm => arm.partIndex != presentPart.Index))
			.Select(presentPart =>
				new DualWieldArmSlot()
				{
					partIndex = presentPart.Index,
					Name = presentPart.LabelCap,
				});
		
		
		armSlots.AddRange(newArms);
		armSlots.Sort((a, b) => a.partIndex.CompareTo(b.partIndex));
		var equipment = pawn.equipment.AllEquipmentListForReading
			.Select(x => x.thingIDNumber)
			.ToList();
		
		foreach (var arm in armSlots)
		{
			if(arm.boundEquipmentThingId == -1 || equipment.Contains(arm.boundEquipmentThingId) )
				continue;
			Log.Warning($"Removed {arm.boundEquipmentThingId}");
			UnbindEquipment(arm.boundEquipmentThingId);
		}

		foreach (var arm in armSlots.Where(x => x.boundAsSecondary != -1).ToList())
		{
			if (FindBoundArmIndex(arm.boundAsSecondary) < 0)
				arm.Clear();
		}

		// A two-handed weapon cannot remain equipped after losing one of its assigned arms.
		var incompleteWeapons = armSlots
			.Where(x => x.boundEquipmentThingId != -1)
			.Select(x => x.BoundWeapon)
			.Where(x => x != null && CountSecondaryArms(x.thingIDNumber) < x.ArmsRequired() - 1)
			.Distinct()
			.ToList();
		foreach (var weapon in incompleteWeapons)
		{
			if (pawn.equipment.TryDropEquipment(weapon, out _, pawn.Position))
				UnbindEquipment(weapon.thingIDNumber);
		}

		var nowTick = Find.TickManager?.TicksGame ?? 0;
		foreach (var weapon in pawn.equipment.AllEquipmentListForReading.ToList())
		{
			if (weapon.ArmsRequired() > armSlots.Count)
			{
				pawn.equipment.TryDropEquipment(weapon, out _, pawn.Position);
				continue;
			}

			if (FindBoundArmIndex(weapon.thingIDNumber) < 0)
				ResolveArmForEquipment(weapon, nowTick);
		}
	}

	public int FindBoundArmIndex(int equipmentThingId)
	{
		for (var i = 0; i < armSlots.Count; i++)
			if (armSlots[i].boundEquipmentThingId == equipmentThingId)
				return i;
		
		return -1;
	}

	public List<int> GetBoundArmIndices(int equipmentThingId)
	{
		var indices = new List<int>();
		var root = FindBoundArmIndex(equipmentThingId);
		if (root < 0)
			return indices;

		indices.Add(root);
		for (var i = 0; i < armSlots.Count; i++)
			if (i != root && armSlots[i].boundAsSecondary == equipmentThingId)
				indices.Add(i);

		return indices;
	}
	
	public int CountSecondaryArms(int equipmentThingId) => 
		armSlots.Count(arm => arm.boundAsSecondary == equipmentThingId);

	public int ResolveArmForEquipment(ThingWithComps weapon, int nowTick = 0, bool requireBound = false)
	{
		if (weapon == null)
			return -1;

		var weaponId = weapon.thingIDNumber;
		var bound = FindBoundArmIndex(weaponId);

		var requiredArms = weapon.ArmsRequired();
		if (bound >= 0 && requiredArms - 1 > CountSecondaryArms(weaponId))
		{
			UnbindEquipment(weaponId);
			bound = -1;
		}
		
		if (bound >= 0)
			return armSlots[bound].untilTick <= nowTick
				? bound
				: -1;
		
		if (requireBound)
			return -1;

		var arms = armSlots
			.Where(arm => !arm.isFilled && arm.untilTick <= nowTick)
			.OrderBy(arm => arm.isFilled)
			.Take(requiredArms)
			.ToList();

		if (arms.Count < requiredArms)
			return -1;
		arms[0].BoundWeapon = weapon;
		arms[0].otherHands = requiredArms - 1;
		for (var i = 1; i < arms.Count; i++)
			arms[i].boundAsSecondary = weaponId;

		return armSlots.IndexOf(arms[0]);
	}

	public bool CanResolveArmForEquipment(ThingWithComps weapon, int nowTick)
	{
		if (weapon == null)
			return false;

		var bound = FindBoundArmIndex(weapon.thingIDNumber);
		if (bound >= 0)
			return CountSecondaryArms(weapon.thingIDNumber) >= weapon.ArmsRequired() - 1 &&
			       armSlots[bound].untilTick <= nowTick;

		return armSlots.Count(arm => !arm.isFilled && arm.untilTick <= nowTick) >= weapon.ArmsRequired();
	}

	public void UnbindEquipment(int equipmentThingId)
	{
		var armIndex = FindBoundArmIndex(equipmentThingId);
		if (armIndex < 0)
			return;
		
		armSlots[armIndex].Clear();
		foreach (var arm in armSlots.Where(arm => arm.boundAsSecondary == equipmentThingId)) 
			arm.Clear();
	}

	public bool BindEquipmentToArm(ThingWithComps equipment, int armIndex)
	{
		if (equipment == null || armIndex < 0 || armIndex >= armSlots.Count)
			return false;

		var equipmentId = equipment.thingIDNumber;
		var target = armSlots[armIndex];
		if ((target.boundEquipmentThingId != -1 && target.boundEquipmentThingId != equipmentId) ||
		    (target.boundAsSecondary != -1 && target.boundAsSecondary != equipmentId))
			return false;

		var requiredArms = equipment.ArmsRequired();
		var indices = new List<int> { armIndex };
		for (var i = 0; i < armSlots.Count && indices.Count < requiredArms; i++)
		{
			var slot = armSlots[i];
			var isAlreadyAssignedToWeapon = slot.boundEquipmentThingId == equipmentId || slot.boundAsSecondary == equipmentId;
			if (i != armIndex && (!slot.isFilled || isAlreadyAssignedToWeapon))
				indices.Add(i);
		}

		return indices.Count >= requiredArms && BindEquipmentToArms(equipment, indices);
	}

	public bool BindEquipmentToArms(ThingWithComps equipment, IReadOnlyList<int> armIndices)
	{
		if (equipment == null || armIndices == null || armIndices.Count != equipment.ArmsRequired() ||
		    armIndices.Distinct().Count() != armIndices.Count || armIndices.Any(index => index < 0 || index >= armSlots.Count))
			return false;

		var equipmentId = equipment.thingIDNumber;
		if (armIndices.Any(index => armSlots[index].isFilled &&
		                           armSlots[index].boundEquipmentThingId != equipmentId &&
		                           armSlots[index].boundAsSecondary != equipmentId))
			return false;

		UnbindEquipment(equipmentId);
		var rootIndex = armIndices[0];
		armSlots[rootIndex].BoundWeapon = equipment;
		armSlots[rootIndex].otherHands = armIndices.Count - 1;
		for (var i = 1; i < armIndices.Count; i++)
			armSlots[armIndices[i]].boundAsSecondary = equipmentId;

		return true;
	}

	public int FindFreeArm(bool defaultToPrimary = true, Pawn countSoftReservationsPawn = null)
	{
		if (armSlots.Count < 1)
			return -1;

		var reservations = 0;
		if (countSoftReservationsPawn != null)
		{
			reservations += countSoftReservationsPawn.jobs.jobQueue.Count(x => x.job.def == JobDefOf.Equip);
			if (countSoftReservationsPawn.CurJobDef == JobDefOf.Equip)
				reservations++;
		}
		
		for (var i = 0; i < armSlots.Count; i++)
			if (!armSlots[i].isFilled)
			{
				if (reservations <= 0) 
					return i;
				reservations--;
			}
		
		return defaultToPrimary ? 0 : -1;
	}

	public bool AnyFreeArms(int nowTick = -1, int requiredArms = 1) => 
		armSlots.Count(arm => arm.boundAsSecondary == -1 &&
		                     (arm.reservationType == ReservationType.None || arm.untilTick <= nowTick)) >= requiredArms;

	public int FreeArms(int nowTick = -1) => armSlots.Count(arm => !arm.isFilled);

	public List<DualWieldArmSlot> GetArmsInReplacementOrder()
	{
		var nowTick = Find.TickManager.TicksGame;
		return armSlots
			.OrderBy(x => x.isFilled)
			.ThenBy(x => x.boundAsSecondary == -1 ? 0 : 1)
			.ThenBy(x => x.otherHands)
			.ThenBy(x => x.untilTick > nowTick ? x.untilTick : 0)
			.ToList();
	}
}