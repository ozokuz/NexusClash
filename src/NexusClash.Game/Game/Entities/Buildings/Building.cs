using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings.ConstructionSite;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Entities.Units.Worker;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Production;
using NexusClash.Ui.Hud.Reasons;
using NexusClash.Ui.World;
using NexusClash.World;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// The view of a building or Construction site, authored as inherited scenes under
/// Game/Entities/Buildings/. On the Host, a Guest and in a Replay alike it draws the building as the
/// local viewer's match view shows it (<see cref="ShowView"/>): HP, construction and Deconstruct; the
/// match runs its factory production and fires its Turret, and its factory and Turret parts are
/// views over that. A node on the Host is bound to the match it draws; a LAN Guest's is a remote view.
/// </summary>
public sealed partial class Building : SideEntity
{
    [Export] private Vector2 _footprintSize = new(4f, 4f);
    /// <summary>What this building is; null on a scene instance not set up yet.</summary>
    [Export] public BuildingDefinition? Definition { get; set; }
    [Export] private StaticBody3D? _hitBody;
    [Export] private CollisionShape3D? _hitShape;
    [Export] private Node3D? _healthBarAnchor;
    [Export] private Node3D? _operationalVisuals;
    [Export] private ConstructionSiteVisuals? _constructionVisuals;
    [Export] private Node3D? _selectionOutline;
    [Export] private NoCrewIcon? _noCrewIcon;
    [Export] private RecipeSwitchIcon? _recipeSwitchIcon;
    [Export] private HaulingIcons? _haulingIcons;
    [Export] private BuildingConditionIcon? _conditionIcon;
    [Export] private MeshInstance3D[] _sideMaterialSlots = [];
    /// <summary>What a Side's Rule state piles up around its starting HQ, from the first level on: at each level it and those before it show.</summary>
    [Export] private Node3D[] _levelVisuals = [];
    /// <summary>Where each Side's building material comes from; the default palette when unset.</summary>
    [Export] private SidePaletteResource? _sidePalette;

    /// <summary>The lamp of its own model that shows its power; none for a building that gets a post with one.</summary>
    [Export] private MeshInstance3D? _powerLamp;

    /// <summary>Where wires reach its own model.</summary>
    [Export] private Node3D? _wirePoint;

    /// <summary>The top of its chimney, which smokes while its fire burns.</summary>
    [Export] private Node3D? _smokePoint;
    [Export] private AutomaticFactory? _automaticFactory;
    [Export] private ProductionBuilding? _productionBuilding;
    [Export] private TurretBehavior? _turretBehavior;

    private bool _isUnderConstruction;
    private bool _isBroken;
    private float _constructionDuration;
    private float _constructionElapsed;
    private float _operationalSightRange;
    private bool _destructionNotified;
    private bool _isRemoteView;
    private int _viewActiveBuilderCount;
    private SimulationMatch? _simulation;

    /// <summary>The definition id of this building; the default id, naming nothing, before it is set up.</summary>
    public DefinitionId Type => Definition?.DefinitionId ?? default;

    /// <summary>True once the view draws a building of the simulation's match.</summary>
    public bool IsBound => _simulation != null;

    /// <summary>Whether this node shows a LAN Guest's view of a Host building rather than a building of a local match.</summary>
    public bool IsRemoteView => _isRemoteView;
    public Vector2 FootprintSize => _footprintSize;
    public StaticBody3D? HitBody => _hitBody;
    public AutomaticFactory? AutomaticFactory => _automaticFactory;
    public NoCrewIcon? NoCrewIcon => _noCrewIcon;
    public RecipeSwitchIcon? RecipeSwitchIcon => _recipeSwitchIcon;
    public HaulingIcons? HaulingIcons => _haulingIcons;
    public BuildingConditionIcon? ConditionIcon => _conditionIcon;
    public ProductionBuilding? ProductionBuilding => _productionBuilding;
    public TurretBehavior? Turret => _turretBehavior;
    public Node3D? OperationalVisuals => _operationalVisuals;
    public Node3D? ConstructionVisuals => _constructionVisuals;
    public bool IsUnderConstruction => _isUnderConstruction;
    public bool IsOperational => IsAlive && !_isUnderConstruction && !_isDeconstructing && !_isBroken;
    public float ConstructionDuration => _constructionDuration;
    public float ConstructionElapsed => _constructionElapsed;
    public float ConstructionProgress => _constructionDuration <= 0f ? 1f : Mathf.Clamp(_constructionElapsed / _constructionDuration, 0f, 1f);
    public float ConstructionRemainingSeconds => _isUnderConstruction ? Mathf.Max(0f, _constructionDuration - _constructionElapsed) : 0f;
    public int ActiveBuilderCount => GetActiveBuilderCount();
    public float ConstructionSpeedMultiplier => CalculateConstructionSpeedMultiplier(ActiveBuilderCount, ConfigOrThrow);

