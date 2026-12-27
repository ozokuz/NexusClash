using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Peoples.Gifts;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World.MapEvents;

namespace NexusClash.World.Peoples;

/// <summary>Draws what belongs to the neutral peoples and is no building or Unit: the flags, the dry river and the stones round a truce. Every viewer sees them through any fog.</summary>
public sealed partial class PeoplePlaces : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _riverScene = null!;
    [Export] private PackedScene _ringScene = null!;

    private readonly Dictionary<EntityId, Drawn> _drawn = [];

    /// <summary>The flags that fly, by the people they fly at.</summary>
    public IReadOnlyDictionary<EntityId, SideId> Flags => _drawn.Where(each => each.Value is { Flag.Visible: true, Holder: not null }).ToDictionary(each => each.Key, each => each.Value.Holder!.Value);

    /// <summary>The dry rivers.</summary>
    public IEnumerable<DryRiver> Rivers => _drawn.Values.Select(each => each.River).OfType<DryRiver>();

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(MatchView view)
    {
        foreach (PeopleView people in view.Peoples)
        {
            if (MatchConfig.FindPeople(people.People) is not NeutralPeopleDefinition words)
            {
                continue;
            }

            if (!_drawn.TryGetValue(people.Id, out Drawn? drawn))
            {
                _drawn.Add(people.Id, drawn = new Drawn());
            }

            DrawFlag(view, people, words, drawn);
            DrawRiver(people, drawn);
            DrawTruce(people, words, drawn);
        }
    }

    private void DrawFlag(MatchView view, PeopleView people, NeutralPeopleDefinition words, Drawn drawn)
    {
        if (drawn.Flag == null)
        {
            if (words.FlagScene == null)
            {
                return;
            }

            drawn.Flag = words.FlagScene.Instantiate<Node3D>();
            AddChild(drawn.Flag);
        }

        drawn.Flag.Visible = people.Flag != null;
        if (people.Flag is not SideId holder)
        {
            drawn.Holder = null;
            return;
        }

        // Those who move into a town take it with them, and those who sit down between two armies plant it there.
        Vector3? home = view.Buildings.FirstOrDefault(building => building.Id == people.Building)?.Position.ToGodot() ?? view.Events?.Grounds[people.Ground].Position.ToGodot();
        if (people.Truce?.Place?.ToGodot() is Vector3 truce)
        {
            drawn.Flag.GlobalPosition = _matchController!.OnGround(truce);
        }
        else if (home is Vector3 at)
        {
            drawn.Flag.GlobalPosition = _matchController!.OnGround(at + words.FlagPlace);
        }

        if (drawn.Holder == holder)
        {
            return;
        }

        drawn.Holder = holder;
        foreach (MeshInstance3D cloth in drawn.Flag.FindChildren("*SideColor*", nameof(MeshInstance3D), owned: false).OfType<MeshInstance3D>())
        {
            cloth.MaterialOverride = SidePaletteResource.Default.Of(holder).BuildingMaterial;
        }
    }

    private void DrawRiver(PeopleView people, Drawn drawn)
    {
        if (people.River is not RiverView river)
        {
            return;
        }

        if (drawn.River == null)
        {
            drawn.River = _riverScene.Instantiate<DryRiver>();
            AddChild(drawn.River);
            drawn.River.Lay(river, _matchController!);
        }

        drawn.River.IsBack = river.IsBack;
    }

    private void DrawTruce(PeopleView people, NeutralPeopleDefinition words, Drawn drawn)
    {
        if (people.Truce is { Place: { } place, ComesIn: <= 0f } truce && words.Gifts.OfType<StandBetweenDefinition>().FirstOrDefault() is StandBetweenDefinition stand)
        {
            if (drawn.Ring == null)
            {
                drawn.Ring = _ringScene.Instantiate<StoneRing>();
                AddChild(drawn.Ring);
            }

            drawn.Ring.Show(new RingView(place, stand.Radius, IsArena: false, truce.LeavesIn), _matchController!);
        }
        else if (drawn.Ring != null)
        {
            drawn.Ring.QueueFree();
            drawn.Ring = null;
        }
    }

    /// <summary>What stands on the Map for one people.</summary>
    private sealed class Drawn
    {
        public Node3D? Flag { get; set; }
        public SideId? Holder { get; set; }
        public DryRiver? River { get; set; }
        public StoneRing? Ring { get; set; }
    }
}
