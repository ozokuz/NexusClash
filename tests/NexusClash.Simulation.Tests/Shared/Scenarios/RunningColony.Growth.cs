using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

internal static partial class RunningColony
{
    /// <summary>
    /// An Outpost of <paramref name="faction"/> with only what an Outpost may build, meals and beds for everybody and places for everybody in Storms. Whoever plays it rings the bell in each Omen
    /// and starts the upgrade of the HQ; the Bill it makes and gathers itself.
    /// </summary>
    public static ScenarioBuilder Outpost(DefinitionId world, DefinitionId faction) => Begin(world, faction, faction == Clankers ? Elarans : Clankers).AtTier(SideId.Cyan, LongTiers.Outpost)
        .WithStep(match => SettleOutpost(match, SideId.Cyan, world))
        .WithStep(match => AddHq(match, SideId.Orange))
        .WithDriver(() => new Mayor());

    private static void SettleOutpost(Match match, SideId side, DefinitionId world)
    {
        Trade trade = TradeOf(world);
        Ground ground = new(match, side, match.GetBuilding(AddHq(match, side)).Position);
        bool isLiving = match.FactionOf(side).Power == null;
        EntityId near = ground.Add("depot", -Out, 1f);
        EntityId hq = match.StartingHqOf(side);
        foreach ((string shop, float x, float z) in new[] { (trade.Planks, 7f, 0f), (isLiving ? "smelter" : "metal_factory", -7f, 0f), ("toolmaker", 7f, 7f), (trade.Planks, 7f, -7f) })
        {
            EntityId built = ground.Add(shop, x, z);
            if (shop is "smelter" or "metal_factory")
            {
                match.Submit(side, MatchOrder.SwitchRecipe(side, built, new DefinitionId($"{shop}_{trade.Fuel}")));
            }

            if (isLiving)
            {
                ground.Crew(built);
            }
        }

        ground.Gather(near, -Out, trade.Near);
        ground.Gather(hq, 10f, ["ore", trade.Fuel]);
        ground.LayRoads(hasRails: false);
        foreach (string good in trade.Near)
        {
            match.AddLine(side, near, hq, new DefinitionId(good), back: null, 1);
            match.AddCart(side, near);
            ground.Spawn(near, 1);
        }

        foreach ((float x, float z) in new[] { (0f, 9f), (4f, 9f), (-Out + 7f, 1f) })
        {
            ground.Add("shelter", x, z);
        }

        foreach ((EntityId depot, int haulers) in new[] { (hq, 6), (near, 2) })
        {
            match.Stores!.At(depot)!.Haulers = haulers;
            ground.Spawn(depot, haulers);
        }

        // A bed for everybody who sleeps.
        if (match.Definitions.Buildings.FirstOrDefault(building => building.Housing > 0 && !building.IsHq && match.FactionOf(side).Buildings.Contains(building.Id)) is BuildingRecord home)
        {
            for (int i = 0; i < 12; i++)
            {
                ground.Add(home.Id.Value, -22f + (i * 4f), -14f);
            }
        }

        EntityId granary = ground.Add("granary", 0f, -7f);
        match.StageGoods(granary, StoreRole.Larder, [new GoodAmount(new DefinitionId("rations"), 200)]);
    }

    /// <summary>Plays <see cref="Outpost"/>: the bell in the Omen, and the upgrade as soon as there is one. The all-clear comes with the end of the Storm.</summary>
    private sealed class Mayor : IOrderSource
    {
        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            const SideId side = SideId.Cyan;
            if (phase != MatchOrderPhase.BetweenTicks || match.Tick % TickRate.TicksPerSecond != 0)
            {
                return;
            }

            if (match.Weather!.Phase == WeatherPhase.Omen && match.Weather.TicksLeft < 45 * TickRate.TicksPerSecond && !match.IsBellOn(side))
            {
                sink.Submit(side, MatchOrder.Bell(side, rings: true));
            }

            if (match.Tick == 10 * TickRate.TicksPerSecond)
            {
                sink.Submit(side, MatchOrder.StartUpgrade(side, match.StartingHqOf(side)));
            }
        }
    }
}
