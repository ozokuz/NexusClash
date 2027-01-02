using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Works out what each building gives its Workers to do, one that stands as well as one that doesn't yet.</summary>
internal static class JobBook
{
    /// <summary>At how many pieces of a fill the Workers of one Station are at a time, at most, as far as the Bot reckons. It has room for as many Workers as a good Cluster.</summary>
    private const int PiecesAtOnce = 5;

    /// <summary>The jobs in the finished buildings of <paramref name="home"/>; with <paramref name="planned"/> also in those that are being built or made Bigger.</summary>
    public static void AddJobs(BusinessWorld world, OwnBase home, bool planned, List<Job> jobs)
    {
        foreach (BuildingState building in home.Buildings)
        {
            if (building.IsDeconstructing || (!planned && (building.IsUnderConstruction || building.Works.IsClosed)))
            {
                continue;
            }

            int times = building.Works.IsBigger || (planned && building.Works.IsEnlarged) ? world.Economy.Bigger?.Times ?? 1 : 1;
            double speed = planned ? 1d : world.Sight.SpeedOf(building.Id);
            if (speed > 0d && JobIn(world, home, building, times, null) is Job job)
            {
                jobs.Add(speed == 1d ? job : job.At(speed));
            }
        }
    }

    /// <summary>The job in <paramref name="building"/> when it takes in and puts out <paramref name="times"/> as much, by <paramref name="recipe"/> or else the one it runs. Null when nobody can earn anything there.</summary>
    public static Job? JobIn(BusinessWorld world, OwnBase home, BuildingState building, int times, FactoryRecipeRecord? recipe)
    {
        BuildingRecord record = home.RecordOf(building);
        double freight = BusinessWorld.ToDouble(world.Match.FreightOf(building.Id));
        if (record.StationGood != null)
        {
            return StationJob(world, home, building.Id, record, building.Position, freight, times);
        }

        recipe ??= world.Wanted.TryGetValue(building.Id, out FactoryRecipeRecord? wanted) ? wanted : building.IsUnderConstruction && building.AutomaticFactory?.Recipe == null ? FirstRecipe(world, record) : world.Match.ActiveRecipeOf(building);
        if (!record.IsAutomaticFactory || recipe == null)
        {
            return null;
        }

        double pace = world.Match.IsSmoked(building) ? 1d - (world.Economy.Neighbourhood!.SmokeSlowsPerMille / 1000d) : 1d;
        return FactoryJob(world, home, building.Id, record, recipe, freight, pace, times, world.Match.GoodNeighboursOf(building));
    }

    /// <summary>The job in a <paramref name="record"/> that runs <paramref name="recipe"/>.</summary>
    public static Job? FactoryJob(
        BusinessWorld world, OwnBase home, EntityId building, BuildingRecord record, FactoryRecipeRecord recipe, double freight, double pace, int times, ValueList<GoodNeighbour> neighbours)
    {
        CrewRecord? crew = world.Match.Definitions.CrewOf(home.Faction, record.Id) ?? (building.IsNone ? null : world.Match.CrewOf(world.Match.GetBuilding(building)));
        double each = 1d;
        int most = 1;
        bool runsItself = crew == null || (!building.IsNone && world.Match.RunsByItself(world.Match.GetBuilding(building)));
        if (!runsItself)
        {
            if (home.Workers.Count == 0 || world.Match.Definitions.CrewMemberOf(home.Faction, record, home.Workers[0].Definition) is not CrewMemberRecord member)
            {
                return null;
            }

            each = member.Speed;
            most = record.Places;
        }

        double cycles = 60d / recipe.CycleSeconds * times * pace * each;
        List<Pace> paces = new(recipe.Inputs.Count + recipe.Outputs.Count);
        double moved = 0d;
        foreach (GoodAmount input in world.Match.InputsOf(home.Side, recipe))
        {
            double share = 1d;
            foreach (GoodNeighbour neighbour in neighbours)
            {
                share = neighbour.Good == input.Good ? 1d - (1d / world.Economy.Neighbourhood!.FreeBatchEvery) : share;
            }

            int index = world.Outlook.IndexOf(input.Good);
            if (index < 0)
            {
                return null;
            }

            Add(StandInFor(world, input.Good, index), -input.Amount * cycles * share);
        }

        foreach (GoodAmount output in recipe.Outputs)
        {
            int index = world.Outlook.IndexOf(output.Good);
            moved += output.Amount * cycles;
            if (index >= 0)
            {
                paces.Add(new Pace(index, output.Amount * cycles));
            }
        }

        return new Job(home.Side, building, paces, freight * moved, most, runsItself) { HasCrew = crew != null };

        void Add(int good, double perMinute)
        {
            int known = paces.FindIndex(pace => pace.Good == good);
            if (known >= 0)
            {
                paces[known] = paces[known] with { PerMinute = paces[known].PerMinute + perMinute };
            }
            else
            {
                paces.Add(new Pace(good, perMinute));
            }
        }
    }

