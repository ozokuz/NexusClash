using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Environments a match can be played in.</summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, EnvironmentRecord> _environmentsById;

    /// <summary>
    /// The Environments a match may name; never empty. The first is the default. They may list Raw resources
    /// that are no Goods here, as a match keeps only the Goods of its own Environment (<see cref="ReachableBy"/>).
    /// </summary>
    public ValueList<EnvironmentRecord> Environments { get; }

    /// <summary>The Environment <paramref name="id"/>, or the default one when none is named. Throws when there is no such Environment.</summary>
    public EnvironmentRecord EnvironmentOrDefault(DefinitionId? id)
    {
        if (id is not { } named)
        {
            return Environments[0];
        }

        return _environmentsById.TryGetValue(named, out EnvironmentRecord? environment)
            ? environment
            : throw new ArgumentException($"The match has no Environment \"{named}\".", nameof(id));
    }

    /// <summary>
    /// These definitions with the costs of buildings and what they grow into, Units, Retraining and a Hero's return, technologies, the roads of a Faction, the Bills of Tiers, what homes
    /// become and what is used on Units that need care as <paramref name="played"/> has them: where no Wood grows, a House stands on Petrified Wood.
    /// </summary>
    public MatchDefinitions WithCostsIn(EnvironmentRecord played)
    {
        ArgumentNullException.ThrowIfNull(played);
        ValueList<CostSwap> swaps = played.CostSwaps;
        return swaps.Count == 0 ? this : new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            [.. Units.Select(unit => unit with { BuildCost = CostSwap.In(unit.BuildCost, swaps) })],
            [.. Buildings.Select(building => building with
            {
                Cost = CostSwap.In(building.Cost, swaps),
                HeroHome = building.HeroHome is HeroHomeRecord home ? home with { ReviveCost = CostSwap.In(home.ReviveCost, swaps) } : null,
                Retrains = [.. building.Retrains.Select(change => change with { Cost = CostSwap.In(change.Cost, swaps) })],
                Shelter = building.Shelter is ShelterRecord shelter ? shelter with { BiggerCost = CostSwap.In(shelter.BiggerCost, swaps) } : null,
            })],
            Recipes,
            [.. Factions.Select(faction => faction with
            {
                Technologies = WithGoodsIn(faction.Technologies, swaps),
                Roads = faction.Roads is { DirtPrice: RoadPriceRecord price } roads ? roads with { DirtPrice = price with { Goods = CostSwap.In(price.Goods, swaps) } } : faction.Roads,
                Tiers = [.. faction.Tiers.Select(tier => tier with { Bill = tier.Bill is ValueList<BillLineRecord> bill ? WithChoicesIn(bill, swaps) : null })],
                Needs = [.. faction.Needs.Select(need => need.Kind == NeedKind.Care ? need with { Choices = CostSwap.InChoices(need.Choices, swaps) } : need)],
            })],
            [.. Modes.Select(mode => mode with
            {
                Research = mode.Research is ResearchRecord research ? research with { Technologies = WithGoodsIn(research.Technologies, swaps) } : null,
                Tiers = mode.Tiers is TiersRecord tiers ? tiers with { Steps = [.. tiers.Steps.Select(tier => tier with { Bill = WithChoicesIn(tier.Bill, swaps) })] } : null,
                People = mode.People is PeopleRecord people ? people with { HomeUpgrades = [.. people.HomeUpgrades.Select(upgrade => upgrade with { Cost = CostSwap.In(upgrade.Cost, swaps) })] } : null,
            })],
            Environments);
    }

    private static ValueList<BillLineRecord> WithChoicesIn(ValueList<BillLineRecord> bill, ValueList<CostSwap> swaps) =>
        [.. bill.Select(line => new BillLineRecord(CostSwap.InChoices(line.Choices, swaps)))];

    /// <summary>The Environment of a match with <paramref name="settings"/>, as its Match mode is played in it.</summary>
    public EnvironmentRecord WorldOf(Matches.MatchStartSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return EnvironmentOrDefault(settings.Environment).PlayedIn(ModeOrDefault(settings.Mode).Id);
    }

    /// <summary>How high a Deposit of <paramref name="good"/> reaches over the ground, or a piece of <paramref name="fill"/> when it is one, in metres.</summary>
    public float DepositHeightOf(DefinitionId good, FillRecord? fill) => fill?.Height ?? GetGood(good).DepositHeight;

    /// <summary>The cover a grown Deposit of <paramref name="good"/> gives, or a piece of <paramref name="fill"/> when it is one.</summary>
    public ValueList<CoverRecord> DepositCoversOf(DefinitionId good, FillRecord? fill) => fill?.Covers ?? GetGood(good).Covers;

    private static void ValidateDeposits(DefinitionId environment, ValueList<RawResourceRules> raws, ValueList<FillRecord> fills)
    {
        if (raws.Any(raw => raw.Yield < 0))
        {
            throw new ArgumentException($"Environment \"{environment}\" has a Raw resource with a Yield below 0.");
        }

        HashSet<DefinitionId> named = [];
        foreach (FillRecord fill in fills)
        {
            bool makesSense = fill is { FootprintCells: > 0, SecondsToRemove: > 0f, ReturnSeconds: >= 0f, Height: >= 0f, SightDepth: >= 0f, StationReach: >= 0f, Rough: null or { PerMille: >= 0, Seconds: > 0f } }
                && Enum.GetValues<FillDensity>().All(density => fill.At(density) is { SharePercent: >= 0 and <= 100, Amount: >= 0 })
                && (fill.Among is not FillGroupRecord among || (among is { PerMille: >= 0 and <= 1000, Least: > 0, NearHq: >= 0, HqReach: >= 0f } && among.Most >= among.Least
                    && fill.Dense.SharePercent == 0 && fills[0].Id == among.Fill && fills[0].FootprintCells == fill.FootprintCells));
            if (!named.Add(fill.Id) || !makesSense)
            {
                throw new ArgumentException($"Environment \"{environment}\" has fill \"{fill.Id}\" twice, or with numbers that make no sense.");
            }

            ValidateCovers($"Fill \"{fill.Id}\"", fill.Covers);
        }
    }

    private void ValidateEnvironments()
    {
        if (Environments.Count == 0)
        {
            throw new ArgumentException("The match has no Environment to play in.");
        }

        foreach (EnvironmentRecord environment in Environments)
        {
            if (environment.MaxElevationLevels is < 0 or > MapSettings.MaxElevationLevels)
            {
                throw new ArgumentException($"Environment \"{environment.Id}\" allows {environment.MaxElevationLevels} Elevation levels; a Map has 0 to {MapSettings.MaxElevationLevels}.");
            }

            ValidateShocks(environment);
            ValidateStorm(environment);
            if (environment.Water is not (null or { SpeedPercent: > 0 and <= 100, PerMille: >= 0 and <= 1000, Least: > 0, NearHq: >= 0 }) || environment.Water is { } water && (water.Most < water.Least || water.HqFrom > water.HqReach))
            {
                throw new ArgumentException($"The frozen water of Environment \"{environment.Id}\" has a number that makes no sense.");
            }

            ValidateCovers(environment);
            ValidateDeposits(environment.Id, environment.RawResources, environment.Fills);
            ValidateAir(environment);
            ValidateWarmth(environment);
            ValidateTimedGround(environment);
            ValidateWildlife(environment.Id, environment.Wildlife);
            ValidatePlaces(environment.Id, environment.Places, environment.Fills);
            ValidateComing(environment.Id, environment.ComingDeposits, environment.Fills);
            ValidateMoving(environment.Id, environment.MovingFill, environment.Fills);
            if (environment.StrangePlaces.Any(place => place.Samples <= 0 || place.Most <= 0 || place.Spacing < 0f || environment.StrangePlaces.Count(other => other.Kind == place.Kind) > 1))
            {
                throw new ArgumentException($"Environment \"{environment.Id}\" has a kind of strange place without samples, or twice.");
            }

            HashSet<DefinitionId> modes = [];
            foreach (EnvironmentModeRecord own in environment.Modes)
            {
                if (!_modesById.ContainsKey(own.Mode) || !modes.Add(own.Mode))
                {
                    throw new ArgumentException($"Environment \"{environment.Id}\" has Raw resources for a Match mode \"{own.Mode}\", which doesn't exist or already has some.");
                }

                ValidateDeposits(environment.Id, own.RawResources, own.Fills);
                ValidateWildlife(environment.Id, own.Wildlife);
                ValidateWeather(own.Weather, $"Environment \"{environment.Id}\"");
                if (own.OpeningShelves.Any(shelf => shelf.Percent is < 1 or > 1000 || own.OpeningShelves.Count(other => other.Good == shelf.Good) > 1))
                {
                    throw new ArgumentException($"Environment \"{environment.Id}\" names an opening Shelf twice, or with a share that makes no sense.");
                }

                ValidatePlaces(environment.Id, own.Places, own.Fills);
                ValidateComing(environment.Id, own.ComingDeposits, own.Fills);
                ValidateMoving(environment.Id, own.MovingFill, own.Fills);
                ValidatePatience(environment.Id, own.Patience);
            }
        }
    }
}
