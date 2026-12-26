using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DevTools.Testing;
using DevTools.Testing.Utils;
using RimWorld;
using Verse;
using Verse.AI;

namespace DualWield.Tests;

[TestFixture(TestType.Playing)]
public class FloatMenuOptionProviderTests
{
    private Pawn pawn = null!;
    private Thing apparel = null!;
    private ThingWithComps firstRevolver = null!;
    private ThingWithComps secondRevolver = null!;

    [SetUp]
    public void Setup()
    {
        var map = Find.CurrentMap;
        pawn = PawnKindDefOf.Colonist
            .AsBuilder()
            .WithName("FloatMenuOptionProvider")
            .WithWorkMaxed(WorkTypeDefOf.Hunting)
            .Spawn();

        apparel = SpawnApparel(map.Center + IntVec3.East, map);

        // Keep the first equip job in progress for the five-tick observation window.
        firstRevolver = SpawnRevolver(map.Center + new IntVec3(24, 0, 0), map);
        secondRevolver = SpawnRevolver(map.Center + new IntVec3(26, 0, 0), map);
    }

    [TearDown]
    public void TearDown()
    {
        pawn?.Destroy();
        if (apparel != null && !apparel.Destroyed)
            apparel.Destroy();
        firstRevolver?.Destroy();
        secondRevolver?.Destroy();
    }

    [Test]
    public IEnumerator OffersDifferentArmForNextWeaponWhileFirstEquipJobIsInProgress()
    {
        var firstOption = GetEquipOption(firstRevolver);
        Expect.IsTrue(firstOption?.action != null, "The first revolver should have an enabled Equip option.");
        // Retain the pre-order label as the baseline; defer label assertions until all jobs are queued.
        var firstOptionLabel = firstOption!.Label;

        // Choose the real vanilla provider option so its action orders JobDefOf.Equip.
        firstOption.action!();

        // Queue apparel behind the active equip job. It should not reserve a weapon arm.
        pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Wear, apparel), JobTag.Misc, requestQueueing: true);
        yield return new WaitTicks(5);

        Expect.AreEqual(JobDefOf.Equip, pawn.CurJob?.def,
            "The first revolver's equip job should still be running during the observation.");
        Expect.IsTrue(pawn.jobs.jobQueue.Any(queuedJob => queuedJob.job.def == JobDefOf.Wear),
            "The apparel Wear job should remain queued while checking weapon-arm reservations.");
        Expect.IsFalse(pawn.equipment.Contains(firstRevolver),
            "The first revolver should not be equipped yet; its pending job must be the only reason to reserve an arm.");
        Expect.IsTrue(firstOptionLabel.EndsWith("Left arm"),
            "The original option should have offered the first arm before any jobs were ordered.");

        var secondOption = GetEquipOption(secondRevolver);
        Expect.IsTrue(secondOption != null, "The second revolver should have an Equip option.");
        Expect.AreNotEqual(firstOptionLabel, secondOption!.Label,
            "The second revolver should offer a different arm while the first equip job is underway.");
    }

    private FloatMenuOption? GetEquipOption(ThingWithComps weapon)
    {
        var context = new FloatMenuContext(
            new List<Pawn> { pawn },
            weapon.DrawPos,
            Find.CurrentMap);

        // GetOptionsFor dispatches through the patched GetSingleOptionFor implementation.
        return new FloatMenuOptionProvider_Equip().GetOptionsFor(weapon, context).FirstOrDefault();
    }

    private static ThingWithComps SpawnRevolver(IntVec3 position, Map map)
    {
        var revolverDef = ThingDef.Named("Gun_Revolver");
        var revolver = ThingMaker.MakeThing(revolverDef, GenStuff.DefaultStuffFor(revolverDef));
        return (ThingWithComps)GenSpawn.Spawn(revolver, position, map);
    }

    private static Thing SpawnApparel(IntVec3 position, Map map)
    {
        var apparelDef = ThingDef.Named("Apparel_CowboyHat");
        var apparel = ThingMaker.MakeThing(apparelDef, GenStuff.DefaultStuffFor(apparelDef));
        return GenSpawn.Spawn(apparel, position, map);
    }
}
