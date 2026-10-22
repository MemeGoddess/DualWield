using DevTools.Testing;
using DevTools.Testing.Utils;
using RimWorld;
using Verse;
using Verse.AI;

namespace DualWield.Tests;

[Quickstart("DualWield")]
public class Quickstart
{
    private Pawn pawn;
    private ThingWithComps revolver, smg;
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
}