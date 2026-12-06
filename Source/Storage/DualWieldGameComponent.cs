using System;
using System.Collections.Generic;
using System.Linq;
using DualWield.Extensions;
using DualWield.Storage;
using RimWorld;
using UnityEngine;
using Verse;

namespace Tacticowl.DualWield;

public class DualWieldGameComponent : GameComponent
{

	private Dictionary<int, DualWieldPawnState> pawnStates = new Dictionary<int, DualWieldPawnState>();

	public DualWieldGameComponent(Game game)
	{
	}

	public override void ExposeData()
	{
		Scribe_Collections.Look(ref pawnStates, "pawnStates", LookMode.Value, LookMode.Deep);
		if (pawnStates == null)
		{
			pawnStates = new Dictionary<int, DualWieldPawnState>();
		}
	}

	public bool TryReserveArmForVerb(Verb verb)
	{
		if (!DualWieldUtility.TryGetManagedVerbData(verb, out var pawn, out var weapon))
			return false;

		var state = GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
		if (state.armSlots.Count == 0)
			return false;

		var nowTick = Find.TickManager?.TicksGame ?? 0;
		var armIndex = state.ResolveArmForEquipment(weapon, nowTick);
		if (armIndex < 0)
			return false;

		var arm = state.armSlots[armIndex];
		arm.Verb = verb;
		arm.untilTick = verb.WarmupTicksLeft + nowTick;
		return true;
	}
	
	public bool TryApplyCooldownFromStance(Pawn_StanceTracker tracker, ref Stance newStance)
	{
		if (tracker?.pawn == null)
			return false;
		
		var nowTick = Find.TickManager?.TicksGame ?? 0;
		if (newStance is Stance_Mobile mobile)
		{
			var mobileState = GetOrCreatePawnState(tracker.pawn);
			
			var smallestCooldown = int.MaxValue;
			Verb mobileVerb = null;
			LocalTargetInfo target = null;
			foreach (var mobileArm in mobileState.armSlots)
			{
				if (mobileArm.reservationType != ReservationType.None && mobileArm.untilTick <= nowTick)
				{
					mobileArm.Reset();
					continue;
				}
				// ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
				switch (mobileArm.reservationType)
				{
					case ReservationType.Warmup:
						mobileArm.Reset();
						break;
					case ReservationType.Cooldown:
						if (mobileArm.untilTick > nowTick && smallestCooldown > mobileArm.untilTick)
						{
							smallestCooldown = mobileArm.untilTick;
							mobileVerb = mobileArm.Verb;
							target = mobileArm.Target;
						}
						break;
				}
			}

			if (smallestCooldown != int.MaxValue) 
				newStance = new Stance_Cooldown(Mathf.Max(smallestCooldown - nowTick, 0), target, mobileVerb);
			return true;
		}
		
		if (newStance is not Stance_Busy busy)
			return false;

		var verb = busy.verb;
		
		if (verb == null)
			return false;

		if (verb is not Verb_LaunchProjectile)
			return false;

		if (!DualWieldUtility.TryGetManagedVerbData(verb, out var pawn, out var equipment))
			return false;

		if (pawn != tracker.pawn)
			return false;

		var state = GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
		if (state.armSlots.Count == 0)
			return false;

		var armIndex = state.FindBoundArmIndex(equipment.thingIDNumber);
		if (armIndex < 0)
			return false;
		var arm = state.armSlots[armIndex];
		
		// Shouldn't happen?
		if (arm.boundEquipmentThingId != equipment.thingIDNumber)
		{
			Log.Error("Tried to use a verb not assigned to arm");
			return false;
		}
		
		switch (busy)
		{
			case Stance_Warmup warmup:
				if(warmup.verb != null)
					arm.ApplyWarmup(warmup, Mathf.Max(nowTick, state.armSlots.Max(x => x.warmupTick) + 5));
				break;
			case Stance_Cooldown cooldown:
				arm.ApplyCooldown(cooldown, nowTick);
				break;
			default:
				Log.ErrorOnce($"Unknown stance type of '{newStance.GetType().Name}", newStance.GetType().GetHashCode());
				break;
		}

		// Dangling verbs?
		foreach (var possibleArm in state.armSlots)
		{
			if(possibleArm.reservationType != ReservationType.None && possibleArm.untilTick + 25 < nowTick)
				possibleArm.Reset();
		}

		var nextArm = state.armSlots
			.OrderBy(x => x.reservationType)
			.ThenBy(x => x.untilTick)
			.FirstOrDefault();
		
		// Shouldn't happen?
		if (nextArm is null || nextArm.reservationType == ReservationType.None)
		{
			Log.ErrorOnce("Couldn't find next arm to use", 34586972);
			return false;
		}

		// ReSharper disable once SwitchStatementHandlesSomeKnownEnumValuesWithDefault
		switch (nextArm.reservationType)
		{
			case ReservationType.Warmup:
				if (newStance is not Stance_Warmup warmup)
				{
					newStance = new Stance_Warmup(nextArm.untilTick - nowTick, nextArm.Target, nextArm.Verb);
				}
				else
				{
					warmup.verb = nextArm.Verb;
					warmup.ticksLeft = nextArm.untilTick - nowTick;
					warmup.focusTarg = nextArm.Target;
				}
				break;
			case ReservationType.Cooldown:
				if (newStance is not Stance_Cooldown cooldown)
					newStance = new Stance_Cooldown(nextArm.untilTick - nowTick, nextArm.Target, nextArm.Verb);
				else
				{
					cooldown.verb = nextArm.Verb;
					cooldown.ticksLeft = nextArm.untilTick - nowTick;
					cooldown.focusTarg = nextArm.Target;
				}
				break;
			default:
				throw new ArgumentOutOfRangeException();
		}
		
		return true;
	}



