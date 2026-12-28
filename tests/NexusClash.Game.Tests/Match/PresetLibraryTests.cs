using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.MapGeneration;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// Storage-layer tests for Map presets and Match presets (#109): the built-ins, saving, renaming
/// and deleting custom presets, the fall-back to Standard, and surviving a restart.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PresetLibraryTests
{
    private static readonly MapSettings _islandMap = TestMapSettings.Standard(MapShape.Round, 112, 112)
    with
    {
        ObstacleDensity = 30,
        Clusters = TestMapSettings.Clusters(wood: 10),
        ClusterSpread = 0.7f,
    };

    private static readonly DefinitionId _longCombined = new("long_combined");

    private static MatchSettings Economy(StartingResourcesLevel starting, DepositYieldLevel yield, bool hidden, string mapPreset) =>
        new(starting, yield) { HiddenMap = hidden, MapPresetName = mapPreset };

    [TestCase]
    public void TheBuiltInStandardMapPresetMatchesTheGeneratorDefault()
    {
        PresetLibrary library = PresetLibrary.BuiltIn;

        AssertThat(library.MapPresets.Select(p => p.Name).ToArray())
            .IsEqual(new[] { "Standard", "Open field", "Highlands", "Maze" });
        MapPreset standard = library.FindMap("Standard")!;
        AssertThat(standard.IsBuiltIn).IsTrue();
        AssertThat(standard.Map).IsEqual(MatchSettings.Default.Map);
        AssertThat(standard.Map).IsEqual(new MapSettings(MapShape.Square, 96, 96)
        {
            Clusters = TestMapSettings.Clusters(wood: 12, ore: 12, crystal: 6),
            StarterClustersPerSide = 2,
            ClusterSpread = 0.5f,
        });

        // The built-ins and the default come from match_rules.tres, the Standard preset first.
        MapPresetDefinition[] authored = MatchConfig.LoadDefaultRules().BuiltInMapPresets;
        AssertThat(authored.Select(p => p.Name).ToArray()).IsEqual(library.MapPresets.Select(p => p.Name).ToArray());
        AssertThat(authored[0].ToPreset().Map).IsEqual(MatchSettings.Default.Map);
        AssertThat(library.Standard).IsEqual(standard);
        AssertThat(MatchConfig.LoadDefault().MapSettings).IsEqual(standard.Map);
    }

    [TestCase]
    public void EveryBuiltInMapPresetGeneratesAValidMap()
    {
        var rules = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
        foreach (MapPreset preset in PresetLibrary.BuiltIn.MapPresets)
        {
            foreach (int seed in new[] { 1, 42, 9001 })
            {
                MapGenerationResult result = MapGenerator.Generate(preset.Map, seed, rules);
                AssertThat(result.Map).OverrideFailureMessage($"{preset.Name} seed {seed}: {result.FailureReason}").IsNotNull();
            }
        }
    }

    [TestCase]
    public void OnlyTheStandardMapIsLargerInTheLongerModes()
    {
        using OfferedModes modes = new();
        PresetLibrary library = PresetLibrary.BuiltIn.SaveMap("Own", MatchSettings.Default.Map with { ClusterSpread = 0.25f });
        int side = MatchConfig.FindMode(_longCombined)!.StandardMapSide;
        AssertThat(side).IsGreater(library.Standard.Map.Width);

        MatchSettings standard = library.ApplyMode(library.WithPresetNames(MatchSettings.Default), _longCombined);
        AssertThat((standard.Map.Width, standard.Map.Depth, standard.MapPresetName)).IsEqual((side, side, "Standard"));
        AssertThat(library.ApplyMode(standard, MatchSettings.ShortCombat).Map).IsEqual(library.Standard.Map);
        AssertThat(library.ApplyMode(library.WithPresetNames(MatchSettings.Default with { Map = library.Standard.Map with { ClusterSpread = 0.75f } }), _longCombined).Map.Width).IsEqual(side);
        AssertThat(library.ApplyMode(library.WithPresetNames(MatchSettings.Default with { Map = library.Standard.Map with { Width = 104 } }), _longCombined).Map.Width).IsEqual(104);
        AssertThat(library.ApplyMapPreset(standard, "Own").Map.Width).IsEqual(library.Standard.Map.Width);

        // Settings last used before fills had a Standard Map of the old size, and other sizes were chosen.
        MatchSettings old = MatchSettings.Default with { Mode = _longCombined };
        AssertThat(ReadBack(old.Fit(old.Map)).Map).IsEqual(standard.Map);
        AssertThat(ReadBack(old.Fit(old.Map) with { Width = 104 }).Map.Width).IsEqual(104);

        MatchSettings ReadBack(MapSettings map)
        {
            ConfigFile file = new();
            (old with { Map = map }).WriteTo(file, "match");
            file.EraseSectionKey("match", "map_fill_density");
            return MatchSettings.ReadFrom(file, "match");
        }
    }

    [TestCase]
    public void TheWoodsAreAsDenseAsUsualInEachModeUnlessTheHostChoseOtherwise()
    {
        using OfferedModes modes = new();
        PresetLibrary library = PresetLibrary.BuiltIn;
        MatchSettings usual = library.WithPresetNames(MatchSettings.Default);
        MatchSettings colony = library.ApplyMode(usual, _longCombined);
        AssertThat(DensityIn(usual)).IsEqual(UsualIn(usual));
        AssertThat(DensityIn(colony)).IsEqual(UsualIn(colony));

        // Choosing what is usual anyway is no change, and another density stays in every mode and in the settings file.
        AssertThat(library.WithPresetNames(usual with { Map = usual.Fit(usual.Map with { FillDensity = UsualIn(usual) }) }).MapPresetName).IsEqual("Standard");
        FillDensity other = System.Enum.GetValues<FillDensity>().First(density => density != UsualIn(usual) && density != UsualIn(colony));
        MatchSettings chosen = library.ApplyMode(library.WithPresetNames(usual with { Map = usual.Map with { FillDensity = other } }), _longCombined);
        ConfigFile file = new();
        chosen.WriteTo(file, "match");
        AssertThat(DensityIn(MatchSettings.ReadFrom(file, "match"))).IsEqual(other);

        static FillDensity UsualIn(MatchSettings settings) => MatchConfig.FindEnvironment(settings.Environment)!.ToRecord().PlayedIn(settings.Mode).Fills[0].UsualDensity;

        static FillDensity DensityIn(MatchSettings settings) => settings.Map.FillDensity ?? UsualIn(settings);
    }

    [TestCase]
    public void NeitherPresetHoldsFormatSeatsOrTheSeed()
    {
        PresetLibrary library = PresetLibrary.BuiltIn.SaveMap("Island", _islandMap);
        MatchSettings economy = Economy(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich, hidden: true, "Island");
        MatchSettings current = economy with { Seats = MatchSeats.HostVsGuest, MapSeed = 1234, Map = _islandMap };
        library = library.SaveMatch("Rush", current);

        MatchSettings other = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, MapSeed = 77 };
        MatchSettings applied = library.ApplyMatchPreset(other, "Rush");

        AssertThat(applied.Seats).IsEqual(MatchSeats.HostVsGuest);
        AssertThat(applied.Format).IsEqual(MatchFormat.OneVsOne);
        AssertThat(applied.MapSeed).IsEqual(77);
        AssertThat(applied.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);
        AssertThat(applied.DepositYield).IsEqual(DepositYieldLevel.Rich);
        AssertThat(applied.HiddenMap).IsTrue();
        AssertThat(applied.Map).IsEqual(_islandMap);
        AssertThat(applied.MapPresetName).IsEqual("Island");
        AssertThat(applied.MatchPresetName).IsEqual("Rush");
    }

    [TestCase]
    public void BuiltInPresetsCannotBeChangedAndSaveAsMakesACustomCopy()
    {
        PresetLibrary library = PresetLibrary.BuiltIn;

        AssertThat(library.NameProblem(PresetKind.Map, "Standard")).IsNotEmpty();
        AssertThat(library.NameProblem(PresetKind.Map, "  ")).IsNotEmpty();
        AssertThat(library.NameProblem(PresetKind.Map, PresetLibrary.CustomName)).IsNotEmpty();
        AssertThat(library.CanEdit(PresetKind.Map, "Maze")).IsFalse();

        PresetLibrary copied = library.SaveMap("  My maze ", library.FindMap("Maze")!.Map);

        MapPreset copy = copied.FindMap("My maze")!;
        AssertThat(copy.IsBuiltIn).IsFalse();
        AssertThat(copy.Map).IsEqual(library.FindMap("Maze")!.Map);
        AssertThat(copied.CanEdit(PresetKind.Map, "My maze")).IsTrue();
        AssertThat(copied.FindMap("Maze")!.IsBuiltIn).IsTrue();
        AssertThat(copied.MapPresets.Last().Name).IsEqual("My maze");
        // A second preset can't take a name already in use, whatever its case.
        AssertThat(copied.NameProblem(PresetKind.Map, "my MAZE")).IsNotEmpty();
    }

    [TestCase]
    public void RenamingAMapPresetUpdatesTheMatchPresetsThatUseIt()
    {
        PresetLibrary library = PresetLibrary.BuiltIn
            .SaveMap("Island", _islandMap)
            .SaveMatch("Rush", Economy(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich, hidden: false, "Island"))
            .SaveMatch("Slow", Economy(StartingResourcesLevel.Meager, DepositYieldLevel.Poor, hidden: true, "Maze"));

        PresetLibrary renamed = library.RenameMap("Island", "Atoll");

        AssertThat(renamed.FindMap("Island")).IsNull();
        AssertThat(renamed.FindMap("Atoll")!.Map).IsEqual(_islandMap);
        AssertThat(renamed.FindMatch("Rush")!.MapPresetName).IsEqual("Atoll");
        AssertThat(renamed.FindMatch("Slow")!.MapPresetName).IsEqual("Maze");
        AssertThat(renamed.NameProblem(PresetKind.Map, "Atoll", renaming: "Atoll")).IsEmpty();
        AssertThat(renamed.NameProblem(PresetKind.Map, "Maze", renaming: "Atoll")).IsNotEmpty();

        PresetLibrary matchRenamed = renamed.RenameMatch("Rush", "Blitz");
        AssertThat(matchRenamed.FindMatch("Rush")).IsNull();
        AssertThat(matchRenamed.FindMatch("Blitz")!.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);
    }

    [TestCase]
    public void DeletingAMapPresetNamesTheMatchPresetsUsingItAndFallsThemBackToStandard()
    {
        PresetLibrary library = PresetLibrary.BuiltIn
            .SaveMap("Island", _islandMap)
            .SaveMatch("Rush", Economy(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich, hidden: false, "Island"))
            .SaveMatch("Calm", Economy(StartingResourcesLevel.Standard, DepositYieldLevel.Rich, hidden: false, "Island"))
            .SaveMatch("Slow", Economy(StartingResourcesLevel.Meager, DepositYieldLevel.Poor, hidden: true, "Maze"));

        AssertThat(library.MatchPresetsUsing("Island").ToArray()).IsEqual(new[] { "Rush", "Calm" });
        AssertThat(library.MatchPresetsUsing("Maze").ToArray()).IsEqual(new[] { "Slow" });

        PresetLibrary deleted = library.DeleteMap("Island");

        AssertThat(deleted.FindMap("Island")).IsNull();
        AssertThat(deleted.FindMatch("Rush")!.MapPresetName).IsEqual("Standard");
        AssertThat(deleted.FindMatch("Calm")!.MapPresetName).IsEqual("Standard");
        AssertThat(deleted.FindMatch("Slow")!.MapPresetName).IsEqual("Maze");
        AssertThat(deleted.ApplyMatchPreset(MatchSettings.Default, "Rush").Map).IsEqual(MatchSettings.Default.Map);

        PresetLibrary matchDeleted = deleted.DeleteMatch("Rush");
        AssertThat(matchDeleted.FindMatch("Rush")).IsNull();
        AssertThat(matchDeleted.FindMatch("Calm")).IsNotNull();
    }

    [TestCase]
    public void PresetNamesFollowTheSettingsAndChangingAnySettingMakesThemCustom()
    {
        PresetLibrary library = PresetLibrary.BuiltIn
            .SaveMap("Island", _islandMap)
            .SaveMatch("Rush", Economy(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich, hidden: false, "Island"));

        MatchSettings rush = library.ApplyMatchPreset(MatchSettings.Default, "Rush");
        AssertThat(library.WithPresetNames(rush with { MapSeed = 5, Seats = MatchSeats.HostVsGuest }).MatchPresetName).IsEqual("Rush");

        MatchSettings economyChanged = library.WithPresetNames(rush with { DepositYield = DepositYieldLevel.Poor });
        AssertThat(economyChanged.MatchPresetName).IsEqual(PresetLibrary.CustomName);
        AssertThat(economyChanged.MapPresetName).IsEqual("Island");
        AssertThat(library.WithPresetNames(rush with { Mode = _longCombined }).MatchPresetName).IsEqual(PresetLibrary.CustomName);
        AssertThat(library.WithPresetNames(rush with { Environment = new DefinitionId("elsewhere") }).MatchPresetName).IsEqual(PresetLibrary.CustomName);

        MatchSettings mapChanged = library.WithPresetNames(rush with { Map = _islandMap with { Width = 120 } });
        AssertThat(mapChanged.MapPresetName).IsEqual(PresetLibrary.CustomName);
        AssertThat(mapChanged.MatchPresetName).IsEqual(PresetLibrary.CustomName);

        // Unset names are worked out from the settings: the default Map settings are the Standard
        // Map preset, and no Match preset holds the default economy until the Host saves one.
        MatchSettings standard = library.WithPresetNames(MatchSettings.Default);
        AssertThat(standard.MapPresetName).IsEqual("Standard");
        AssertThat(standard.MatchPresetName).IsEqual(PresetLibrary.CustomName);
    }

    [TestCase]
    public void TheOnlyBuiltInsAreMapPresetsSoMatchPresetsStartEmpty()
    {
        PresetLibrary library = PresetLibrary.BuiltIn;

        AssertThat(library.MatchPresets.Count).IsEqual(0);
        AssertThat(library.FindMatch("Standard")).IsNull();
        AssertThat(library.WithPresetNames(MatchSettings.Default).MatchPresetName).IsEqual(PresetLibrary.CustomName);

        // A Host may now name a Match preset "Standard"; it is their own and can be deleted.
        PresetLibrary saved = library.SaveMatch("Standard", MatchSettings.Default with { MapPresetName = "Standard" });
        AssertThat(saved.CanEdit(PresetKind.Match, "Standard")).IsTrue();
        AssertThat(saved.WithPresetNames(MatchSettings.Default).MatchPresetName).IsEqual("Standard");
        AssertThat(saved.DeleteMatch("Standard").MatchPresets.Count).IsEqual(0);
    }

    [TestCase]
    public void CustomPresetsSurviveARestartAndUnreadableEntriesAreSkipped()
    {
        const string path = "user://test_settings_presets_109.cfg";
        using OfferedModes modes = new();
        using TestWorld world = new();
        DeleteIfExists(path);
        GameSettings standIn = new() { Name = "PresetsStandIn" };
        GameSettings restarted = new() { Name = "PresetsRestarted" };
        try
        {
            standIn.UseSettingsPath(path);
            AssertThat(standIn.Presets.MapPresets.Count).IsEqual(PresetLibrary.BuiltIn.MapPresets.Count);

            PresetLibrary saved = standIn.Presets
                .SaveMap("Island", _islandMap with { FillDensity = FillDensity.Medium })
                .SaveMatch("Rush", Economy(StartingResourcesLevel.Plentiful, DepositYieldLevel.Rich, hidden: true, "Island") with { Mode = _longCombined, Environment = TestWorld.Id });
            standIn.SetPresets(saved);

            restarted.UseSettingsPath(path);
            AssertThat(restarted.Presets.FindMap("Island")).IsEqual(saved.FindMap("Island"));
            AssertThat(restarted.Presets.FindMatch("Rush")).IsEqual(saved.FindMatch("Rush"));
            AssertThat(restarted.Presets.ApplyMatchPreset(MatchSettings.Default, "Rush").Mode).IsEqual(_longCombined);
            MatchSettings rush = restarted.Presets.ApplyMatchPreset(MatchSettings.Default, "Rush");
            AssertThat(rush.Environment).IsEqual(TestWorld.Id);
            AssertThat(rush.Map).IsEqual(world.Definition.ToRecord().Fit(_islandMap));
            AssertThat(restarted.Presets.WithPresetNames(rush).MapPresetName).IsEqual("Island");
            AssertThat(restarted.Presets.MapPresets.Select(p => p.Name).ToArray())
                .IsEqual(saved.MapPresets.Select(p => p.Name).ToArray());

            // Saving the Match settings keeps the presets.
            standIn.SetMatchSettings(MatchSettings.Default with { HiddenMap = true });
            restarted.Reload();
            AssertThat(restarted.Presets.FindMatch("Rush")).IsNotNull();

            using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
            {
                file.StoreString(
                    "[map_preset_0]\nname=\"Standard\"\n" +
                    "[map_preset_1]\nname=\"Wide\"\nmap_shape=1\nmap_width=160\n" +
                    "[map_preset_2]\nname=\"\"\n" +
                    "[match_preset_0]\nname=\"Lost\"\nstarting_resources=2\nmap_preset=\"Gone\"\n" +
                    "[match_preset_1]\nname=\"Broken\"\nstarting_resources=99\n");
            }
            restarted.Reload();
            // Saved before there were Match modes and Environments.
            AssertThat(restarted.Presets.FindMatch("Lost")!.Mode).IsEqual(MatchSettings.ShortCombat);
            AssertThat(restarted.Presets.FindMatch("Lost")!.Environment).IsEqual(MatchSettings.ForestWorld);
            AssertThat(restarted.Presets.ApplyMapPreset(MatchSettings.Default, "Wide").Map.Clusters).IsEqual(MatchSettings.Default.Map.Clusters);
            AssertThat(restarted.Presets.MapPresets.Select(p => p.Name).ToArray())
                .IsEqual(new[] { "Standard", "Open field", "Highlands", "Maze", "Wide" });
            AssertThat(restarted.Presets.FindMap("Wide")!.Map.Width).IsEqual(160);
            AssertThat(restarted.Presets.FindMatch("Lost")!.MapPresetName).IsEqual("Standard");
            AssertThat(restarted.Presets.FindMatch("Lost")!.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);
            AssertThat(restarted.Presets.FindMatch("Broken")!.StartingResources).IsEqual(StartingResourcesLevel.Standard);
        }
        finally
        {
            standIn.Free();
            restarted.Free();
            DeleteIfExists(path);
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        }
    }
}
