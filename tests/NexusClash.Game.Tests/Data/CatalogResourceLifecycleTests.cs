using System;
using System.Runtime.CompilerServices;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
using NexusClash.World.MapGeneration;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// Regression tests verifying that catalog and default match rules lookups retain strong C#
/// references to loaded Godot Resources under concurrent GC finalizer pressure while keeping
/// MatchConfig mutations and custom MatchRulesResource overrides isolated.
/// </summary>
[TestSuite]
public sealed class CatalogResourceLifecycleTests
{
    private const int StressIterations = 500;

    private static readonly DefinitionId[] _allBuildingTypes =
    [
        BuildingIds.Hq, BuildingIds.WoodStation, BuildingIds.OreStation, BuildingIds.CrystalStation,
        BuildingIds.MetalFactory, BuildingIds.RobotFactory, BuildingIds.MunitionsFactory, BuildingIds.Turret,
    ];
    private static readonly RobotType[] _allRobotTypes = Enum.GetValues<RobotType>();
    private static readonly GoodType[] _allGoodTypes = Enum.GetValues<GoodType>();

    [TestCase]
    [RequireGodotRuntime]
    public void CatalogAndRulesLookupsSurviveGcPressureWithoutCrashing()
    {
        for (int i = 0; i < StressIterations; i++)
        {
            LookupAndValidateAllCatalogResources();

            if ((i & 3) == 0)
            {
                GC.Collect(0, GCCollectionMode.Forced, blocking: false);
            }

            if ((i & 31) == 0)
            {
                GC.Collect(2, GCCollectionMode.Forced, blocking: false);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void CatalogAndRulesLookupsRetainStrongReferencesAcrossGc()
    {
        WeakReference<BuildingDefinition> hqRef = CaptureWeak(() => BuildingCatalog.Default.Find(BuildingIds.Hq)!);
        WeakReference<PackedScene> hqSceneRef = CaptureWeak(() => BuildingCatalog.Default.Find(BuildingIds.Hq)!.Scene!);
        WeakReference<Texture2D> previewRef = CaptureWeak(() => BuildingCatalog.Default.Find(BuildingIds.WoodStation)!.PreviewIcon!);
        WeakReference<RobotDefinition> workerRef = CaptureWeak(() => BuildingCatalog.GetRobotDefinition(RobotType.Worker)!);
        WeakReference<Texture2D> workerIconRef = CaptureWeak(() => BuildingCatalog.GetRobotIcon(RobotType.Worker)!);
        WeakReference<GoodDefinition> woodRef = CaptureWeak(() => GoodCatalog.GetDefinition(GoodType.Wood)!);
        WeakReference<PackedScene> depositSceneRef = CaptureWeak(() => GoodCatalog.GetDepositDefinition(GoodType.Wood)!.Value.Scene);
        WeakReference<Texture2D> woodIconRef = CaptureWeak(() => GoodCatalog.GetIcon(GoodType.Wood)!);
        WeakReference<MatchRulesResource> rulesRef = CaptureWeak(MatchConfig.LoadDefaultRules);

        GC.Collect(2, GCCollectionMode.Forced, blocking: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Forced, blocking: true);

        AssertRetained(hqRef, BuildingCatalog.Default.Find(BuildingIds.Hq));
        AssertRetained(hqSceneRef, BuildingCatalog.Default.Find(BuildingIds.Hq)!.Scene);
        AssertRetained(previewRef, BuildingCatalog.Default.Find(BuildingIds.WoodStation)!.PreviewIcon);
        AssertRetained(workerRef, BuildingCatalog.GetRobotDefinition(RobotType.Worker));
        AssertRetained(workerIconRef, BuildingCatalog.GetRobotIcon(RobotType.Worker));
        AssertRetained(woodRef, GoodCatalog.GetDefinition(GoodType.Wood));
        AssertRetained(depositSceneRef, GoodCatalog.GetDepositDefinition(GoodType.Wood)!.Value.Scene);
        AssertRetained(woodIconRef, GoodCatalog.GetIcon(GoodType.Wood));
        AssertRetained(rulesRef, MatchConfig.LoadDefaultRules());
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchConfigFromRulesAndMutationsStayIsolatedFromCachedDefaults()
    {
        MatchRulesResource defaultRules = MatchConfig.LoadDefaultRules();
        int defaultMaxRobots = defaultRules.MaxRobotsPerSide;
        int defaultStartingWorkers = defaultRules.StartingWorkers;

        var mutableDefault = MatchConfig.LoadDefault();
        mutableDefault.MaxRobotsPerSide = 3;
        mutableDefault.StartingWorkers = 1;
        mutableDefault.BotReserveCount = 11;

        var freshDefault = MatchConfig.LoadDefault();
        AssertThat(freshDefault.MaxRobotsPerSide).IsEqual(defaultMaxRobots);
        AssertThat(freshDefault.StartingWorkers).IsEqual(defaultStartingWorkers);
        AssertThat(freshDefault.BotReserveCount).IsEqual(defaultRules.BotTuning!.ReserveCount);

        MatchRulesResource customRules = new()
        {
            MaxRobotsPerSide = 7,
            StartingWorkers = 2,
            MapGeneration = new MapGenerationDefinition { RetryBudget = 3 },
            BuiltInMapPresets = defaultRules.BuiltInMapPresets,
            BuildingCatalog = defaultRules.BuildingCatalog,
            RobotCatalog = defaultRules.RobotCatalog,
            GoodCatalog = defaultRules.GoodCatalog,
            BotTuning = defaultRules.BotTuning
        };

        var fromCustom = MatchConfig.FromRules(customRules);
        AssertThat(fromCustom.MaxRobotsPerSide).IsEqual(7);
        AssertThat(fromCustom.StartingWorkers).IsEqual(2);
        AssertThat(fromCustom.MapGeneration.RetryBudget).IsEqual(3);

        var afterCustom = MatchConfig.LoadDefault();
        AssertThat(afterCustom.MaxRobotsPerSide).IsEqual(defaultMaxRobots);
        AssertThat(afterCustom.StartingWorkers).IsEqual(defaultStartingWorkers);
        AssertThat(ReferenceEquals(defaultRules, MatchConfig.LoadDefaultRules())).IsTrue();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<T> CaptureWeak<T>(Func<T> loader) where T : class
    {
        T value = loader();
        AssertThat(value).IsNotNull();
        return new WeakReference<T>(value);
    }

    private static void AssertRetained<T>(WeakReference<T> weakRef, T? current) where T : GodotObject
    {
        AssertThat(current).IsNotNull();
        AssertThat(GodotObject.IsInstanceValid(current!)).IsTrue();
        AssertThat(weakRef.TryGetTarget(out T? previous)).IsTrue();
        AssertThat(ReferenceEquals(previous, current)).IsTrue();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LookupAndValidateAllCatalogResources()
    {
        for (int i = 0; i < _allBuildingTypes.Length; i++)
        {
            DefinitionId type = _allBuildingTypes[i];
            BuildingDefinition? def = BuildingCatalog.Default.Find(type);
            if (def == null || !GodotObject.IsInstanceValid(def))
            {
                throw new InvalidOperationException($"BuildingDefinition invalid for {type}.");
            }

            _ = def.DisplayName;

            PackedScene? scene = BuildingCatalog.Default.Find(type)!.Scene;
            if (scene == null || !GodotObject.IsInstanceValid(scene))
            {
                throw new InvalidOperationException($"BuildingScene invalid for {type}.");
            }

            if (type != BuildingIds.Hq)
            {
                Texture2D? preview = BuildingCatalog.Default.Find(type)!.PreviewIcon;
                if (preview == null || !GodotObject.IsInstanceValid(preview))
                {
                    throw new InvalidOperationException($"PreviewIcon invalid for {type}.");
                }
            }
        }

        for (int i = 0; i < _allRobotTypes.Length; i++)
        {
            RobotType type = _allRobotTypes[i];
            RobotDefinition? def = BuildingCatalog.GetRobotDefinition(type);
            if (def == null || !GodotObject.IsInstanceValid(def))
            {
                throw new InvalidOperationException($"RobotDefinition invalid for {type}.");
            }

            _ = def.DisplayName;

            Texture2D? icon = BuildingCatalog.GetRobotIcon(type);
            if (icon == null || !GodotObject.IsInstanceValid(icon))
            {
                throw new InvalidOperationException($"RobotIcon invalid for {type}.");
            }
        }

        for (int i = 0; i < _allGoodTypes.Length; i++)
        {
            GoodType good = _allGoodTypes[i];
            GoodDefinition? def = GoodCatalog.GetDefinition(good);
            if (def == null || !GodotObject.IsInstanceValid(def))
            {
                throw new InvalidOperationException($"GoodDefinition invalid for {good}.");
            }

            _ = def.DisplayName;

            Texture2D? icon = GoodCatalog.GetIcon(good);
            if (icon == null || !GodotObject.IsInstanceValid(icon))
            {
                throw new InvalidOperationException($"GoodIcon invalid for {good}.");
            }

            if (good is GoodType.Wood or GoodType.Ore or GoodType.Crystal)
            {
                DepositDefinition? deposit = GoodCatalog.GetDepositDefinition(good);
                if (deposit == null || !GodotObject.IsInstanceValid(deposit.Value.Scene))
                {
                    throw new InvalidOperationException($"DepositDefinition invalid for {good}.");
                }
            }
        }

        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        if (!GodotObject.IsInstanceValid(rules))
        {
            throw new InvalidOperationException("MatchRulesResource invalid.");
        }

        _ = rules.StartingWorkers;
    }
}
