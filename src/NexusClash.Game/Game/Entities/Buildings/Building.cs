using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings.ConstructionSite;
using NexusClash.Entities.Buildings.Turret;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Production;
using NexusClash.World;
using RobotFactoryComponent = NexusClash.Entities.Buildings.RobotFactory.RobotFactory;

namespace NexusClash.Entities.Buildings;

/// <summary>
/// Runtime entity for all both sides' buildings and Construction sites.
/// Authored as inherited scenes under Game/Entities/Buildings/.
/// </summary>
public sealed partial class Building : SideEntity
{
    [Export] private BuildingType _buildingType = BuildingType.HQ;
    [Export] private Vector2 _footprintSize = new(4f, 4f);
    [Export] public BuildingDefinition? Definition { get; set; }
    [Export] private StaticBody3D? _hitBody;
    [Export] private CollisionShape3D? _hitShape;
    [Export] private NavigationObstacle3D? _navObstacle;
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
    private bool _isNetworkProxy;
    private bool _replicatedStateAppliedOnce;
    private int _replicatedActiveBuilderCount;
    private readonly List<WorkerBehavior> _assignedBuilders = new();

    public event Action<Building>? ConstructionCompleted;
    public event Action<Building>? Destroyed;

    public BuildingType Type => _buildingType;
    public bool IsNetworkProxy => _isNetworkProxy;
    public Vector2 FootprintSize => _footprintSize;
    public NavigationObstacle3D? NavObstacle => _navObstacle;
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