	public void ClearReservationForVerb(Verb verb)
	{
		if (verb == null || !DualWieldUtility.TryGetManagedVerbData(verb, out var pawn, out var weapon))
			return;
		
		var state = GetOrCreatePawnState(pawn);
		var armIndex = state.FindBoundArmIndex(weapon.thingIDNumber);
		if (armIndex == -1)
			return;

		var arm = state.armSlots[armIndex];
		arm.Reset();
	}

	public void NotifyEquipmentLost(Verb verb)
	{
		if (!DualWieldUtility.TryGetManagedVerbData(verb, out var pawn, out var weapon))
			return;
		
		var state = GetOrCreatePawnState(pawn);
		state.UnbindEquipment(weapon.thingIDNumber);
	}

	public void NotifyLimbLost(Pawn pawn, BodyPartRecord part)
	{
		var state = GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
	}

	public void TryFinalizeEquip(Pawn pawn, ThingWithComps weapon)
	{
		if (pawn == null || weapon == null)
			return;

		var state = GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
		if (state.armSlots.Count == 0)
			return;
		
		state.ResolveArmForEquipment(weapon, Find.TickManager?.TicksGame ?? 0);
	}

	public bool CanEquipAsOffhand(Pawn pawn, ThingWithComps equipment, out string reason)
	{
		reason = null;
		if (pawn?.equipment == null || equipment == null)
		{
			reason = "Invalid pawn or weapon.";
			return false;
		}

		var state = GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
		if (equipment.def.equipmentType != EquipmentType.Primary)
		{
			reason = "This item cannot be equipped as a weapon.";
			return false;
		}

		if (state.FreeArms() < equipment.ArmsRequired())
		{
			reason = "Not enough free arms.";
			return false;
		}

		if (pawn.equipment.Contains(equipment))
		{
			reason = "Already equipped.";
			return false;
		}

		return true;
	}

	public bool TryGetReadyRangedVerb(Pawn pawn, Thing target, bool allowManualCastWeapons, out Verb verb)
	{
		verb = null;
		if (pawn?.equipment == null || target == null)
			return false;

		var state = GetOrCreatePawnState(pawn);
		state.RefreshFromPawn(pawn);
		if (state.armSlots.Count == 0)
			return false;

		var nowTick = Find.TickManager?.TicksGame ?? 0;
		var equipment = pawn.equipment.AllEquipmentListForReading;
		if(!state.AnyFreeArms(nowTick))
			return false;
		
		foreach (var weapon in equipment)
		{
			var comp = weapon.GetComp<CompEquippable>();
			if (comp == null)
				continue;
			
			if (!state.CanResolveArmForEquipment(weapon, nowTick))
				continue;

			var verbs = comp.AllVerbs;
			foreach (var candidate in verbs)
			{
				if (candidate == null || candidate.verbProps.IsMeleeAttack)
					continue;
				if (!candidate.Available())
					continue;
				if (candidate.verbProps.onlyManualCast && 
				    !((pawn.CurJob != null && pawn.CurJob.def != JobDefOf.Wait_Combat) || allowManualCastWeapons))
					continue;
				if (!candidate.CanHitTarget(target))
					continue;

				verb = candidate;
				return true;
			}
		}

		return false;
	}

	public DualWieldPawnState GetOrCreatePawnState(Pawn pawn)
	{
		var pawnThingId = pawn.thingIDNumber;
		if (!pawnStates.TryGetValue(pawnThingId, out var state))
		{
			state = new DualWieldPawnState();
			pawnStates[pawnThingId] = state;
			state.RefreshFromPawn(pawn);
		}
		return state;
	}
}
