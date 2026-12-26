using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Robots with little left in their batteries, in the matches of <see cref="TestColonies"/> between two Clankers.</summary>
internal static class TestBatteries
{
    public static readonly DefinitionId Station = new("charging_station");

    public static EntityId Robot(Match match, float x, float z, int perMille = 1000, SideId side = SideId.Cyan)
    {
        EntityId robot = match.SpawnUnit(side, StageScenarios.CombatRobot, new Vector3(x, 0f, z));
        SetCharge(match, robot, perMille);
        return robot;
    }

    public static UnitState Unit(Match match, EntityId id) => match.Units.Single(unit => unit.Id == id);

    public static BatteryState Of(Match match, EntityId robot) => Unit(match, robot).Battery!;

    /// <summary>Leaves so many thousandths of its battery; with 0 it goes flat in the next tick.</summary>
    public static void SetCharge(Match match, EntityId robot, int perMille)
    {
        BatteryState battery = Of(match, robot);
        battery.Charge = SimMath.Max(1, (int)((long)battery.Full * perMille / 1000));
    }

    /// <summary>It goes flat where it stands.</summary>
    public static void Drain(Match match, params EntityId[] robots)
    {
        foreach (EntityId robot in robots)
        {
            SetCharge(match, robot, 0);
        }

        TestMatches.RunTicks(match, 1);
    }

    /// <summary>Runs <paramref name="seconds"/> and returns what happened in them.</summary>
    public static List<TickEvent> Watch(Match match, float seconds)
    {
        List<TickEvent> events = [];
        for (int i = 0; i < seconds * TickRate.TicksPerSecond; i++)
        {
            events.AddRange(ScenarioKeyframes.Step(match).Events);
        }

        return events;
    }
}
