using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>Every Side of this match, in Seat order: the same as <see cref="Sides"/>.</summary>
    public IReadOnlyList<SideId> SideIds => Sides;

    /// <summary>Everyone who may own a Unit or building: every Side, then <see cref="SideId.Neutral"/>.</summary>
    public IEnumerable<SideId> Owners => Sides.Append(SideId.Neutral);

    /// <summary>How far a Resource station reaches for Deposits.</summary>
    public float ResourceStationDepositRange => Config.ResourceStationDepositRange;

    // Made once: every use of a plain string as a name makes a new one in the engine.
    private static readonly StringName _group = GroupName;
    private static readonly StringName _systems = "MatchSystems";

    /// <summary>
    /// Resolves the MatchController for <paramref name="context"/> via the match_controller group,
    /// preferring the controller sharing an enclosing match root when multiple matches exist.
    /// </summary>
    public static MatchController? FindFor(Node? context)
    {
        SceneTree? tree = context != null && GodotObject.IsInstanceValid(context) && context.IsInsideTree()
            ? context.GetTree()
            : Engine.GetMainLoop() as SceneTree;
        if (tree == null)
        {
            return null;
        }

        Godot.Collections.Array<Node> controllers = tree.GetNodesInGroup(_group);
        using var freed = (Godot.Collections.Array)controllers;
        MatchController? fallback = null;
        for (int i = 0; i < controllers.Count; i++)
        {
            if (controllers[i] is not MatchController candidate
                || !GodotObject.IsInstanceValid(candidate)
                || candidate.IsQueuedForDeletion())
            {
                continue;
            }

            fallback ??= candidate;
            if (context != null && GodotObject.IsInstanceValid(context) && SharesMatchScope(candidate, context))
            {
                return candidate;
            }
        }

        return fallback;
    }

    private static bool SharesMatchScope(MatchController candidate, Node context)
    {
        if (candidate == context)
        {
            return true;
        }

        Node? scope = candidate.GetParent();
        if (scope != null && scope.Name == _systems)
        {
            scope = scope.GetParent();
        }

        return scope != null && (scope == context || scope.IsAncestorOf(context));
    }
}
