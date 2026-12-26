using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>The second half of what can be seen of ways of working that research opened.</summary>
public static partial class Observer
{
    /// <summary>What everybody else hears of a strike: that there was one, and about where.</summary>
    private static GroundStruck FromAfar(GroundStruck struck) => struck with
    {
        Side = SideId.Neutral,
        Building = EntityId.None,
        Position = new Vector3((float)SimMath.Round(struck.Position.X / struck.Within) * struck.Within, 0f, (float)SimMath.Round(struck.Position.Z / struck.Within) * struck.Within),
    };

    private static ValueList<WoundedView> WoundedFor(Match match, SideId? viewer)
    {
        List<WoundedView> wounded = [];
        foreach (UnitState unit in match.Wounded)
        {
            bool team = IsTeam(match, viewer, unit.Side);
            if (team || match.Fog.IsVisible(viewer!.Value, unit.Position))
            {
                EntityId fetcher = match.FetcherOf(unit.Id);
                bool isCarried = !unit.Hurt!.Bed.IsNone;
                wounded.Add(new WoundedView(unit.Id, unit.Side, unit.Definition, unit.Position, unit.Yaw, unit.Hurt.SecondsToLive, isCarried ? fetcher : EntityId.None, isCarried || (team && !fetcher.IsNone)));
            }
        }

        return wounded.Count == 0 ? [] : [.. wounded];
    }

    private static ValueList<BorderView> BordersFor(Match match, SideId? viewer)
    {
        List<BorderView> borders = [];
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            if (match.BorderOf(side) is { Count: > 0 } border)
            {
                borders.Add(new BorderView(side, [.. border], IsTeam(match, viewer, side) && match.IsBorderCrossed(side)));
            }
        }

        return borders.Count == 0 ? [] : [.. borders];
    }

    /// <summary>What the crew of a sounder does; only its own Team, for which <paramref name="team"/> is true, learns what it has heard.</summary>
    private static SoundingView? SoundingOf(Match match, BuildingState building, bool team) => match.SounderOf(building) is not SounderRecord sounder ? null
        : new SoundingView(building.KnowHow.Strikes, match.SoundingPercentOf(building, sounder), team && building.KnowHow.Digs is int digs ? digs : null, team ? [.. match.HeardFrom(building)] : []);

    private static KnowHowView SettlementOf(Match match, BuildingState building, KnowHowView view, bool team)
    {
        view = SoundingOf(match, building, team) is SoundingView sounding ? view with { Sounding = sounding } : view;
        view = match.ShowsRations(building) ? view with { Rations = match.RationStepOf(building.Side) } : view;
        view = building.KnowHow is { CellarPlaces: > 0 } cellar
            ? view with { CellarPlaces = cellar.CellarPlaces, DiggingSeconds = (int)SimMath.Ceiling(TickRate.SecondsOf(cellar.TicksDigging)), IsHatchShut = match.IsHatchShut(building) } : view;
        view = match.CaughtPercentOf(building) is int full ? view with { CaughtPercent = full, Caught = building.KnowHow.Caught } : view;
        view = match.PromisedAt(building.Id) is var (good, _) ? view with { Promised = good } : view;
        view = match.SecondsOfLevy(building.Side) is int levy && match.IsHq(building) ? view with { LevySeconds = levy } : view;
        view = match.ColonyOf(building.Side)?.Growth.Hq == building.Id ? view with { IsColony = true } : view;
        view = match.Definitions.GetBuilding(building.Definition).KnowHow?.Engine != null ? view with { Engine = new EngineView(match.CanPullAt(building), match.LeverOf(building.Side)) } : view;
        view = match.Definitions.GetBuilding(building.Definition).KnowHow?.Roof is RoofRecord roof ? view with { Roof = new RoofView(Match.IsWhole(building, roof), match.HasFullPower(building)) } : view;
        view = match.CropOf(building) is CropView crop ? view with { Crop = crop } : view;
        view = building.KnowHow.Posted > 0 ? view with { Posted = building.KnowHow.Posted } : view;
        return team && match.Definitions.GetBuilding(building.Definition).KnowHow?.Border != null && match.IsBorderCrossed(building.Side) ? view with { IsAlarmed = true } : view;
    }
}
