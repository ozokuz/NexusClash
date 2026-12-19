using System.Collections.Generic;
using Godot;
using NexusClash.Simulation;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>Every Side of this match, in Seat order: the same as <see cref="Sides"/>.</summary>
    public IReadOnlyList<SideId> SideIds => Sides;

    /// <summary>The Robot cap of every Side: this match's, or the match rules' before it is configured.</summary>
    public int MaxRobotsPerSide => _config?.MaxRobotsPerSide ?? MatchConfigSnapshot.GetDefault().MaxRobotsPerSide;

    /// <summary>How far a Resource station reaches for Deposits: this match's, or the match rules' before it is configured.</summary>
    public float ResourceStationDepositRange => _config?.ResourceStationDepositRange ?? MatchConfigSnapshot.GetDefault().ResourceStationDepositRange;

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

        Godot.Collections.Array<Node> controllers = tree.GetNodesInGroup(GroupName);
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
        if (scope != null && scope.Name == "MatchSystems")
        {
            scope = scope.GetParent();
        }

        return scope != null && (scope == context || scope.IsAncestorOf(context));
    }
}
