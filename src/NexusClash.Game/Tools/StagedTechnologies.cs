using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards.Effects;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tools;

/// <summary>
/// A whole tree for screenshots and tests of the research screen, as wide as the one that is planned: the technologies that ship and the names of the others, with texts as long as theirs.
/// Those that ship but are hidden without Glades have a stand-in too, so that the tree is as full as it gets.
/// Those others all do the same and never ship. Disposing it takes them out of the Match mode again.
/// </summary>
public sealed class StagedTechnologies : IDisposable
{
    /// <summary>How many technologies everybody has.</summary>
    public const int Shared = 42;

    private const string ModePath = "res://Game/Match/Modes/long_combined.tres";
    private const string FactionPath = "res://Game/Factions/elarans.tres";
    private const string IconFolder = "res://../../docs/ideas/modes/art/research/icons";

    /// <summary>About as long as the longest text the page of ideas has.</summary>
    private const string LongText = "Lets you found a second base at an empty Deposit far from home, with its own stock, its own people and an Outpost as its HQ. It can't grow to a higher Tier, and Carts "
        + "between the two pass through land that isn't yours. While it stands, both of you are open to attack, and you have only one army for it.";

    private const string DeedText = "Have one building hit by the Storm {Amount} times and still standing when it ends";

    private static readonly int[] _knowledge = [20, 45, 100, 200];
    private static readonly string[] _samples = ["planks", "tools", "glass", "instruments"];

    private static readonly Row[] _shared =
    [
        new("Swing Crews", ResearchBranch.Industry, 0, "", ""),
        new("Rough Tracks", ResearchBranch.Logistics, 0, "", ""),
        new("Ration Cards", ResearchBranch.Survival, 0, "", ""),
        new("Storm Cellars", ResearchBranch.Survival, 0, "", ""),
        new("Read the Edge", ResearchBranch.Exploration, 0, "", ""),
        new("Field Camps", ResearchBranch.Exploration, 0, "", ""),
        new("Standing Contracts", ResearchBranch.Statecraft, 0, "", ""),
        new("Border Stones", ResearchBranch.Statecraft, 0, "", ""),
        new("Wind and Water", ResearchBranch.Industry, 1, "swing_crews", "boiler_houses"),
        new("Boiler Houses", ResearchBranch.Industry, 1, "swing_crews", "wind_and_water"),
        new("Blasting Powder", ResearchBranch.Industry, 1, "second_seam", ""),
        new("Convoys", ResearchBranch.Logistics, 1, "waystations", "every_hand_carries"),
        new("Every Hand Carries", ResearchBranch.Logistics, 1, "waystations", "convoys"),
        new("Cliff Hoists", ResearchBranch.Logistics, 1, "rough_tracks", ""),
        new("Storm Catchers", ResearchBranch.Survival, 1, "storm_cellars", "lee_walls"),
        new("Lee Walls", ResearchBranch.Survival, 1, "storm_cellars", "storm_catchers"),
        new("Careful Hands", ResearchBranch.Exploration, 1, "read_the_edge", "crowbars"),
        new("Crowbars", ResearchBranch.Exploration, 1, "read_the_edge", "careful_hands"),
        new("Sounding Line", ResearchBranch.Exploration, 1, "field_camps", ""),
        new("Standing Army", ResearchBranch.Statecraft, 1, "border_stones", "citizen_levy"),
        new("Citizen Levy", ResearchBranch.Statecraft, 1, "border_stones", "standing_army"),
        new("Paid Ears", ResearchBranch.Statecraft, 1, "standing_contracts", ""),
        new("Envoys", ResearchBranch.Statecraft, 1, "standing_contracts", ""),
        new("Standard Patterns", ResearchBranch.Industry, 2, "swing_crews,waystations", "master_works"),
        new("Master Works", ResearchBranch.Industry, 2, "swing_crews,standing_contracts", "standard_patterns"),
        new("Cargo Balloons", ResearchBranch.Logistics, 2, "cliff_hoists", "buried_pipes"),
        new("Buried Pipes", ResearchBranch.Logistics, 2, "blasting_powder", "cargo_balloons"),
        new("Common Store", ResearchBranch.Logistics, 2, "waystations,ration_cards", ""),
        new("Stretcher Teams", ResearchBranch.Survival, 2, "ration_cards,field_camps", ""),
        new("Storm Harvest", ResearchBranch.Survival, 2, "ration_cards,storm_cellars", ""),
        new("Tame Guardians", ResearchBranch.Exploration, 2, "careful_hands", ""),
        new("Waking the Ruins", ResearchBranch.Exploration, 2, "sounding_line", ""),
        new("Free Port", ResearchBranch.Statecraft, 2, "envoys", "letters_of_marque"),
        new("Letters of Marque", ResearchBranch.Statecraft, 2, "paid_ears", "free_port"),
        new("Everburning Furnace", ResearchBranch.Industry, 3, "blasting_powder,common_store", ""),
        new("Rush Order", ResearchBranch.Logistics, 3, "common_store", ""),
        new("Great Dome", ResearchBranch.Survival, 3, "lee_walls,stretcher_teams", ""),
        new("Weather Engine", ResearchBranch.Survival, 3, "storm_catchers,storm_harvest", ""),
        new("Daughter Colony", ResearchBranch.Exploration, 3, "waking_the_ruins,waystations", ""),
        new("The Assembly", ResearchBranch.Statecraft, 3, "envoys,paid_ears", ""),
    ];