    public void CompleteConstruction()
    {
        if (!_isUnderConstruction)
        {
            return;
        }

        _isUnderConstruction = false;
        _constructionElapsed = _constructionDuration;
        _replicatedActiveBuilderCount = 0;
        SetSightRange(_operationalSightRange);
        ApplyVisualState();
        var match = MatchController.FindFor(this);
        SideId? controlledSide = match != null ? match.ControlledSide : SideId.Cyan;
        if (Side == controlledSide)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Build);
        }
        ConstructionCompleted?.Invoke(this);
        _assignedBuilders.Clear();
    }

    /// <summary>
    /// Advances this building and its components (Turret, factories) by one simulation tick.
    /// </summary>
    public void TickSimulation(float tickSeconds, MatchController match)
    {
        if (_isNetworkProxy)
        {
            return;
        }

        TickDeconstruct(tickSeconds, match);
        if (!IsAlive)
        {
            return;
        }

        TickConstruction(tickSeconds, match);
        TickRegeneration(tickSeconds, match);
        _turretBehavior?.TickTurret(tickSeconds, match);
        _robotFactory?.TickProduction(tickSeconds, match);
        _automaticFactory?.TickProduction(tickSeconds, match);
    }

    public void TickRegeneration(float deltaTime, MatchController? match = null)
    {
        if (!IsAlive || _isNetworkProxy || deltaTime <= 0f)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller != null && controller.HasMatchEnded)
        {
            return;
        }

        MatchConfig? config = controller?.Config;
        MatchConfigSnapshot? defaults = config == null ? MatchConfigSnapshot.GetDefault() : null;
        float delaySeconds = config != null ? config.RecoveryDelaySeconds : defaults!.RecoveryDelaySeconds;
        float regenFractionPerSecond = config != null ? config.BuildingRegenFractionPerSecond : defaults!.BuildingRegenFractionPerSecond;

        float eligibleDelta = AdvanceRecoveryTimer(deltaTime, delaySeconds);
        if (_isUnderConstruction || !IsDamaged || eligibleDelta <= 0f || regenFractionPerSecond <= 0f)
        {
            if (_isUnderConstruction || !IsDamaged)
            {
                ClearHealRemainder();
            }
            return;
        }

        float hpPerSecond = MaxHp * regenFractionPerSecond;
        ApplyFractionalHealing(hpPerSecond * eligibleDelta);
    }

    public void TickConstruction(float deltaTime, MatchController? match = null)
    {
        if (!_isUnderConstruction || _isDeconstructing || !IsAlive || deltaTime <= 0f)
        {
            return;
        }

        MatchController? controller = match ?? MatchController.FindFor(this);
        if (controller != null && controller.HasMatchEnded)
        {
            return;
        }

        int activeBuilders = GetActiveBuilderCount();
        if (activeBuilders <= 0)
        {
            return;
        }

        float speedMultiplier = CalculateConstructionSpeedMultiplier(activeBuilders, controller?.Config);
        _constructionElapsed += deltaTime * speedMultiplier;
        UpdateConstructionVisualProgress();

        if (_constructionElapsed >= _constructionDuration)
        {
            CompleteConstruction();
        }
    }

    internal void RegisterBuilder(WorkerBehavior worker)
    {
        if (worker == null || _assignedBuilders.Contains(worker))
        {
            return;
        }

        _assignedBuilders.Add(worker);
    }

    internal void UnregisterBuilder(WorkerBehavior worker)
    {
        if (worker == null)
        {
            return;
        }

        _assignedBuilders.Remove(worker);
    }

    private int GetActiveBuilderCount()
    {
        if (!_isUnderConstruction || !IsAlive)
        {
            return 0;
        }

        if (_isNetworkProxy)
        {
            return _replicatedActiveBuilderCount;
        }

        int active = 0;
        for (int i = _assignedBuilders.Count - 1; i >= 0; i--)
        {
            WorkerBehavior worker = _assignedBuilders[i];
            if (worker == null || !GodotObject.IsInstanceValid(worker))
            {
                _assignedBuilders.RemoveAt(i);
                continue;
            }

            if (worker.IsActivelyBuilding(this))
            {
                active++;
            }
        }

        return active;
    }

    public void SetNetworkProxyMode(bool proxy)
    {
        _isNetworkProxy = proxy;
        if (!proxy)
        {
            return;
        }

        NavigationObstacle3D? obstacle = NavObstacle;
        if (obstacle != null)
        {
            obstacle.CarveNavigationMesh = false;
            obstacle.AffectNavigationMesh = false;
            if (obstacle.IsInGroup(ArenaBuilder.NavSourceGroup))
            {
                obstacle.RemoveFromGroup(ArenaBuilder.NavSourceGroup);
            }
        }

        if (_automaticFactory != null)
        {
            _automaticFactory.SetProcess(false);
        }

        if (_robotFactory != null)
        {
            _robotFactory.SetProcess(false);
        }

        if (_turretBehavior != null)
        {
            _turretBehavior.SetProcess(false);
        }
    }

    internal void ApplyReplicatedState(int replicatedHp, int replicatedMaxHp, bool underConstruction, float progress, int activeBuilderCount = 0)
    {
        ApplyReplicatedHealth(replicatedHp, replicatedMaxHp);
        bool wasUnderConstruction = _isUnderConstruction;
        bool stateChanged = wasUnderConstruction != underConstruction;
        _isUnderConstruction = underConstruction;
        _replicatedActiveBuilderCount = underConstruction ? Mathf.Max(0, activeBuilderCount) : 0;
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

            if (wasUnderConstruction && !_isUnderConstruction && _replicatedStateAppliedOnce)
            {
                ConstructionCompleted?.Invoke(this);
            }
        }

        if (_isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }

        _replicatedStateAppliedOnce = true;
    }

    /// <summary>Adds this building, its construction and its factory or Turret to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        AppendEntityStateHash(hasher);
        hasher.Add((int)_buildingType);
        hasher.Add(_isUnderConstruction);
        hasher.Add(_constructionDuration);
        hasher.Add(_constructionElapsed);
        AppendDeconstructStateHash(hasher);
        _automaticFactory?.AppendStateHash(hasher);
        _robotFactory?.AppendStateHash(hasher);
        _turretBehavior?.AppendStateHash(hasher);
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

    public void SetNavObstacle(NavigationObstacle3D? obstacle)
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

    /// <summary>Stops this building blocking navigation and hits, and rebakes the navigation mesh.</summary>
    private void ReleaseFootprint()
    {
        NavigationObstacle3D? obs = NavObstacle;
        if (obs != null && GodotObject.IsInstanceValid(obs))
        {
            obs.CarveNavigationMesh = false;
            obs.AffectNavigationMesh = false;
            if (obs.IsInGroup(ArenaBuilder.NavSourceGroup))
            {
                obs.RemoveFromGroup(ArenaBuilder.NavSourceGroup);
            }
        }

        StaticBody3D? body = HitBody;
        if (body != null && GodotObject.IsInstanceValid(body))
        {
            body.CollisionLayer = 0;
            body.CollisionMask = 0;
        }

        if (!_isNetworkProxy)
        {
            MatchController.FindFor(this)?.RebakeNavigationSync();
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
