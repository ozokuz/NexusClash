using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings.ConstructionSite;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Production;
using NexusClash.World;
using RobotFactoryComponent = NexusClash.Entities.Buildings.RobotFactory.RobotFactory;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// The view of a building or Construction site, authored as inherited scenes under
/// Game/Entities/Buildings/. Once bound to the simulation's match it draws that building's state
/// (HP, construction, Deconstruct) and sends damage, builders and Deconstructs to the match; the
/// match runs its factory production and fires its Turret, and its factory and Turret parts are
/// views over that. A LAN Guest's views stay unbound and draw its match view (<see cref="ShowView"/>).
/// </summary>
public sealed partial class Building : SideEntity
{
    [Export] private BuildingType _buildingType = BuildingType.HQ;
    [Export] private Vector2 _footprintSize = new(4f, 4f);
    [Export] public BuildingDefinition? Definition { get; set; }
    [Export] private StaticBody3D? _hitBody;
    [Export] private CollisionShape3D? _hitShape;
    [Export] private NavigationFootprint? _navObstacle;
    [Export] private Node3D? _healthBarAnchor;
    [Export] private Node3D? _operationalVisuals;
    [Export] private ConstructionSiteVisuals? _constructionVisuals;
    [Export] private Node3D? _selectionOutline;
    [Export] private MeshInstance3D[] _sideMaterialSlots = [];
    /// <summary>Where each Side's building material comes from; the default palette when unset.</summary>
    [Export] private SidePaletteResource? _sidePalette;
    [Export] private AutomaticFactory? _automaticFactory;
    [Export] private RobotFactoryComponent? _robotFactory;
    [Export] private TurretBehavior? _turretBehavior;

    private bool _isUnderConstruction;
    private float _constructionDuration;
    private float _constructionElapsed;
    private float _operationalSightRange;
    private bool _destructionNotified;
    private bool _isRemoteView;
    private bool _viewShownOnce;
    private int _viewActiveBuilderCount;
    private SimulationMatch? _simulation;
    private EntityId _id;

    public event Action<Building>? ConstructionCompleted;
    public event Action<Building>? Destroyed;

    public BuildingType Type => _buildingType;

    /// <summary>True once the view draws a building of the simulation's match.</summary>
    public bool IsBound => _simulation != null;

    /// <summary>The building's entity id in the match; none while unbound.</summary>
    public EntityId Id => _id;

    /// <summary>Whether this node shows a LAN Guest's view of a Host building rather than a building of a local match.</summary>
    public bool IsRemoteView => _isRemoteView;
    public Vector2 FootprintSize => _footprintSize;
    public NavigationFootprint? NavObstacle => _navObstacle;
    public StaticBody3D? HitBody => _hitBody;
    public AutomaticFactory? AutomaticFactory => _automaticFactory;
    public RobotFactoryComponent? RobotFactory => _robotFactory;
    public TurretBehavior? Turret => _turretBehavior;
    public Node3D? OperationalVisuals => _operationalVisuals;
    public Node3D? ConstructionVisuals => _constructionVisuals;
    public bool IsUnderConstruction => _isUnderConstruction;
    public bool IsOperational => IsAlive && !_isUnderConstruction && !_isDeconstructing;
    public float ConstructionDuration => _constructionDuration;
    public float ConstructionElapsed => _constructionElapsed;
    public float ConstructionProgress => _constructionDuration <= 0f ? 1f : Mathf.Clamp(_constructionElapsed / _constructionDuration, 0f, 1f);
    public float ConstructionRemainingSeconds => _isUnderConstruction ? Mathf.Max(0f, _constructionDuration - _constructionElapsed) : 0f;
    public int ActiveBuilderCount => GetActiveBuilderCount();
    public float ConstructionSpeedMultiplier => CalculateConstructionSpeedMultiplier(ActiveBuilderCount, MatchController.FindFor(this)?.Config);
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

    public static float CalculateConstructionSpeedMultiplier(int activeBuilderCount, MatchConfig? config = null)
    {
        if (activeBuilderCount <= 0)
        {
            return 0f;
        }

        MatchConfigSnapshot? defaults = config == null ? MatchConfigSnapshot.GetDefault() : null;
        float maxMult = config != null ? config.ConstructionMaxSpeedMultiplier : defaults!.ConstructionMaxSpeedMultiplier;
        float decay = config != null ? config.ConstructionAdditionalBuilderDecay : defaults!.ConstructionAdditionalBuilderDecay;
        return maxMult - (maxMult - 1f) * Mathf.Pow(decay, activeBuilderCount - 1);
    }