    /// <summary>The match config this view was set up with (<see cref="ConfigureBuilding"/>, <see cref="StartConstruction"/>); null before.</summary>
    public MatchConfig? Config { get; private set; }

    private MatchConfig ConfigOrThrow => Config ?? throw new InvalidOperationException($"{Name} was never set up with a match config.");
    public float EffectiveConstructionRemainingSeconds
    {
        get
        {
            if (!_isUnderConstruction)
            {
                return 0f;
            }

            float remainingBase = Mathf.Max(0f, _constructionDuration - _constructionElapsed);
            float mult = ConstructionSpeedMultiplier;
            return mult > 0f ? remainingBase / mult : remainingBase;
        }
    }

    public static float CalculateConstructionSpeedMultiplier(int activeBuilderCount, MatchConfig config)
    {
        if (activeBuilderCount <= 0)
        {
            return 0f;
        }

        float maxMult = config.ConstructionMaxSpeedMultiplier;
        float decay = config.ConstructionAdditionalBuilderDecay;
        return maxMult - (maxMult - 1f) * Mathf.Pow(decay, activeBuilderCount - 1);
    }

    public bool IsResourceStation => Definition?.IsResourceStation ?? false;
    public bool IsAutomaticFactory => Definition?.IsAutomaticFactory ?? false;
    public bool IsProductionBuilding => Definition?.IsProductionBuilding ?? false;
    public bool IsFactory => Definition?.IsFactory ?? false;
    public bool IsTurret => Definition?.IsTurret ?? false;
    public bool IsHq => Definition?.IsHq ?? false;
    public bool IsMunitionsFactory => !string.IsNullOrEmpty(Definition?.RearmGood);
    public override float HealthBarHeight => _healthBarAnchor != null && GodotObject.IsInstanceValid(_healthBarAnchor)
        ? _healthBarAnchor.Position.Y
        : 3.0f;
    public override float HealthBarWidth => Mathf.Clamp(_footprintSize.X * 0.72f, 1.8f, 3.2f);

    public override void _Ready()
    {
        if (_selectionOutline != null && GodotObject.IsInstanceValid(_selectionOutline))
        {
            SetSelectionIndicator(_selectionOutline);
        }

        base._Ready();
    }

    public bool TryGetStationGood(out DefinitionId good)
    {
        good = Definition?.StationGoodId ?? default;
        return IsResourceStation;
    }

    public void ConfigureBuilding(SideId ownerSide, DefinitionId type, Vector2 footprint, MatchConfig config)
    {
        Definition = DefinitionFor(type, config);
        _footprintSize = footprint.LengthSquared() > 0.01f
            ? footprint
            : config.GetBuildingFootprint(type);
        _isUnderConstruction = false;
        _constructionDuration = 0f;
        _constructionElapsed = 0f;
        _destructionNotified = false;

        if (_selectionOutline != null && GodotObject.IsInstanceValid(_selectionOutline))
        {
            SetSelectionIndicator(_selectionOutline);
        }

        ApplyFootprintGeometry(_footprintSize);
        _constructionVisuals?.ApplyFootprint(_footprintSize);
        ApplySideMaterials(ownerSide);

        Config = config;
        _operationalSightRange = Definition.SightRange;
        InitializeEntity(ownerSide, Definition.DisplayName, Definition.MaxHp, Definition.SightRange);
        EnsureProductionComponent();
        ApplyVisualState();
    }