    /// <summary>What a batch takes for <paramref name="good"/> at <paramref name="index"/>: the Raw resource that stands in for others while that is cheaper. Then the Bot buys none of the dearer one, and the factory lacks it.</summary>
    private static int StandInFor(BusinessWorld world, DefinitionId good, int index) =>
        world.Sight.StandIn is DefinitionId named && named != good && world.Outlook.IndexOf(named) is >= 0 and int other
            && ReplaceRawGoods.IsRaw(good, world.Match.Definitions) && world.Outlook.PriceAt(other, 0d) < world.Outlook.PriceAt(index, 0d) ? other : index;

    /// <summary>The job at a Station of <paramref name="record"/> at <paramref name="position"/>; null when its Side knows of nothing to gather there.</summary>
    public static Job? StationJob(BusinessWorld world, OwnBase home, EntityId building, BuildingRecord record, Vector3 position, double freight, int times)
    {
        if (home.Workers.Count == 0 || record.StationGood is not DefinitionId good || world.Outlook.IndexOf(good) is not (>= 0 and int index))
        {
            return null;
        }

        GatheringRecord? gathering = home.RecordOf(home.Workers[0]).Gathering;
        if (gathering?.Gathers(good) != true)
        {
            return null;
        }

        int deposits = 0;
        double way = 0d;
        double steady = 0d;
        double digging = 0d;
        DepositState? fill = null;
        List<float>? pieces = null;
        foreach (DepositState deposit in world.Match.DepositsRoundStation(position))
        {
            // The distance first: a search asks this of many places, and hardly any Deposit is near one.
            if (!world.Match.IsInStationReach(position, deposit)
                || !deposit.IsForStations || !record.GathersAt(deposit.Good) || !home.Knows(deposit) || !world.Match.IsGatherableBy(home.Side, deposit))
            {
                continue;
            }

            if (deposit.IsInMapFill)
            {
                if (!deposit.IsLeftAlone && !deposit.IsDepleted)
                {
                    (pieces ??= []).Add(BotWorld.HorizontalDistance(deposit.Position, position));
                    fill = deposit;
                }

                continue;
            }

            deposits++;
            digging += deposit.IsDepleted ? home.EmptyDepositSpeed : 1d;
            way += SimMath.Max(0f, BotWorld.HorizontalDistance(deposit.Position, position) - 2.5f);
            steady += deposit.Kind == DepositKind.Steady && deposit.Good == good && world.Match.Mode.DepositGrowth is DepositGrowthRecord growth ? deposit.MaxYield * 60d / growth.SteadySeconds : 0d;
        }

        if (pieces != null)
        {
            // Its Workers take a wood from its rim inwards, so for a long time they only go to the nearest pieces.
            pieces.Sort();
            for (int i = 0; i < pieces.Count && i < PiecesAtOnce; i++)
            {
                deposits++;
                digging++;
                way += SimMath.Max(0f, pieces[i] - 2.5f);
            }
        }

        if (deposits == 0)
        {
            return null;
        }

        int load = (record.StationLoad > 0 ? record.StationLoad : gathering.CarryCapacity) * times;
        double speed = record.GathersAroundDeposits ? 1d : SimMath.Max(0.1f, world.Match.Environment.GatherSpeedOf(good));
        speed *= record.GathersAroundDeposits ? 1d : digging / deposits;
        double fillSeconds = pieces == null || record.GathersAroundDeposits ? gathering.FillSeconds * times / speed : load * fill!.Fill!.SecondsToRemove / fill.MaxYield;
        double round = fillSeconds + gathering.UnloadSeconds + (2d * way / deposits / home.WorkerSpeed) + 1d;
        double pace = load * 60d / round;
        int most = deposits * world.Rules.WorkersPerDeposit;
        if (steady > 0d)
        {
            // A vent gives no more to three than to one.
            most = SimMath.Max(1, SimMath.Min(most, (int)SimMath.Round(steady / pace)));
            pace = SimMath.Min(pace, steady / most);
        }

        return new Job(home.Side, building, [new Pace(index, pace)], freight * pace, most, RunsItself: false) { Toll = PatienceDirector.TollOf(world.Match.Environment.Patience, good, world.PatiencePoint) * pace };
    }

    /// <summary>The recipe a new <paramref name="record"/> that stands on no Deposit starts with.</summary>
    private static FactoryRecipeRecord? FirstRecipe(BusinessWorld world, BuildingRecord record)
    {
        foreach (FactoryRecipeRecord recipe in world.Match.Definitions.RecipesOf(record.Id))
        {
            if (recipe.OnDeposit == null)
            {
                return recipe;
            }
        }

        return null;
    }
}