    public bool IsResourceStation => BuildingCatalog.IsResourceStation(_buildingType);
    public bool IsAutomaticFactory => BuildingCatalog.IsAutomaticFactory(_buildingType);
    public bool IsRobotFactory => BuildingCatalog.IsRobotFactory(_buildingType);
    public bool IsFactory => BuildingCatalog.IsFactory(_buildingType);
    public bool IsTurret => _buildingType == BuildingType.Turret;
    public override float HealthBarHeight => _healthBarAnchor != null && GodotObject.IsInstanceValid(_healthBarAnchor)
        ? _healthBarAnchor.Position.Y
        : (_buildingType == BuildingType.HQ ? 3.7f : (_buildingType == BuildingType.Turret ? 2.6f : 3.0f));
    public override float HealthBarWidth => Mathf.Clamp(_footprintSize.X * 0.72f, 1.8f, 3.2f);

    public override void _Ready()
    {
        if (_selectionOutline != null && GodotObject.IsInstanceValid(_selectionOutline))
        {
            SetSelectionIndicator(_selectionOutline);
        }

        base._Ready();
    }

    public bool TryGetStationResourceType(out RawResourceType resourceType)
    {
        return BuildingCatalog.TryGetStationResourceType(_buildingType, out resourceType);
    }

    public void ConfigureBuilding(SideId ownerSide, BuildingType type, Vector2 footprint, MatchConfig? config)
    {
        _buildingType = type;
        _footprintSize = footprint.LengthSquared() > 0.01f
            ? footprint
            : (config != null ? config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type));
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

