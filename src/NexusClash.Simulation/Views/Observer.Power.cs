using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Views;

/// <summary>What a viewer knows of power: lamps and fires for everyone who sees them, numbers for their own Team.</summary>
public static partial class Observer
{
    private static PowerTotalsView? PowerTotalsOf(Match match, SideId side) => match.Mode.Power == null ? null : TotalsOf(match.PowerOf(side)) with { IsSwitchedOff = match.IsSwitchedOff(side) };

    private static PowerTotalsView TotalsOf(PowerBalance balance) =>
        new((int)balance.Made, (int)balance.Wanted, (int)balance.Used, (int)(balance.Stored / TickRate.TicksPerSecond), (int)(balance.Room / TickRate.TicksPerSecond));

    /// <summary>The power of a building the viewer sees; null for one that has nothing to do with any, and in a mode without it.</summary>
    private static BuildingPowerView? PowerOf(Match match, BuildingState building, bool team)
    {
        if (match.Mode.Power is not PowerRecord rules || building.Side == SideId.Neutral || building.IsUnderConstruction)
        {
            return null;
        }

        BuildingPowerRecord? power = match.Definitions.GetBuilding(building.Definition).Power;
        int uses = match.PowerUseOf(building).Amount;
        if (power == null && uses == 0)
        {
            return null;
        }

        PowerState state = building.Power;
        PowerIsland? island = match.PowerNetworkOf(building.Side).IslandOf(building.Id);
        PowerBalance? balance = island == null ? null : match.ShownBalanceOf(island);
        bool isAlive = balance is { } there && there.Made + there.Stored > 0;
        PowerLook look = uses > 0 ? (state.Share >= PowerState.Full ? PowerLook.On : state.Share > 0 ? PowerLook.Dim : PowerLook.Dark)
            : match.MakesPower(building) && power is { Makes: > 0 } ? PowerLook.On
            : isAlive && power is not { Makes: > 0 } ? PowerLook.On
            : PowerLook.Dark;
        int room = power?.Stores ?? 0;
        int stored = state.Charge / TickRate.TicksPerSecond;
        return new BuildingPowerView(look, state.IsLit, room == 0 ? 0 : (int)(100L * stored / room))
        {
            Detail = team
                ? new BuildingPowerDetail(
                    state.Circuit, uses, state.Share * 100 / PowerState.Full, uses > 0 && match.NeedsPower(building), power?.Makes ?? 0, stored, room,
                    balance is { } hangs ? TotalsOf(hangs) : null, state.IsCold ? ColdStartOf(match, building, rules) : null)
                : null,
        };
    }

    private static ColdStartView ColdStartOf(Match match, BuildingState generator, PowerRecord rules)
    {
        int there = match.CountAtWheel(generator, withComing: false);
        return new ColdStartView(
            there, match.CountAtWheel(generator, withComing: true) - there, SimMath.Max(0f, rules.WheelSeconds - TickRate.SecondsOf(generator.Power.WheelTicks)));
    }
}
