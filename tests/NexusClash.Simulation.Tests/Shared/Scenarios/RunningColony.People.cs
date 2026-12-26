using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>What the people of a colony live by: food that Carts bring to the workshops by the HQ, beds, and places for a Storm. Robots get Maintenance Kits instead of food.</summary>
internal static partial class RunningColony
{
    private const int Houses = 12;

    private static readonly (float X, float Z)[] _rodsAlongPylons = [(13.5f, -2f), (22.5f, -2f), (36.5f, -2f), (-13.5f, -2f), (-22.5f, -2f), (-36.5f, -2f)];

    private sealed partial class Ground
    {
        /// <summary>Adds what feeds or mends everybody, and lines for what that takes to and from <paramref name="near"/> and <paramref name="far"/>.</summary>
        public void AddLiving(EntityId near, EntityId far, Trade trade, bool isLiving, bool hasPower)
        {
            EntityId hq = match.StartingHqOf(side);
            for (int i = 0; i < 3; i++)
            {
                Add("shelter", (i - 1) * 6f, -15f);
            }

            // Lightning splits trees and breaks Generators and Pylons where no rod stands beside them.
            foreach ((float x, float z) in trade.HasSawdust ? ((float, float)[])[(-Out - 6f, 15.5f), (3.5f, -9.5f), .. hasPower ? _rodsAlongPylons : []] : [])
            {
                Add("lightning_rod", x, z);
            }

            if (!isLiving)
            {
                DefinitionId kits = new("maintenance_kits");
                match.Submit(side, MatchOrder.SwitchRecipe(side, Add("munitions_factory", -7f, -7f), kits));
                if (hasPower)
                {
                    // One makes as many kits as 48 Robots use up, but not in a Storm.
                    match.Submit(side, MatchOrder.SwitchRecipe(side, Add("munitions_factory", 0f, 11.5f), kits));
                    Add("pylon", 3.5f, 6.5f);
                    Add("pylon", 3.5f, 9.5f);
                }

                AddLine(hq, near, kits.Value);
                AddLine(hq, far, kits.Value);

                // For those who are at a Charging Station.
                Spawn(hq, 8);
                return;
            }

            // A Settlement became a Town with better homes; without a stove a Town's people miss a comfort and a need, and walk out in every cycle.
            bool isTown = match.TierOf(side)?.Needs.Any(need => need.Kind == TierNeedKind.UpgradedHouses) == true;
            for (int i = 0; i < Houses; i++)
            {
                EntityId house = Add("house", (i % 6 * 5f) - 12.5f, i < 6 ? 14f : 19f);
                if (isTown)
                {
                    match.GetBuilding(house).Works.Begin(UpgradeKind.Stove, 0);
                }
            }

            if (trade.HasSawdust)
            {
                AddStation("berries", -Out, isBehind: true);
                AddLine(near, hq, "berries");
                Crew(Add("cookhouse", -7f, -7f));
                return;
            }

            // On the Mineral Planet a paste of salt and water, and the water is ice.
            AddStation("salt", -Out, isBehind: true);
            AddLine(near, hq, "salt");
            AddStation("ice", Out, isBehind: true);
            AddGenerator(trade.Fuel, Out + 11.5f, 1.5f);
            Add("pylon", Out + 9.5f, 1.5f);
            EntityId melter = Add("ice_melter", Out + 7f, 0f);
            match.Submit(side, MatchOrder.SwitchRecipe(side, melter, new DefinitionId("ice_melter_power")));
            Crew(melter);
            AddLine(far, hq, "water");
            Crew(Add("paste_vats", -7f, -7f));
        }
    }

    /// <summary>Whoever leads a colony: rings the bell a minute before a Storm, switches the power off while a Flare is on, and has the HQ grow into the next Tier as soon as that has what it needs.</summary>
    private sealed class Elder : IOrderSource
    {
        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks || match.Tick % (5 * TickRate.TicksPerSecond) != 0)
            {
                return;
            }

            foreach (BuildingState hq in match.Buildings.Where(building => building.Id == match.StartingHqOf(building.Side)))
            {
                if (match.SecondsToStorm is > 0f and <= 60f && match.PhaseFor(hq.Side) != WeatherPhase.Calm && !match.IsBellOn(hq.Side))
                {
                    sink.Submit(hq.Side, MatchOrder.Bell(hq.Side, rings: true));
                }

                // A Flare burns out whatever network runs.
                if (match.HasSurges && match.IsOverloading != match.IsSwitchedOff(hq.Side))
                {
                    sink.Submit(hq.Side, MatchOrder.SwitchPower(hq.Side, match.IsSwitchedOff(hq.Side)));
                }

                if (match.PhaseFor(hq.Side) == WeatherPhase.Calm && match.Tick % (30 * TickRate.TicksPerSecond) == 0)
                {
                    sink.Submit(hq.Side, MatchOrder.StartUpgrade(hq.Side, hq.Id));
                }
            }
        }
    }
}