    private static readonly (Row Row, FactionPlace Place)[] _own =
    [
        (new("Leaf Rationing", ResearchBranch.Survival, 0, "", ""), FactionPlace.Habit),
        (new("Living Timber", ResearchBranch.Industry, 1, "", ""), FactionPlace.Chain),
        (new("Root Roads", ResearchBranch.Logistics, 2, "", ""), FactionPlace.Road),
        (new("Seasoned Walls", ResearchBranch.Survival, 2, "", ""), FactionPlace.WeakSpot),
        (new("The Old Grove", ResearchBranch.Statecraft, 3, "", ""), FactionPlace.Showpiece),
    ];

    private readonly ResearchDefinition _research = GD.Load<MatchModeDefinition>(ModePath).Research!;
    private readonly FactionDefinition _faction = GD.Load<FactionDefinition>(FactionPath);
    private readonly TechnologyDefinition[] _shippedShared;
    private readonly TechnologyDefinition[] _shippedOwn;
    private readonly TechnologyDefinition[] _kept;

    /// <summary>Puts them into Long Combined for every match that starts from now on, and with <paramref name="withOwn"/> five more for the Elarans.</summary>
    public StagedTechnologies(bool withOwn = false)
    {
        (_shippedShared, _shippedOwn) = (_research.Technologies, _faction.Technologies);
        _kept = [.. _shippedShared.Where(shipped => !shipped.Effects.Any(effect => effect is ReadClosedGladesDefinition or AddGladeWayDefinition))];
        _research.Technologies = [.. _kept, .. _shared.Where(row => !_kept.Any(shipped => shipped.Id == row.Id)).Select(row => Make(IsForkWhole(row) ? row : row with { ForkPartner = string.Empty }, FactionPlace.None))];
        _faction.Technologies = withOwn ? [.. _own.Select(own => Make(own.Row, own.Place))] : _shippedOwn;
    }

    public void Dispose() => (_research.Technologies, _faction.Technologies) = (_shippedShared, _shippedOwn);

    /// <summary>False for a row whose other way ships already, but doesn't name it yet: both ways of a fork have to.</summary>
    private bool IsForkWhole(Row row) => !_kept.Any(shipped => shipped.Id == row.ForkPartner && shipped.ForkPartner != row.Id);

    private static TechnologyDefinition Make(Row row, FactionPlace place) => new()
    {
        Id = row.Id,
        DisplayName = row.Name,
        Description = LongText,
        Icon = IconOf(row.Id),
        Branch = row.Branch,
        Tier = row.Tier,
        Knowledge = _knowledge[row.Tier],
        Goods = new Godot.Collections.Dictionary<string, int> { [_samples[row.Tier]] = 4 },
        Needs = row.Needs.Split(',', StringSplitOptions.RemoveEmptyEntries),
        ForkPartner = row.ForkPartner,
        Breakthrough = [new DeedDefinition { Text = DeedText, Kind = DeedKind.LoseUnit, Amount = 4 }],
        Effects = [new DigEmptyDepositsDefinition { SpeedPerMille = 250 }],
        Place = place,
    };

    /// <summary>The picture from the page of ideas; one that ships for a technology that has none there.</summary>
    private static Texture2D? IconOf(string id)
    {
        string path = ProjectSettings.GlobalizePath($"{IconFolder}/{id.Replace('_', '-')}.svg");
        using var image = new Image();
        return FileAccess.FileExists(path) && image.LoadSvgFromString(FileAccess.GetFileAsString(path), 2f) == Error.Ok
            ? ImageTexture.CreateFromImage(image)
            : GD.Load<Texture2D>("res://Game/Research/Icons/second_seam.svg");
    }

    private sealed record Row(string Name, ResearchBranch Branch, int Tier, string Needs, string ForkPartner)
    {
        public string Id { get; } = Name.ToLowerInvariant().Replace(' ', '_');
    }
}