        BuildingTuning tuning = ResolveTuning(type, config);
        _operationalSightRange = tuning.SightRange;
        string displayName = Definition != null && !string.IsNullOrEmpty(Definition.DisplayName)
            ? Definition.DisplayName
            : BuildingCatalog.GetDisplayName(type);
        InitializeEntity(ownerSide, displayName, tuning.MaxHp, tuning.SightRange);
        EnsureProductionComponent();
        ApplyVisualState();
    }

    public void StartConstruction(
        SideId ownerSide,
        BuildingType type,
        Vector2 footprint,
        MatchConfig? config,
        Node3D? operational = null,
        Node3D? construction = null,
        Node3D? selectionOutlineOverride = null)
    {
        _buildingType = type;
        _footprintSize = footprint.LengthSquared() > 0.01f
            ? footprint
            : (config != null ? config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type));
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

        BuildingTuning tuning = ResolveTuning(type, config);
        _operationalSightRange = tuning.SightRange;
        _constructionDuration = Mathf.Max(0f, tuning.ConstructionSeconds);
        _constructionElapsed = 0f;
        _isUnderConstruction = _constructionDuration > 0f;

        float initialSightRange = _isUnderConstruction
            ? (config != null ? config.ConstructionSiteSightRange : MatchConfigSnapshot.GetDefault().ConstructionSiteSightRange)
            : tuning.SightRange;
        string displayName = Definition != null && !string.IsNullOrEmpty(Definition.DisplayName)
            ? Definition.DisplayName
            : BuildingCatalog.GetDisplayName(type);
        InitializeEntity(ownerSide, displayName, tuning.MaxHp, initialSightRange);

        EnsureProductionComponent();
        ApplyVisualState();
        UpdateConstructionVisualProgress();
    }

    private void EnsureProductionComponent()
    {
        if (BuildingCatalog.IsAutomaticFactory(_buildingType))
        {
            if (_automaticFactory == null)
            {
                _automaticFactory = new AutomaticFactory { Name = "AutomaticFactory" };
                AddChild(_automaticFactory);
            }
        }
        else if (BuildingCatalog.IsRobotFactory(_buildingType))
        {
            if (_robotFactory == null)
            {
                _robotFactory = new RobotFactoryComponent { Name = "RobotFactory" };
                AddChild(_robotFactory);
            }

            _robotFactory.BindToBuilding(this);
        }
        else if (_buildingType == BuildingType.Turret)
        {
            if (_turretBehavior == null)
            {
                _turretBehavior = new TurretBehavior { Name = "TurretBehavior" };
                AddChild(_turretBehavior);
            }
        }
    }

    /// <summary>Finishes construction at once (staging and tests): through the match when bound.</summary>
    public void CompleteConstruction()
    {
        if (!_isUnderConstruction)
        {
            return;
        }

        if (_simulation != null && _simulation.FinishConstruction(_id) && BoundState is BuildingState state)
        {
            SyncView(state);
            MatchController.FindFor(this)?.RefreshViewBetweenTicks();
            return;
        }

        OnConstructionCompleted();
    }

    private void OnConstructionCompleted()
    {
        _isUnderConstruction = false;
        _constructionElapsed = _constructionDuration;
        _viewActiveBuilderCount = 0;
        SetSightRange(_operationalSightRange);
        ApplyVisualState();
        var match = MatchController.FindFor(this);
        SideId? controlledSide = match != null ? match.ControlledSide : SideId.Cyan;
        if (Side == controlledSide)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Build);
        }
        ConstructionCompleted?.Invoke(this);
    }

    private int GetActiveBuilderCount()
    {
        if (!_isUnderConstruction || !IsAlive)
        {
            return 0;
        }

        if (_isRemoteView)
        {
            return _viewActiveBuilderCount;
        }

        return _simulation != null ? _simulation.CountActiveBuilders(_id) : 0;
    }

    /// <summary>
    /// Draws this node as a LAN Guest's view of the Host's building: no match runs behind it, so it
    /// takes no part in navigation or production and shows what <paramref name="view"/> holds. A
    /// remembered building (seen before, out of sight now) keeps what it last showed.
    /// </summary>
    internal void ShowView(BuildingView view)
    {
        if (!_isRemoteView)
        {
            BecomeRemoteView();
        }

        if (view.IsRemembered || view.Hp is not int hp)
        {
            return;
        }

        ShowConstruction(hp, view.MaxHp, view.IsUnderConstruction ?? false, view.ConstructionProgress ?? 1f, view.Detail?.Builders ?? 0);
        ShowRemoval(view.IsDeconstructing ?? false, view.DeconstructProgress ?? 0f, view.Detail?.UnderAttackSeconds ?? 0f);
        if (view.Detail is BuildingDetail detail)
        {
            if (detail.RobotFactory is FactoryView queue)
            {
                _robotFactory?.ShowView(queue);
            }

            if (detail.AutomaticFactory is FactoryView cycle)
            {
                _automaticFactory?.ShowView(cycle);
            }
        }
    }

    /// <summary>Makes this node a LAN Guest's view of a Host building before any view of it arrives.</summary>
    internal void BecomeRemoteView()
    {
        _isRemoteView = true;
        NavigationFootprint? obstacle = NavObstacle;
        if (obstacle != null)
        {
            obstacle.BlocksNavigation = false;
        }

        _automaticFactory?.SetProcess(false);
        _robotFactory?.SetProcess(false);
        _turretBehavior?.SetProcess(false);
    }

    /// <summary>Stages this building outside a match (screenshots, tests) as a Construction site <paramref name="progress"/> built.</summary>
    internal void StageConstruction(float progress) => ShowConstruction(MaxHp, MaxHp, underConstruction: true, progress, activeBuilderCount: 0);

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
            MatchConfig? siteConfig = MatchController.FindFor(this)?.Config;
            float siteSight = siteConfig != null
                ? siteConfig.ConstructionSiteSightRange
                : MatchConfigSnapshot.GetDefault().ConstructionSiteSightRange;
            SetSightRange(_isUnderConstruction ? siteSight : _operationalSightRange);
            ApplyVisualState();

            if (wasUnderConstruction && !_isUnderConstruction && _viewShownOnce)
            {
                ConstructionCompleted?.Invoke(this);
            }
        }

        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }

        _viewShownOnce = true;
    }

    /// <summary>
    /// Adds this building's net id to the state hash; the simulation's match hashes the building,
    /// its Turret and its factory production.
    /// </summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(NetId);
    }

    public void DestroyBuilding()
    {
        if (IsAlive)
        {
            TakeDamage(CurrentHp);
        }
        else
        {
            NotifyDestroyedOnce();
            QueueFree();
        }
    }

    public void SetNavObstacle(NavigationFootprint? obstacle)
    {
        _navObstacle = obstacle;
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

    /// <summary>Stops this building blocking navigation and hits, and syncs the match's navigation.</summary>
    private void ReleaseFootprint()
    {
        NavigationFootprint? obs = NavObstacle;
        if (obs != null && GodotObject.IsInstanceValid(obs))
        {
            obs.BlocksNavigation = false;
        }

        StaticBody3D? body = HitBody;
        if (body != null && GodotObject.IsInstanceValid(body))
        {
            body.CollisionLayer = 0;
            body.CollisionMask = 0;
        }

        if (_isRemoteView)
        {
            return;
        }

        var match = MatchController.FindFor(this);
        if (_simulation != null)
        {
            match?.ApplyBuildingRemovalsOutsideTick();
        }
        else
        {
            match?.SyncNavigation();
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
        Destroyed?.Invoke(this);
    }

    private static BuildingTuning GetDefaultBuildingTuning(BuildingType type)
    {
        return MatchConfigSnapshot.GetDefault().GetBuildingTuning(type);
    }

    private BuildingTuning ResolveTuning(BuildingType type, MatchConfig? config)
    {
        if (config != null)
        {
            return config.GetBuildingTuning(type);
        }

        return Definition != null ? Definition.ToBuildingTuning() : GetDefaultBuildingTuning(type);
    }
}
