using System.Collections;
using System.Linq;
using DevTools.Testing;
using DevTools.Testing.Utils;
using RimWorld;
using Verse;
using Verse.AI;

namespace DualWield.Tests;

[TestFixture(TestType.Playing)]
public class DualWielding
{
    private Pawn pawn;
    private ThingWithComps revolver, smg;

    // [OneTimeSetUp]
    // public void OneTimeSetup() => 
    //     Tweaker.SuperFast = true;
    //
    // [OneTimeTearDown]
    // public void OneTimeTearDown() => 
    //     Tweaker.SuperFast = false;

    [SetUp]
    public void Setup()
    {
        var map = Find.CurrentMap;
        revolver = (ThingWithComps)GenSpawn.Spawn(ThingDef.Named("Gun_Revolver"), map.Center + new IntVec3(4, 0, 0),
            map);
        smg = (ThingWithComps)GenSpawn.Spawn(ThingDef.Named("Gun_MachinePistol"),  map.Center + new IntVec3(8, 0 ,0 ), map);

        pawn = PawnKindDefOf.Colonist
            .AsBuilder()
            .WithName("Gunslinger")
            .WithWorkMaxed(WorkTypeDefOf.Hunting)
            .Spawn();
        
        pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Equip, revolver), JobTag.Misc);
        pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DW_DefOff.DW_EquipOffhand, smg), JobTag.Misc, requestQueueing: true);
    }

    [TearDown]
    public void TearDown()
    {
        pawn.Destroy();
    }

    [Test]
    public IEnumerator Verify()
    {
        yield return pawn.WaitJob(JobDefOf.Equip);
        yield return pawn.WaitJob(DW_DefOff.DW_EquipOffhand);
        Expect.AreEqual(revolver, pawn.equipment.Primary, "Another weapon was returned for Primary");
        Expect.IsTrue(pawn.equipment.Contains(smg), "Pawn isn't wielding SMG");
    }
}