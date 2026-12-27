using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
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
}
