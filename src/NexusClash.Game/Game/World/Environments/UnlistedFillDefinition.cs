using System.Linq;
using Godot;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: a fill that is ready for a world but not listed there yet, so that no match has it unless a developer asks for it (docs/environments.md).</summary>
[GlobalClass]
public sealed partial class UnlistedFillDefinition : Resource
{
    /// <summary>The id of the Environment it is for.</summary>
    [Export] public string Environment { get; set; } = string.Empty;

    /// <summary>The id of the Match mode it is for; empty for every mode the Environment has no Raw resources of its own for.</summary>
    [Export] public string Mode { get; set; } = string.Empty;

    [Export] public FillDefinition? Fill { get; set; }

    /// <summary>A copy of <paramref name="world"/> with those of <paramref name="fills"/> that are for it listed; <paramref name="world"/> itself when none is.</summary>
    public static EnvironmentDefinition List(UnlistedFillDefinition[] fills, EnvironmentDefinition world)
    {
        UnlistedFillDefinition[] own = [.. fills.Where(fill => fill.Environment == world.Id)];
        if (own.Length == 0)
        {
            return world;
        }

        var filled = (EnvironmentDefinition)world.Duplicate();
        filled.Fills = In(string.Empty, world.Fills);
        filled.Modes =
        [
            .. world.Modes.Select(mode =>
            {
                var changed = (EnvironmentModeDefinition)mode.Duplicate();
                changed.Fills = In(mode.Mode, mode.Fills);
                return changed;
            }),
        ];
        return filled;

        FillDefinition[] In(string mode, FillDefinition[] listed) => [.. own.Where(fill => fill.Mode == mode).Select(fill => fill.Fill!), .. listed];
    }
}