    public void StartConstruction(
        SideId ownerSide,
        DefinitionId type,
        Vector2 footprint,
        MatchConfig config,
        Node3D? operational = null,
        Node3D? construction = null,
        Node3D? selectionOutlineOverride = null)
    {
        Definition = DefinitionFor(type, config);
        _footprintSize = footprint.LengthSquared() > 0.01f
            ? footprint
            : config.GetBuildingFootprint(type);
        if (operational != null)
        {
            _operationalVisuals = operational;
        }

        if (construction is ConstructionSiteVisuals siteVisuals)
        {
            _constructionVisuals = siteVisuals;
        }

        _destructionNotified = false;

        Node3D? activeOutline = selectionOutlineOverride ?? _selectionOutline;
        if (activeOutline != null && GodotObject.IsInstanceValid(activeOutline))
        {
            SetSelectionIndicator(activeOutline);
        }

        ApplyFootprintGeometry(_footprintSize);
        _constructionVisuals?.ApplyFootprint(_footprintSize);
        ApplySideMaterials(ownerSide);

        Config = config;
        _operationalSightRange = Definition.SightRange;
        _constructionDuration = Mathf.Max(0f, Definition.ConstructionSeconds);
        _constructionElapsed = 0f;
        _isUnderConstruction = _constructionDuration > 0f;

        float initialSightRange = _isUnderConstruction
            ? config.ConstructionSiteSightRange
            : Definition.SightRange;
        InitializeEntity(ownerSide, Definition.DisplayName, Definition.MaxHp, initialSightRange);

        EnsureProductionComponent();
        ApplyVisualState();
        UpdateConstructionVisualProgress();
    }

    private static BuildingDefinition DefinitionFor(DefinitionId type, MatchConfig config) =>
        config.Buildings.Find(type) ?? throw new InvalidOperationException($"The match has no building \"{type}\".");

    private void EnsureProductionComponent()
    {
        if (IsAutomaticFactory)
        {
            if (_automaticFactory == null)
            {
                _automaticFactory = new AutomaticFactory { Name = "AutomaticFactory" };
                AddChild(_automaticFactory);
            }
        }
        else if (IsProductionBuilding)
        {
            if (_productionBuilding == null)
            {
                _productionBuilding = new ProductionBuilding { Name = "ProductionBuilding" };
                AddChild(_productionBuilding);
            }

            _productionBuilding.BindToBuilding(this);
        }
        else if (IsTurret)
        {
            if (_turretBehavior == null)
            {
                _turretBehavior = new TurretBehavior { Name = "TurretBehavior" };
                AddChild(_turretBehavior);
            }
        }
    }

