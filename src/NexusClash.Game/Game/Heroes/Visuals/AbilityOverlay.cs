using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Effects;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Heroes.Visuals;

/// <summary>
/// What a Hero's abilities draw on the ground. While the player aims one: how far it goes, and what a
/// click would hit. When anyone in sight uses one: a ring that spreads to where it reached, or the lines it hit along.
/// </summary>
public sealed partial class AbilityOverlay : Node3D
{
    private const int RingSegments = 64;

    [Export] private HumanPlayerInput? _playerInput;
    [Export] private MatchController? _matchController;
    [Export] private MeshInstance3D _shapes = null!;
    [Export] private Color _rangeColour = new(0.36f, 0.86f, 0.79f, 0.55f);
    [Export] private Color _targetColour = new(0.36f, 0.86f, 0.79f, 0.9f);
    [Export] private Color _refusedColour = new(0.92f, 0.28f, 0.26f, 0.9f);
    [Export] private float _heightOffset = 0.15f;
    [Export] private float _lineThickness = 0.09f;
    [Export] private float _pulseSeconds = 0.6f;
    /// <summary>How wide the ring of an ability on a building spreads, in metres.</summary>
    [Export] private float _buildingPulseRadius = 3f;
    /// <summary>How wide the ring of an ability on a Unit spreads, in metres.</summary>
    [Export] private float _unitPulseRadius = 1.2f;
    /// <summary>How far outside a Unit the ring that marks it as a target runs, in metres.</summary>
    [Export] private float _unitRingMargin = 0.25f;

    private readonly List<Pulse> _pulses = [];
    private readonly ImmediateMesh _mesh = new();
    private bool _hasSurface;

