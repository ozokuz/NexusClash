using NexusClash.Simulation;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>The Bot Deconstructs a Resource Station once no Deposit is left in its range; it never Demolishes.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BotDepletedStationTests
{
    private const int TicksPerFrame = TickRate.TicksPerSecond;

    [TestCase]
    public async Task TheBotDeconstructsAStationWhoseDepositsRanOut()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "BotDepletedStation" });
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene());
        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            match.SimulationSpeed = 0f; // Driven by RunTicks below.
            List<AppliedOrder> recorded = new();
            match.OrderRecorded += recorded.Add;

            Building? station = null;
            for (int second = 0; second < 180 && station == null; second++)
            {
                match.RunTicks(TicksPerFrame);
                station = FindOperational(match.GetSide(SideId.Orange), BuildingType.WoodStation);
                await runner.SimulateFrames(1);
            }

            AssertThat(station).OverrideFailureMessage("The Bot never finished a Wood Station").IsNotNull();
            int stationId = station!.Id.Value;
            float range = match.Config!.ResourceStationDepositRange;
            foreach (Deposit deposit in match.Deposits)
            {
                if (deposit.ResourceType == RawResourceType.Wood
                    && FlatDistance(deposit.GlobalPosition, station.GlobalPosition) <= range)
                {
                    deposit.Extract(deposit.RemainingYield);
                }
            }

            bool removed = false;
            for (int second = 0; second < 60 && !removed; second++)
            {
                match.RunTicks(TicksPerFrame);
                removed = !GodotObject.IsInstanceValid(station) || !match.GetSide(SideId.Orange).Buildings.Contains(station);
                await runner.SimulateFrames(1);
            }

            AssertThat(removed).OverrideFailureMessage("The depleted Wood Station still stands").IsTrue();
            AssertThat(recorded.Exists(r => r.Phase == MatchOrderPhase.Bots
                && r.Order.Kind == MatchOrderKind.Deconstruct
                && r.Order.Target == stationId)).IsTrue();
            AssertThat(recorded.Exists(r => r.Order.Kind == MatchOrderKind.Demolish)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    /// <summary>The Bot's operational station as the match holds it: Cyan's view of the scene does not see the Bot's buildings.</summary>
    private static Building? FindOperational(SideState side, BuildingType type)
    {
        foreach (Building b in side.Buildings)
        {
            if (b != null && GodotObject.IsInstanceValid(b) && b.Type == type
                && b.BoundState is { IsAlive: true, IsUnderConstruction: false, IsDeconstructing: false })
            {
                return b;
            }
        }

        return null;
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
}
