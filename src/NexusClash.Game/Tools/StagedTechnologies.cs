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
/// The whole tree for screenshots and tests of the research screen, as full as it gets: those that ship but are hidden without Glades and settlements have a stand-in that is shown on every Map, and
/// the Elarans can have five of their own. What stands in does nothing of use and never ships. Disposing it takes them out of the Match mode again.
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

    private static readonly (Row Row, FactionPlace Place)[] _own =
    [
        (new("Leaf Rationing", ResearchBranch.Survival, 0), FactionPlace.Habit),
        (new("Living Timber", ResearchBranch.Industry, 1), FactionPlace.Chain),
        (new("Root Roads", ResearchBranch.Logistics, 2), FactionPlace.Road),
        (new("Seasoned Walls", ResearchBranch.Survival, 2), FactionPlace.WeakSpot),
        (new("The Old Grove", ResearchBranch.Statecraft, 3), FactionPlace.Showpiece),
    ];

    private readonly ResearchDefinition _research = GD.Load<MatchModeDefinition>(ModePath).Research!;
    private readonly FactionDefinition _faction = GD.Load<FactionDefinition>(FactionPath);
    private readonly TechnologyDefinition[] _shippedShared;
    private readonly TechnologyDefinition[] _shippedOwn;

    /// <summary>Puts them into Long Combined for every match that starts from now on, and with <paramref name="withOwn"/> five more for the Elarans.</summary>
    public StagedTechnologies(bool withOwn = false)
    {
        (_shippedShared, _shippedOwn) = (_research.Technologies, _faction.Technologies);
        _research.Technologies = [.. _shippedShared.Select(shipped => shipped.Effects.Any(IsHidden) ? StandInFor(shipped) : shipped)];
        _faction.Technologies = withOwn ? [.. _own.Select(own => Make(own.Row, own.Place))] : _shippedOwn;
    }

    public void Dispose() => (_research.Technologies, _faction.Technologies) = (_shippedShared, _shippedOwn);

    private static bool IsHidden(CardEffectDefinition effect) =>
        effect is ReadClosedGladesDefinition or AddGladeWayDefinition or KeepGuardiansDefinition or RebuildGladesDefinition or SendEnvoysDefinition;

    private static TechnologyDefinition StandInFor(TechnologyDefinition hidden)
    {
        var shown = (TechnologyDefinition)hidden.Duplicate();
        (shown.Description, shown.Breakthrough, shown.Effects) = (LongText, [AnyDeed()], [AnyEffect()]);
        return shown;
    }

    private static DeedDefinition AnyDeed() => new() { Text = DeedText, Kind = DeedKind.LoseUnit, Amount = 4 };

    private static DigEmptyDepositsDefinition AnyEffect() => new() { SpeedPerMille = 250 };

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
        Breakthrough = [AnyDeed()],
        Effects = [AnyEffect()],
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

    private sealed record Row(string Name, ResearchBranch Branch, int Tier)
    {
        public string Id { get; } = Name.ToLowerInvariant().Replace(' ', '_');
    }
}