    /// <summary>How many abilities in use still show their ring or line.</summary>
    public int PulseCount => _pulses.Count;

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.AbilityCastSeen += AddPulse;
            _matchController.EffectsCleared += _pulses.Clear;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.AbilityCastSeen -= AddPulse;
            _matchController.EffectsCleared -= _pulses.Clear;
        }
    }

    public override void _Ready() => _shapes.Mesh = _mesh;

    public override void _Process(double delta)
    {
        for (int i = _pulses.Count - 1; i >= 0; i--)
        {
            _pulses[i] = _pulses[i] with { Age = _pulses[i].Age + (float)delta };
            if (_pulses[i].Age >= _pulseSeconds)
            {
                _pulses.RemoveAt(i);
            }
        }

        _mesh.ClearSurfaces();
        _hasSurface = false;
        foreach (Pulse pulse in _pulses)
        {
            DrawPulse(pulse);
        }

        if (_playerInput is { Aim: var (hero, ability) } input && GetViewport().GuiGetHoveredControl() == null)
        {
            DrawAim(input, hero, ability, GetViewport().GetMousePosition());
        }

        if (_hasSurface)
        {
            _mesh.SurfaceEnd();
        }
    }

    private void AddPulse(AbilityCast cast)
    {
        if (_matchController?.Config?.Units.FindAbility(cast.Ability) is not AbilityDefinition ability)
        {
            return;
        }

        bool isLine = ability.Targeting == AbilityTargeting.Direction;
        bool isParry = ability.Effect is RiposteDefinition;
        float radius = isParry || !cast.Target.IsNone ? (isParry || ability.Targeting is AbilityTargeting.FriendlyUnit or AbilityTargeting.EnemyUnit ? _unitPulseRadius : _buildingPulseRadius) : ability.Targeting == AbilityTargeting.Self ? ability.Effect?.Reach ?? 0f : 0f;
        Color colour = SidePaletteResource.Default.Of(cast.Side).Colour;
        float width = ability.Effect switch { PiercingLineDefinition line => line.Width, BurningLineDefinition line => line.Width, RollingBarrelDefinition barrel => barrel.Radius * 2f, _ => 0f };
        if (ability.Effect is BladeFanDefinition fan)
        {
            _pulses.AddRange(fan.EndsOf(cast.Position.ToGodot(), cast.Point.ToGodot()).Select(end => new Pulse(cast.Position.ToGodot(), end, 0f, fan.Width, colour, 0f)));
            NexusClashAudio.PlayCue(this, AudioCue.Shoot);
            return;
        }

        _pulses.Add(new Pulse(cast.Position.ToGodot(), cast.Point.ToGodot(), isLine ? 0f : Mathf.Max(radius, 1f), width, colour, 0f));
        NexusClashAudio.PlayCue(this, isLine || isParry ? AudioCue.Shoot : AudioCue.Build);
    }

    private void DrawPulse(Pulse pulse)
    {
        float share = pulse.Age / _pulseSeconds;
        Color colour = new(pulse.Colour, 1f - share);
        if (pulse.Radius > 0f)
        {
            AddRing(pulse.Point, pulse.Radius * Mathf.Sqrt(share), _lineThickness * 2f, colour);
        }
        else
        {
            AddBand(pulse.From, pulse.Point, pulse.Width * (1f - (share * 0.7f)), colour);
        }
    }

    private void DrawAim(HumanPlayerInput input, UnitView hero, AbilityDefinition ability, Vector2 cursor)
    {
        Vector3 from = hero.Position.ToGodot();
        if (ability.CastRange > 0f)
        {
            AddRing(from, ability.CastRange, _lineThickness, _rangeColour);
        }

        if (!input.TryAim(ability, cursor, out ICastTarget? target, out Vector3 point))
        {
            return;
        }

        if (ability.Targeting.NamesTarget())
        {
            foreach (ICastTarget candidate in input.TargetsOf(hero, ability).Where(candidate => candidate != target))
            {
                AddRing(candidate.GlobalPosition, RingRadiusOf(candidate), _lineThickness, _rangeColour);
            }

            if (target != null)
            {
                AddRing(target.GlobalPosition, RingRadiusOf(target), _lineThickness * 2f, ColourOf(input, hero, ability, target, default));
            }

            return;
        }

        Color colour = ColourOf(input, hero, ability, null, point);
        switch (ability.Effect)
        {
            case PiercingLineDefinition line:
                Vector3 heading = (point - from) with { Y = 0f };
                AddBand(from, from + (heading.Normalized() * line.LengthWith(StockOf(line.Good))), line.Width, new Color(_targetColour, 0.35f));
                break;
            case BurningLineDefinition line:
                AddBand(from, from + (((point - from) with { Y = 0f }).Normalized() * line.Length), line.Width, new Color(_targetColour, 0.35f));
                break;
            case BladeFanDefinition fan:
                foreach (Vector3 blade in fan.EndsOf(from, point))
                {
                    AddBand(from, blade, fan.Width, new Color(_targetColour, 0.35f));
                }

                break;
            case RollingBarrelDefinition barrel:
                Vector3 end = from + (((point - from) with { Y = 0f }).Normalized() * barrel.Length);
                AddBand(from, end, barrel.Radius * 2f, new Color(_targetColour, 0.35f));
                AddRing(end, barrel.BlastRadius, _lineThickness, _rangeColour);
                break;
            case SwingToEdgeDefinition swing:
                AddBand(from, point, swing.PathRadius * 2f, new Color(colour, 0.35f));
                AddRing(point, swing.EdgeReach, _lineThickness, colour);
                break;
            case DeployBuildingDefinition deploy:
                DrawFootprint(new DefinitionId(deploy.Building), point, colour);
                break;
            default:
                AddRing(point, Mathf.Max(ability.Effect?.Reach ?? 0f, 0.5f), _lineThickness, colour);
                break;
        }
    }

    private Color ColourOf(HumanPlayerInput input, UnitView hero, AbilityDefinition ability, ICastTarget? target, Vector3 point) =>
        input.WhyNoTarget(hero, ability, target, point) == null ? _targetColour : _refusedColour;

    /// <summary>The radius of a ring round <paramref name="target"/>, a Unit, building or Deposit.</summary>
    private float RingRadiusOf(ICastTarget target) => target switch
    {
        Building building => building.FootprintSize.Length() * 0.5f,
        Deposit deposit => deposit.FootprintSize.Length() * 0.5f,
        Unit unit => unit.CollisionRadius + _unitRingMargin,
        _ => 0.5f,
    };

    private int StockOf(string good) =>
        _matchController is { LastView: MatchView view } match && view.SideOf(match.LocalSide)?.Goods is { } goods ? goods[new DefinitionId(good)] : 0;

    /// <summary>The square on the Build grid the building would stand on.</summary>
    private void DrawFootprint(DefinitionId id, Vector3 point, Color colour)
    {
        if (_matchController is not { Definitions: MatchDefinitions definitions } match)
        {
            return;
        }

        BuildGrid grid = match.Simulation?.BuildGrid ?? BuildGrid.For(match.StartSettings());
        BuildingRecord record = definitions.GetBuilding(id);
        Vector3 centre = grid.CenterOf(record, grid.Near(record, point.ToNumerics())).ToGodot() with { Y = point.Y };
        System.Numerics.Vector2 size = BuildGrid.FootprintOf(record, BuildRotation.Deg0) * 0.5f;
        Vector3 x = new(size.X, 0f, 0f);
        Vector3 z = new(0f, 0f, size.Y);
        AddBand(centre - x - z, centre + x - z, _lineThickness, colour);
        AddBand(centre + x - z, centre + x + z, _lineThickness, colour);
        AddBand(centre + x + z, centre - x + z, _lineThickness, colour);
        AddBand(centre - x + z, centre - x - z, _lineThickness, colour);
    }

    private void AddRing(Vector3 centre, float radius, float thickness, Color colour)
    {
        float inner = Mathf.Max(0f, radius - thickness);
        for (int i = 0; i < RingSegments; i++)
        {
            Vector3 a = Vector3.Forward.Rotated(Vector3.Up, Mathf.Tau * i / RingSegments);
            Vector3 b = Vector3.Forward.Rotated(Vector3.Up, Mathf.Tau * (i + 1) / RingSegments);
            AddQuad(centre + (a * inner), centre + (a * radius), centre + (b * radius), centre + (b * inner), colour);
        }
    }

    private void AddBand(Vector3 from, Vector3 to, float width, Color colour)
    {
        Vector3 across = (to - from).Cross(Vector3.Up).Normalized() * (width * 0.5f);
        AddQuad(from - across, from + across, to + across, to - across, colour);
    }

    private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
    {
        if (!_hasSurface)
        {
            _hasSurface = true;
            _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        }

        foreach (Vector3 corner in (System.ReadOnlySpan<Vector3>)[a, b, c, a, c, d])
        {
            _mesh.SurfaceSetColor(colour);
            _mesh.SurfaceAddVertex(corner + (Vector3.Up * _heightOffset));
        }
    }

    /// <summary>An ability just used: a ring round <paramref name="Point"/>, or without a radius a line to there from <paramref name="From"/>.</summary>
    private readonly record struct Pulse(Vector3 From, Vector3 Point, float Radius, float Width, Color Colour, float Age);
}
