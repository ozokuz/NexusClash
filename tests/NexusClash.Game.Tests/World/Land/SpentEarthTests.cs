using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.World.Environments;
using NexusClash.World.Land;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Land;

[TestSuite]
[RequireGodotRuntime]
public sealed class SpentEarthTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase("forest_world")]
    [TestCase("mineral_planet")]
    public void EarthIsBareOnlyWhereTheViewerSawADepositUsedUpAndNoLongerBeforeThat(string world)
    {
        MatchController match = LandMatch.Start(out _host, world: world);
        SpentEarth earth = LandMatch.Find<SpentEarth>(_host!);
        DepositView seen = match.LastView!.Deposits.First(deposit => deposit.IsVisible);
        DepositState unseen = match.Simulation!.Deposits.First(deposit => match.LastView.Deposits.All(known => known.Id != deposit.Id));
        SimulationKeyframe before = match.CaptureKeyframe();

        match.Simulation.ExtractFromDeposit(seen.Id, seen.MaxYield);
        match.Simulation.ExtractFromDeposit(unseen.Id, unseen.MaxYield);
        match.RunTicks(2);
        AssertThat(earth.Shown.SequenceEqual([LandMatch.Flat(seen.Position)])).IsTrue();

        match.RestoreKeyframe(before);
        match.RunTicks(1);
        AssertThat(earth.Shown.Count).IsEqual(0);
    }

    /// <summary>What is drawn again round a used-up Deposit is all that changes there, or its bare earth would end in a straight line until the next match.</summary>
    [TestCase]
    public void AllThatChangesRoundASpentSpotIsDrawnAgain()
    {
        MatchController match = LandMatch.Start(out _host);
        GeneratedMap map = match.Map!;
        LandLook look = match.Config!.PlayedEnvironment.Look!.Land!;
        int seed = LandPlan.SeedOf(map);
        LandTops tops = new(map, look, new CliffLine(map.Terrain, seed), new LandPalette(look, seed), seed);
        Rect2I all = new(0, 0, map.Terrain.CellsX, map.Terrain.CellsZ);
        Facets drawn = new();
        tops.AddTo(drawn, all);
        byte[] before = drawn.ColourBytes();
        byte[] patched = [.. before];
        foreach (Vector2 spot in map.Clusters.SelectMany(cluster => cluster.Deposits).Select(LandMatch.Flat).Take(40))
        {
            tops.SetSpent(spot, true);
            foreach ((_, int first, Facets again) in tops.Redraw(spot))
            {
                byte[] colours = again.ColourBytes();
                colours.CopyTo(patched, first * (colours.Length / again.Count));
            }
        }

        Facets whole = new();
        tops.AddTo(whole, all);
        AssertThat(patched.SequenceEqual(before)).IsFalse();
        AssertThat(patched.SequenceEqual(whole.ColourBytes())).IsTrue();
    }
}