    /// <summary>
    /// The local viewer saw the match finish this building's construction (its
    /// <see cref="ConstructionFinished"/> event): the view finishes it now if it has not yet, the
    /// local player's own building plays the Build cue.
    /// </summary>
    internal void ShowConstructionFinished()
    {
        if (!IsAlive)
        {
            return;
        }

        if (_isUnderConstruction)
        {
            _isUnderConstruction = false;
            _constructionElapsed = _constructionDuration;
            _viewActiveBuilderCount = 0;
            SetSightRange(_operationalSightRange);
            ApplyVisualState();
        }

        var match = MatchController.FindFor(this);
        SideId? controlledSide = match != null ? match.ControlledSide : SideId.Cyan;
        if (Side == controlledSide)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Build);
        }
    }

    private int GetActiveBuilderCount()
    {
        if (!_isUnderConstruction || !IsAlive)
        {
            return 0;
        }

        return ShownDetail?.Builders ?? _viewActiveBuilderCount;
    }

    /// <summary>What <paramref name="side"/> opens with; a neutral building's nothing.</summary>
    private IEnumerable<OpeningUnits> OpeningUnitsOf(SideId side) => side == SideId.Neutral ? [] : Config?.FactionOf(side).OpeningUnits ?? [];

    /// <summary>One sign at most says why it stands still: with the one that knows the whole chain in the HUD, the icons for single reasons stay away.</summary>
    private void ShowIcons(BuildingView view)
    {
        bool hasSign = StandstillSign.IsFor(view);
        _noCrewIcon?.ShowFor(view, Definition, OpeningUnitsOf(view.Side));
        _recipeSwitchIcon?.ShowFor(view, view.Switching == null ? null : MatchController.FindFor(this)?.Definitions);
        _conditionIcon?.ShowFor(view);
        _haulingIcons?.ShowFor(view, _footprintSize, isStopSignShown: hasSign || _noCrewIcon?.Visible == true);
        if (hasSign)
        {
            _noCrewIcon?.Hide();
            _conditionIcon?.Hide();
        }

        // They hang in the same place. Nobody can work in a building that is frozen shut, and a cold one without a crew needs that first.
        if (view.Conditions.HasFlag(BuildingConditionFlags.Frozen))
        {
            _noCrewIcon?.Hide();
        }
        else if (view.Conditions == BuildingConditionFlags.Cold && _noCrewIcon?.Visible == true)
        {
            _conditionIcon?.Hide();
        }
    }

    /// <summary>
    /// Draws the building as <paramref name="view"/> shows it. A remembered building (seen before,
    /// out of sight now) keeps what it last showed.
    /// </summary>
    internal void ShowView(BuildingView view)
    {
        ShowIcons(view);
        if (view.IsRemembered || view.Hp is not int hp)
        {
            return;
        }

        _isBroken = view.Conditions.HasFlag(BuildingConditionFlags.Broken);
        ShowConstruction(hp, view.MaxHp, view.IsUnderConstruction ?? false, view.ConstructionProgress ?? 1f, view.Detail?.Builders ?? 0);
        ShowRemoval(view.IsDeconstructing ?? false, view.DeconstructProgress ?? 0f, view.Detail?.UnderAttackSeconds ?? 0f);
        ShowPlace(view);
        ShowUpgrade(view.Upgrade, view.Folding != null);
        ShowTier(view);
        ShowSigns(view.KnowHow);
        if (_smoke != null)
        {
            _smoke.Emitting = view.Conditions.HasFlag(BuildingConditionFlags.Smokes);
        }

        ShowGoods(view);
        ShowPower(view.Power);
        ShowSnow(view.Conditions);
        _turretBehavior?.SyncView();
        if (view.Detail is BuildingDetail detail)
        {
            if (detail.ProductionBuilding != null)
            {
                _productionBuilding?.NotifyProductionChanged();
            }

            if (detail.AutomaticFactory != null)
            {
                _automaticFactory?.NotifyProductionChanged();
            }
        }
    }

    /// <summary>Makes this node a LAN Guest's view of a Host building before any view of it arrives.</summary>
    internal void BecomeRemoteView()
    {
        _isRemoteView = true;
        _automaticFactory?.SetProcess(false);
        _productionBuilding?.SetProcess(false);
        _turretBehavior?.SetProcess(false);
    }

    /// <summary>Stages this building outside a match (screenshots, tests) as a Construction site <paramref name="progress"/> built.</summary>
    internal void StageConstruction(float progress) => ShowConstruction(MaxHp, MaxHp, underConstruction: true, progress, activeBuilderCount: 0);

    /// <summary>Shows a building outside any match as finished (screenshot previews, scene tests).</summary>
    internal void ShowUnboundFinished() => ShowConstruction(MaxHp, MaxHp, underConstruction: false, 1f, activeBuilderCount: 0);

    private void ShowConstruction(int hp, int maxHp, bool underConstruction, float progress, int activeBuilderCount)
    {
        ShowHealth(hp, maxHp);
        bool wasUnderConstruction = _isUnderConstruction;
        bool stateChanged = wasUnderConstruction != underConstruction;
        _isUnderConstruction = underConstruction;
        _viewActiveBuilderCount = underConstruction ? Mathf.Max(0, activeBuilderCount) : 0;
        if (_constructionDuration > 0f)
        {
            _constructionElapsed = underConstruction
                ? Mathf.Clamp(progress, 0f, 1f) * _constructionDuration
                : _constructionDuration;
        }

        if (stateChanged)
        {
            SetSightRange(_isUnderConstruction ? ConstructionSiteSightRange() : _operationalSightRange);
            ApplyVisualState();
        }

        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }
    }

    public void SetHitBody(StaticBody3D? body)
    {
        _hitBody = body;
    }

    public override Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector3 center = IsInsideTree() ? GlobalPosition : Position;
        float halfX = _footprintSize.X * 0.5f;
        float halfZ = _footprintSize.Y * 0.5f;
        return new Vector3(
            Mathf.Clamp(fromWorldPosition.X, center.X - halfX, center.X + halfX),
            center.Y,
            Mathf.Clamp(fromWorldPosition.Z, center.Z - halfZ, center.Z + halfZ));
    }

    protected override void OnBeforeDeath()
    {
        ReleaseFootprint();
        NotifyDestroyedOnce();
    }

    /// <summary>Takes this building's hit body out of collisions; the match takes its footprint out of the navmesh.</summary>
    private void ReleaseFootprint()
    {
        StaticBody3D? body = HitBody;
        if (body != null && GodotObject.IsInstanceValid(body))
        {
            body.CollisionLayer = 0;
            body.CollisionMask = 0;
        }
    }

    protected override void OnDeath()
    {
        QueueFree();
    }

    public override void _ExitTree()
    {
        NotifyDestroyedOnce();
    }

    private void NotifyDestroyedOnce()
    {
        if (_destructionNotified)
        {
            return;
        }

        _destructionNotified = true;
        MatchController.FindFor(this)?.UnregisterBuilding(this);
    }

}
