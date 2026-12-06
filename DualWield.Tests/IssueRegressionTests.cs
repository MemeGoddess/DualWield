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

    [Test]
    public IEnumerator ImpidCanCastFireSpew()
    {
        var map = Find.CurrentMap;

        // Impid is a xenotype in 1.7, so applying it to a generated humanlike pawn grants its FireSpew gene.
        var impidPawn = PawnKindDefOf.Colonist
            .AsBuilder()
            .WithLocation(map.Center + new IntVec3(-6, 0, 10))
            .WithModifer(generatedPawn => generatedPawn.genes.SetXenotype(DefDatabase<XenotypeDef>.GetNamed("Impid")))
            .Spawn();
        impid = impidPawn;

        var fireSpew = impidPawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("FireSpew"));
        Expect.IsNotNull(fireSpew, "An Impid should have the FireSpew ability.");
        Expect.IsTrue(fireSpew.CanCast, "An Impid's FireSpew ability should be ready to cast.");

        var target = new LocalTargetInfo(map.Center + new IntVec3(0, 0, 10));
        Expect.IsTrue(fireSpew.verb.TryStartCastOn(target),
            "An Impid's FireSpew verb should successfully start casting at a nearby cell.");

        yield return new WaitTicks(10);

        // FireSpew has a 60-tick base warmup; wait for its actual activation rather than mistaking warmup for failure.
        yield return new WaitUntilTimeout(() => fireSpew.OnCooldown, 120);
        Expect.IsTrue(fireSpew.OnCooldown,
            "FireSpew should enter cooldown after the cast finishes, proving the ability activated.");
    }

    private static ThingWithComps SpawnWeapon(string defName, IntVec3 position)
    {
        var weaponDef = ThingDef.Named(defName);
        var weapon = ThingMaker.MakeThing(weaponDef, GenStuff.DefaultStuffFor(weaponDef));
        return (ThingWithComps)GenSpawn.Spawn(weapon, position, Find.CurrentMap);
    }
}
