using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.World;

/// <summary>Takes the rocks that were blown up off the Map, and puts them back when a Replay goes back to before that. Added to the static terrain, whose Obstacles it looks after.</summary>
public sealed partial class RockRemoval : Node
{
    private MatchController? _match;
    private ValueList<int> _gone = [];

    /// <summary>What the Obstacle with this number is called in the static terrain.</summary>
    public static string NameOf(int number) => $"Obstacle{number + 1}";

    public void Follow(MatchController match)
    {
        _match = match;
        _match.ViewUpdated += Draw;
    }

    public override void _ExitTree()
    {
        if (_match != null)
        {
            _match.ViewUpdated -= Draw;
            _match = null;
        }
    }

    private void Draw(MatchView view)
    {
        if (view.GoneRocks.Equals(_gone))
        {
            return;
        }

        foreach (int number in _gone.Union(view.GoneRocks))
        {
            if (GetParent().GetNodeOrNull<Node3D>(NameOf(number)) is Node3D rock)
            {
                bool stands = !view.GoneRocks.Contains(number);
                rock.Visible = stands;
                foreach (CollisionShape3D shape in rock.GetChildren().OfType<StaticBody3D>().SelectMany(body => body.GetChildren().OfType<CollisionShape3D>()))
                {
                    shape.Disabled = !stands;
                }
            }
        }

        _gone = view.GoneRocks;
    }
}
