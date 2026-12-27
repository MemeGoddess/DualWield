using System.Collections;
using System.Linq;
using DevTools.Testing;
using DevTools.Testing.Utils;
using HarmonyLib;
using RimWorld;
using System.Reflection;
using DualWield.Extensions;
using DualWield.Storage;
using Verse;
using Verse.AI;

namespace DualWield.Tests;

[TestFixture(TestType.Playing)]
public class IssueRegressionTests
{
    private Pawn pawn;
    private Pawn? impid;
    private ThingWithComps gladius;
    private ThingWithComps autopistol;
    private ThingWithComps revolver;
    private readonly System.Collections.Generic.Dictionary<string, (bool existed, bool selected)> originalDualWield = new();
    private readonly System.Collections.Generic.Dictionary<string, (bool existed, bool selected)> originalTwoHand = new();

    [SetUp]
    public void Setup()
    {
        originalDualWield.Clear();
        originalTwoHand.Clear();
        var map = Find.CurrentMap;
        gladius = SpawnWeapon("MeleeWeapon_Gladius", map.Center + new IntVec3(4, 0, 0));
        autopistol = SpawnWeapon("Gun_Autopistol", map.Center + new IntVec3(8, 0, 0));
        revolver = SpawnWeapon("Gun_Revolver", map.Center + new IntVec3(12, 0, 0));

        pawn = PawnKindDefOf.Colonist
            .AsBuilder()
            .WithName("IssueRegression")
            .WithWorkMaxed(WorkTypeDefOf.Hunting)
            .Spawn();
    }

    [TearDown]
    public void TearDown()
    {
        pawn?.Destroy();
        impid?.Destroy();
    }

    private static ThingWithComps SpawnWeapon(string defName, IntVec3 position)
    {
        var weaponDef = ThingDef.Named(defName);
        var weapon = ThingMaker.MakeThing(weaponDef, GenStuff.DefaultStuffFor(weaponDef));
        return (ThingWithComps)GenSpawn.Spawn(weapon, position, Find.CurrentMap);
    }
}
