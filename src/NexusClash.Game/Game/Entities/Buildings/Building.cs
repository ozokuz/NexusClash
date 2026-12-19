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
    [Export] private BuildingType buildingType = BuildingType.HQ;
    [Export] private Vector2 footprintSize = new(4f, 4f);
    [Export] public BuildingDefinition? Definition { get; set; }
    [Export] private StaticBody3D? hitBody;
    [Export] private CollisionShape3D? hitShape;
    [Export] private NavigationObstacle3D? navObstacle;
    [Export] private Node3D? healthBarAnchor;
    [Export] private Node3D? operationalVisuals;
    [Export] private ConstructionSiteVisuals? constructionVisuals;
    [Export] private Node3D? selectionOutline;
    [Export] private MeshInstance3D[] sideMaterialSlots = [];
    /// <summary>Where each Side's building material comes from; the default palette when unset.</summary>
    [Export] private SidePaletteResource? sidePalette;
    [Export] private AutomaticFactory? automaticFactory;
    [Export] private RobotFactoryComponent? robotFactory;
    [Export] private TurretBehavior? turretBehavior;

    private bool isUnderConstruction;
    private float constructionDuration;
    private float constructionElapsed;
    private float operationalSightRange;
    private bool destructionNotified;
    private bool isNetworkProxy;
    private bool replicatedStateAppliedOnce;
    private int replicatedActiveBuilderCount;
    private readonly List<WorkerBehavior> assignedBuilders = new();

    public event Action<Building>? ConstructionCompleted;
    public event Action<Building>? Destroyed;

    public BuildingType Type => buildingType;
    public bool IsNetworkProxy => isNetworkProxy;
    public Vector2 FootprintSize => footprintSize;
    public NavigationObstacle3D? NavObstacle => navObstacle;
    public StaticBody3D? HitBody => hitBody;
    public AutomaticFactory? AutomaticFactory => automaticFactory;
    public RobotFactoryComponent? RobotFactory => robotFactory;
    public TurretBehavior? Turret => turretBehavior;
    public Node3D? OperationalVisuals => operationalVisuals;
    public Node3D? ConstructionVisuals => constructionVisuals;
    public bool IsUnderConstruction => isUnderConstruction;
    public bool IsOperational => IsAlive && !isUnderConstruction && !isDeconstructing;
    public float ConstructionDuration => constructionDuration;
    public float ConstructionElapsed => constructionElapsed;
    public float ConstructionProgress => constructionDuration <= 0f ? 1f : Mathf.Clamp(constructionElapsed / constructionDuration, 0f, 1f);
    public float ConstructionRemainingSeconds => isUnderConstruction ? Mathf.Max(0f, constructionDuration - constructionElapsed) : 0f;
    public int ActiveBuilderCount => GetActiveBuilderCount();
    public float ConstructionSpeedMultiplier => CalculateConstructionSpeedMultiplier(ActiveBuilderCount, MatchController.FindFor(this)?.Config);
    public float EffectiveConstructionRemainingSeconds
    {
        get
        {
            if (!isUnderConstruction)
            {
                return 0f;
            }

            float remainingBase = Mathf.Max(0f, constructionDuration - constructionElapsed);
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

    public bool IsResourceStation => BuildingCatalog.IsResourceStation(buildingType);
    public bool IsAutomaticFactory => BuildingCatalog.IsAutomaticFactory(buildingType);
    public bool IsRobotFactory => BuildingCatalog.IsRobotFactory(buildingType);
    public bool IsFactory => BuildingCatalog.IsFactory(buildingType);
    public bool IsTurret => buildingType == BuildingType.Turret;
    public override float HealthBarHeight => healthBarAnchor != null && GodotObject.IsInstanceValid(healthBarAnchor)
        ? healthBarAnchor.Position.Y
        : (buildingType == BuildingType.HQ ? 3.7f : (buildingType == BuildingType.Turret ? 2.6f : 3.0f));
    public override float HealthBarWidth => Mathf.Clamp(footprintSize.X * 0.72f, 1.8f, 3.2f);

    public override void _Ready()
    {
        if (selectionOutline != null && GodotObject.IsInstanceValid(selectionOutline))
        {
            SetSelectionIndicator(selectionOutline);
        }

        base._Ready();
    }

    public bool TryGetStationResourceType(out RawResourceType resourceType)
    {
        return BuildingCatalog.TryGetStationResourceType(buildingType, out resourceType);
    }

    public void ConfigureBuilding(SideId ownerSide, BuildingType type, Vector2 footprint, MatchConfig? config)
    {
        buildingType = type;
        footprintSize = footprint.LengthSquared() > 0.01f
            ? footprint
            : (config != null ? config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type));
        isUnderConstruction = false;
        constructionDuration = 0f;
        constructionElapsed = 0f;
        destructionNotified = false;

        if (selectionOutline != null && GodotObject.IsInstanceValid(selectionOutline))
        {
            SetSelectionIndicator(selectionOutline);
        }

        ApplyFootprintGeometry(footprintSize);
        constructionVisuals?.ApplyFootprint(footprintSize);
        ApplySideMaterials(ownerSide);

        BuildingTuning tuning = ResolveTuning(type, config);
        operationalSightRange = tuning.SightRange;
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
        buildingType = type;
        footprintSize = footprint.LengthSquared() > 0.01f
            ? footprint
            : (config != null ? config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type));
        if (operational != null)
        {
            operationalVisuals = operational;
        }

        if (construction is ConstructionSiteVisuals siteVisuals)
        {
            constructionVisuals = siteVisuals;
        }

        destructionNotified = false;

        Node3D? activeOutline = selectionOutlineOverride ?? selectionOutline;
        if (activeOutline != null && GodotObject.IsInstanceValid(activeOutline))
        {
            SetSelectionIndicator(activeOutline);
        }

        ApplyFootprintGeometry(footprintSize);
        constructionVisuals?.ApplyFootprint(footprintSize);
        ApplySideMaterials(ownerSide);

        BuildingTuning tuning = ResolveTuning(type, config);
        operationalSightRange = tuning.SightRange;
        constructionDuration = Mathf.Max(0f, tuning.ConstructionSeconds);
        constructionElapsed = 0f;
        isUnderConstruction = constructionDuration > 0f;

        float initialSightRange = isUnderConstruction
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
        if (BuildingCatalog.IsAutomaticFactory(buildingType))
        {
            if (automaticFactory == null)
            {
                automaticFactory = new AutomaticFactory { Name = "AutomaticFactory" };
                AddChild(automaticFactory);
            }
        }
        else if (BuildingCatalog.IsRobotFactory(buildingType))
        {
            if (robotFactory == null)
            {
                robotFactory = new RobotFactoryComponent { Name = "RobotFactory" };
                AddChild(robotFactory);
            }

            robotFactory.BindToBuilding(this);
        }
        else if (buildingType == BuildingType.Turret)
        {
            if (turretBehavior == null)
            {
                turretBehavior = new TurretBehavior { Name = "TurretBehavior" };
                AddChild(turretBehavior);
            }
        }
    }

    public void CompleteConstruction()
    {
        if (!isUnderConstruction)
        {
            return;
        }

        isUnderConstruction = false;
        constructionElapsed = constructionDuration;
        replicatedActiveBuilderCount = 0;
        SetSightRange(operationalSightRange);
        ApplyVisualState();
        var match = MatchController.FindFor(this);
        SideId? controlledSide = match != null ? match.ControlledSide : SideId.Cyan;
        if (Side == controlledSide)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Build);
        }
        ConstructionCompleted?.Invoke(this);
        assignedBuilders.Clear();
    }

    /// <summary>
    /// Advances this building and its components (Turret, factories) by one simulation tick.
    /// </summary>
    public void TickSimulation(float tickSeconds, MatchController match)
    {
        if (isNetworkProxy)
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
        turretBehavior?.TickTurret(tickSeconds, match);
        robotFactory?.TickProduction(tickSeconds, match);
        automaticFactory?.TickProduction(tickSeconds, match);
    }

    public void TickRegeneration(float deltaTime, MatchController? match = null)
    {
        if (!IsAlive || isNetworkProxy || deltaTime <= 0f)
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
        if (isUnderConstruction || !IsDamaged || eligibleDelta <= 0f || regenFractionPerSecond <= 0f)
        {
            if (isUnderConstruction || !IsDamaged)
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
        if (!isUnderConstruction || isDeconstructing || !IsAlive || deltaTime <= 0f)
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
        constructionElapsed += deltaTime * speedMultiplier;
        UpdateConstructionVisualProgress();

        if (constructionElapsed >= constructionDuration)
        {
            CompleteConstruction();
        }
    }

    internal void RegisterBuilder(WorkerBehavior worker)
    {
        if (worker == null || assignedBuilders.Contains(worker))
        {
            return;
        }

        assignedBuilders.Add(worker);
    }

    internal void UnregisterBuilder(WorkerBehavior worker)
    {
        if (worker == null)
        {
            return;
        }

        assignedBuilders.Remove(worker);
    }

    private int GetActiveBuilderCount()
    {
        if (!isUnderConstruction || !IsAlive)
        {
            return 0;
        }

        if (isNetworkProxy)
        {
            return replicatedActiveBuilderCount;
        }

        int active = 0;
        for (int i = assignedBuilders.Count - 1; i >= 0; i--)
        {
            WorkerBehavior worker = assignedBuilders[i];
            if (worker == null || !GodotObject.IsInstanceValid(worker))
            {
                assignedBuilders.RemoveAt(i);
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
        isNetworkProxy = proxy;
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

        if (automaticFactory != null)
        {
            automaticFactory.SetProcess(false);
        }

        if (robotFactory != null)
        {
            robotFactory.SetProcess(false);
        }

        if (turretBehavior != null)
        {
            turretBehavior.SetProcess(false);
        }
    }

    internal void ApplyReplicatedState(int replicatedHp, int replicatedMaxHp, bool underConstruction, float progress, int activeBuilderCount = 0)
    {
        ApplyReplicatedHealth(replicatedHp, replicatedMaxHp);
        bool wasUnderConstruction = isUnderConstruction;
        bool stateChanged = wasUnderConstruction != underConstruction;
        isUnderConstruction = underConstruction;
        replicatedActiveBuilderCount = underConstruction ? Mathf.Max(0, activeBuilderCount) : 0;
        if (constructionDuration > 0f)
        {
            constructionElapsed = underConstruction
                ? Mathf.Clamp(progress, 0f, 1f) * constructionDuration
                : constructionDuration;
        }

        if (stateChanged)
        {
            MatchConfig? siteConfig = MatchController.FindFor(this)?.Config;
            float siteSight = siteConfig != null
                ? siteConfig.ConstructionSiteSightRange
                : MatchConfigSnapshot.GetDefault().ConstructionSiteSightRange;
            SetSightRange(isUnderConstruction ? siteSight : operationalSightRange);
            ApplyVisualState();

            if (wasUnderConstruction && !isUnderConstruction && replicatedStateAppliedOnce)
            {
                ConstructionCompleted?.Invoke(this);
            }
        }

        if (isUnderConstruction)
        {
            UpdateConstructionVisualProgress();
        }

        replicatedStateAppliedOnce = true;
    }

    /// <summary>Adds this building, its construction and its factory or Turret to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        AppendEntityStateHash(hasher);
        hasher.Add((int)buildingType);
        hasher.Add(isUnderConstruction);
        hasher.Add(constructionDuration);
        hasher.Add(constructionElapsed);
        AppendDeconstructStateHash(hasher);
        automaticFactory?.AppendStateHash(hasher);
        robotFactory?.AppendStateHash(hasher);
        turretBehavior?.AppendStateHash(hasher);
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
        navObstacle = obstacle;
    }

    public void SetHitBody(StaticBody3D? body)
    {
        hitBody = body;
    }

    public override Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector3 center = IsInsideTree() ? GlobalPosition : Position;
        float halfX = footprintSize.X * 0.5f;
        float halfZ = footprintSize.Y * 0.5f;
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

        if (!isNetworkProxy)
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
        if (destructionNotified)
        {
            return;
        }

        destructionNotified = true;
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
