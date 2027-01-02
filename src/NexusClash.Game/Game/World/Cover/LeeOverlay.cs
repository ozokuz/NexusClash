using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Systems.Construction;

namespace NexusClash.World.Cover;

/// <summary>
/// Shows what lies in the lee of the coming Storm, authored in lee_overlay.tscn: the open covered ground from the Omen on, what the building in hand would cover, and an outline on the
/// trees that keep the Storm off a building, while the player places one or has Workers selected who could fell them. A second one, air_overlay.tscn, shows in the same way where people
/// can breathe, or where it is warm. All of it comes from the local viewer's view.
/// </summary>
public sealed partial class LeeOverlay : Node3D
{
    private static readonly StringName _yaw = "wind_yaw";
    private static readonly StringName _strength = "strength";

    [Export] private MatchController? _matchController;
    [Export] private BuildingPlacementController? _placement;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private CoverGround _ground = null!;
    [Export] private CoverGround _gained = null!;
    [Export] private CoverGround _shared = null!;
    [Export] private Material? _outline;

    /// <summary>On for the overlay of the air to breathe or of the warm ground, which shows only while the player places something; off for that of the cover from the coming Storm.</summary>
    [Export] private bool _isOfAir;

    /// <summary>How strongly the covered ground shows while the Storm is on and nobody places anything.</summary>
    [Export] private float _stormStrength = 0.6f;

    private readonly HashSet<EntityId> _outlined = [];
    private int _drawnVersion = -1;
    private KnownCover? _drawn;
    private (DefinitionId Type, BuildPlacement Place, int Version)? _planned;

    /// <summary>The covered ground.</summary>
    public CoverGround Ground => _ground;

    /// <summary>The ground that the building in hand would bring under cover.</summary>
    public CoverGround Gained => _gained;

    /// <summary>The ground it would give a part of the cover it needs.</summary>
    public CoverGround Shared => _shared;

    /// <summary>The Deposits with an outline.</summary>
    public IReadOnlySet<EntityId> Outlined => _outlined;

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

    public override void _Process(double delta)
    {
        // The ghost moves between two views.
        if (_placement is { IsPlacing: true } || _planned != null)
        {
            DrawPlanned();
        }
    }

    private KnownCover? CoverShown => _isOfAir ? _matchController?.AirCover ?? _matchController?.WarmGround : _matchController?.Cover;

    private bool IsPlacing => _placement is { IsPlacing: true, IsDrawingRoad: false };

    private void Draw(MatchView view)
    {
        KnownCover? cover = CoverShown;
        bool isShown = cover is { IsKnown: true } && (IsPlacing || (!_isOfAir && view.Weather is { Phase: WeatherPhase.Omen or WeatherPhase.Storm }));
        if (!isShown)
        {
            _ground.Clear();
            _drawn = null;
        }
        else if (_drawn != cover || _drawnVersion != cover!.Version)
        {
            (_drawn, _drawnVersion) = (cover, cover!.Version);
            _ground.Draw(Enumerable.Range(0, cover.Map.CellsX * cover.Map.CellsZ).Where(cover.IsMarked), cover.Map, _matchController!.Map?.Terrain, cell => cover.IsOpen(cell) && cover.ShareAt(cell) < CoverMap.Full);
        }

        if (isShown)
        {
            float strength = IsPlacing || view.Weather is not { Phase: WeatherPhase.Storm } ? 1f : _stormStrength;
            float yaw = (_isOfAir ? null : Kind(view)?.YawIn(view.Weather?.WindYaw)) ?? 0f;
            foreach (ShaderMaterial look in new[] { _ground, _gained, _shared }.Select(ground => ground.MaterialOverride).OfType<ShaderMaterial>())
            {
                look.SetShaderParameter(_yaw, yaw);
                look.SetShaderParameter(_strength, look == _ground.MaterialOverride ? strength : 1f);
            }
        }

        DrawPlanned();
        if (_outline != null)
        {
            DrawOutlines(view, cover);
        }
    }

    private Environments.CoverKindDefinition? Kind(MatchView view) => view.Weather is { } weather ? _matchController!.Config.PlayedEnvironment.CoverIn(weather.KnownNumber) : null;

    /// <summary>What the building in hand would cover where its ghost stands.</summary>
    private void DrawPlanned()
    {
        if (!IsPlacing || _matchController is not { Definitions: { } definitions } match || CoverShown is not { IsKnown: true } cover || _placement!.PreviewState == Entities.Buildings.PlacementPreviewState.Invalid)
        {
            _planned = null;
            _gained.Clear();
            _shared.Clear();
            return;
        }

        PlacementValidationResult at = _placement.LastValidation;
        (DefinitionId ActiveBuildingType, BuildPlacement Placement, int Version) planned = (_placement.ActiveBuildingType, at.Placement, cover.Version);
        if (planned == _planned)
        {
            return;
        }

        _planned = planned;
        IReadOnlyDictionary<int, bool> cells = cover.CellsBehind(definitions.GetBuilding(_placement.ActiveBuildingType), at.PlacementPosition.ToNumerics(), at.Placement);
        int[] open = [.. cells.Keys.Where(cell => cover.ShareAt(cell) < CoverMap.Full && cover.IsOpen(cell))];
        _gained.Draw(open.Where(cell => cells[cell]), cover.Map, match.Map?.Terrain);
        _shared.Draw(open.Where(cell => !cells[cell]), cover.Map, match.Map?.Terrain);
    }

    private void DrawOutlines(MatchView view, KnownCover? cover)
    {
        bool isWanted = cover is { IsKnown: true } && (IsPlacing || _playerInput?.HasGatherersSelected == true);
        HashSet<EntityId> guards = isWanted ? [.. cover!.Guards(view, IsPlacing ? _placement!.PlannedFootprint : null)] : [];
        foreach (EntityId gone in _outlined.Where(id => !guards.Contains(id)).ToArray())
        {
            _outlined.Remove(gone);
            Outline(gone, null);
        }

        foreach (EntityId guard in guards.Where(id => !_outlined.Contains(id)))
        {
            _outlined.Add(guard);
            Outline(guard, _outline);
        }
    }

    private void Outline(EntityId id, Material? outline)
    {
        if (_matchController!.TryGetDeposit(id, out Deposit? deposit))
        {
            deposit.Outline = outline;
        }
    }
}
