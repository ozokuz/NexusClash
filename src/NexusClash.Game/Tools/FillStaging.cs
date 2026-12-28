using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;
using NexusClash.World.Environments;
using NexusClash.World.Land;

namespace NexusClash.Tools;

/// <summary>
/// A dense wood or rock field for a shot or a measurement, while no shipped Environment has a fill and the Map generator places none (#263): the shipped rules
/// with one, and its pieces put down in patches with ways between them.
/// </summary>
internal static class FillStaging
{
    private static readonly DefinitionId _fill = new("staged");

    private const int MapSeed = 309841;
    private const int LargestSide = 192;
    private const int StandardPieces = 550;
    private const int LargestPieces = 2150;

    private const string DepositModels = "res://Game/Entities/Deposits/Models/";

    private const string Growths = "res://Game/Entities/Deposits/Growth/";

    /// <summary>How much ground stays open round a building and between a piece and another Deposit, in metres.</summary>
    private const float RoomAtBuildings = 11f;
    private const float RoomAtDeposits = 2.5f;

    /// <summary>How wide the woods and the open ground between them are, in metres.</summary>
    private const float PatchSize = 17f;

    /// <summary>Opens a match of Bots under <paramref name="parent"/>, on a Standard Map or the largest, and fills it if wanted.</summary>
    public static NavSceneRoot Open(Node parent, DefinitionId world, bool isLargest, bool isFilled)
    {
        MatchFormat format = isLargest ? MatchFormat.FreeForAllFour : MatchFormat.OneVsOne;
        MatchSettings settings = MatchSettings.Default with { Environment = world, Format = format, MapSeed = MapSeed };
        settings = PresetLibrary.BuiltIn.ApplyMapPreset(settings with { Seats = MatchSeats.DefaultFor(format) }, isLargest ? "Highlands" : "Standard");
        settings = PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(isLargest ? "long_combined" : "short_combat"));
        MapSettings map = settings.Fit(settings.Map);
        settings = settings with { Map = isLargest ? settings.Fit(map with { Width = LargestSide, Depth = LargestSide }) : map };
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.UseMatchSettings(settings);
        SceneRoutes.EventSeed = 1;

        var scene = NavSceneRoot.Instantiate();
        scene.MatchRules = isFilled ? Rules(world) : null;
        parent.AddChild(scene);
        if (isFilled)
        {
            Plant(scene.MatchController, isLargest ? LargestPieces : StandardPieces);
            scene.MatchController.RunTicks(1);
        }

        return scene;
    }

    /// <summary>The shipped rules with a fill in the world <paramref name="environment"/>, whatever is played there.</summary>
    private static MatchRulesResource Rules(DefinitionId environment)
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        EnvironmentDefinition[] worlds = [.. rules.EnvironmentCatalog!.Environments];
        int at = System.Array.FindIndex(worlds, world => world.Id == environment.Value);
        var filled = (EnvironmentDefinition)worlds[at].Duplicate();
        FillDefinition fill = FillFor(isWood: at == 0);
        filled.Fills = [fill];
        filled.Modes = [.. filled.Modes.Select(mode =>
        {
            var changed = (EnvironmentModeDefinition)mode.Duplicate();
            changed.Fills = [fill];
            return changed;
        })];
        worlds[at] = filled;
        rules.EnvironmentCatalog = new EnvironmentCatalogResource { Environments = worlds };
        return rules;
    }

    private static FillDefinition FillFor(bool isWood)
    {
        FillAmountDefinition amount = new() { SharePercent = 60, Amount = isWood ? 30 : 3 };
        return new FillDefinition
        {
            Id = _fill.Value,
            Good = isWood ? "wood" : "ore",
            Models = isWood
                ? [.. new[] { "wood_oak", "wood_fir", "wood_fir_slim", "wood_oak_low", "wood_oak_amber" }.Select(name => Model(name, 1f, name.Contains("fir", System.StringComparison.Ordinal) ? "fir_growth" : "tree_growth"))]
                : [Model("stone_deposit", 2.1f), Model("ore_deposit", 2f)],
            Light = amount,
            Medium = amount,
            Dense = amount,
            SecondsToRemove = isWood ? 24f : 45f,
            IsGathered = isWood,
            Returns = isWood ? FillReturn.GrowsBack : FillReturn.Never,
            Height = isWood ? 5f : 0f,
        };

        static FillModelDefinition Model(string name, float scale, string? growth = null) => new()
        {
            Model = GD.Load<PackedScene>($"{DepositModels}{name}.glb"),
            Scale = scale,
            Growth = growth == null ? null : GD.Load<PackedScene>($"{Growths}{growth}.tscn"),
        };
    }

    /// <summary>Puts <paramref name="count"/> pieces on open ground in <paramref name="match"/>, or as many as it has room for, where the woods are thickest first.</summary>
    private static void Plant(MatchController match, int count)
    {
        Simulation.Matches.Match simulation = match.Simulation!;
        MapTerrain terrain = match.Map!.Terrain;
        Vector2 half = match.MapSize * 0.5f;
        List<Vector3> taken = [.. simulation.Buildings.Select(building => building.Position.ToGodot())];
        List<Vector3> deposits = [.. simulation.Deposits.Select(deposit => deposit.Position.ToGodot())];
        List<(Vector3 Place, float Thickness)> places = [];
        for (float z = -half.Y + 1.5f; z < half.Y; z += 3f)
        {
            for (float x = -half.X + 1.5f; x < half.X; x += 3f)
            {
                Vector3 place = new(x, 0f, z);
                if (IsOpen(terrain, place) && !taken.Exists(other => Flat(other - place) < RoomAtBuildings) && !deposits.Exists(other => Flat(other - place) < RoomAtDeposits))
                {
                    places.Add((place, LandNoise.Hills(x / PatchSize, z / PatchSize, 7)));
                }
            }
        }

        Vector3[] chosen = [.. places.OrderByDescending(one => one.Thickness).Take(count).Select(one => one.Place).OrderBy(place => place.Z).ThenBy(place => place.X)];
        foreach (Vector3 place in chosen)
        {
            simulation.AddFill(_fill, place.ToNumerics(), FillDensity.Dense);
        }
    }

    /// <summary>True where a whole piece stands on level ground that anybody could walk on.</summary>
    private static bool IsOpen(MapTerrain terrain, Vector3 place)
    {
        float height = terrain.HeightAt(place.ToNumerics());
        foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), Vector2.Zero })
        {
            System.Numerics.Vector3 at = (place + new Vector3(corner.X * 1.4f, 0f, corner.Y * 1.4f)).ToNumerics();
            if (!terrain.IsWalkableAt(at) || Mathf.Abs(terrain.HeightAt(at) - height) > 0.01f)
            {
                return false;
            }
        }

        return true;
    }

    private static float Flat(Vector3 offset) => new Vector2(offset.X, offset.Z).Length();
}
