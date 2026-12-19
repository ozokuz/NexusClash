using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;

namespace NexusClash.Player;

/// <summary>
/// The local player's Command groups: up to ten saved sets of their own Robots, one per digit key.
/// A Robot can be in several groups and drops out of every group when it dies. Local UI only.
/// </summary>
public sealed class CommandGroups
{
    public const int Count = 10;

    private readonly List<Robot>[] _groups = new List<Robot>[Count];

    public CommandGroups()
    {
        for (int i = 0; i < Count; i++)
        {
            _groups[i] = new List<Robot>();
        }
    }

    /// <summary>Replaces group <paramref name="index"/> with <paramref name="robots"/>.</summary>
    public void Set(int index, IReadOnlyList<Robot> robots)
    {
        _groups[index].Clear();
        Add(index, robots);
    }

    /// <summary>Adds <paramref name="robots"/> to group <paramref name="index"/>, skipping ones already in it.</summary>
    public void Add(int index, IReadOnlyList<Robot> robots)
    {
        List<Robot> group = _groups[index];
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (IsLive(robot) && !group.Contains(robot))
            {
                group.Add(robot);
            }
        }
    }

    /// <summary>The live Robots of group <paramref name="index"/>; dead ones are dropped first.</summary>
    public IReadOnlyList<Robot> Get(int index)
    {
        List<Robot> group = _groups[index];
        group.RemoveAll(robot => !IsLive(robot));
        return group;
    }

    private static bool IsLive(Robot? robot) => robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive;
}
