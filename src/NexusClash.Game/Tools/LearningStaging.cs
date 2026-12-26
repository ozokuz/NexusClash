using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages where a Side learns from: a great hall that writes a paper beside a vault, an open dome, a test, and a laboratory that is carried from one strange place to another.</summary>
internal static class LearningStaging
{
    public const string ShotPrefix = "hud_long_learning";
    public const string HallShot = "hud_long_learning_hall";
    public const string VaultShot = "hud_long_learning_vault";
    public const string RangeShot = "hud_long_learning_range";
    public const string LaboratoryShot = "hud_long_learning_laboratory";
    public const string CarriedShot = "hud_long_learning_carried";

    private const int MapSeed = 4242;

    /// <summary>Has the next match scene play Long Combined as Elarans, whose people study.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed, Factions = [new("elarans"), new("clankers")] };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Simulation.Matches.Match simulation = match.Simulation!;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        void Run(float seconds) => match.RunTicks((int)(seconds * TickRate.TicksPerSecond));
        void Fill(EntityId building, StoreRole role, params GoodAmount[] goods) => MatchStaging.AddGoods(match, building, role, [.. goods]);

        MatchStaging.SetTier(match, SideId.Cyan, 3);
        MatchStaging.SetWeather(match, Simulation.Weather.WeatherPhase.Calm, 600f);
        DefinitionId[] known = [.. new[] { "swing_crews", "second_seam", "waystations", "rough_tracks", "boiler_houses", "ration_cards" }.Select(id => new DefinitionId(id))];
        simulation.StageTechnologies(SideId.Cyan, known);
        DefinitionId worker = match.Config!.UnitsOf(SideId.Cyan).First(unit => unit.CanGather).DefinitionId;
        EntityId AddCrewed(string building, float x, float z, int crew)
        {
            EntityId added = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(building), At(x, z));
            EntityId[] people = [.. Enumerable.Range(0, crew).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, worker, At(x + i, z + 3.5f)))];
            match.RunTicks(1);
            Give(match, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, people, added));
            return added;
        }

        void Select(EntityId building) => arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(each => each.Id == building));

        if (shotId is LaboratoryShot or CarriedShot)
        {
            simulation.StageStrangePlace(StrangePlaceKind.EmptyDeposit, At(15f, 5f).ToNumerics());
            simulation.StageStrangePlace(StrangePlaceKind.LightningScar, At(23f, 12f).ToNumerics());
            EntityId laboratory = AddCrewed("field_laboratory", 13f, 8f, 2);
            Run(14f);
            Select(laboratory);
            if (shotId == CarriedShot)
            {
                PlacementValidationResult there = BuildingPlacementService.ValidatePlacement(SideId.Cyan, new DefinitionId("field_laboratory"), At(24f, 8f), match, purpose: PlacementPurpose.Carry);
                Give(match, MatchOrder.MoveLaboratory(SideId.Cyan, laboratory, there.Placement));
                Run(match.Definitions!.GetBuilding(new DefinitionId("field_laboratory")).Expedition!.PackSeconds + 2f);
            }

            return At(18f, 8f);
        }

        EntityId hall = AddCrewed("study_hall", 10f, 3f, 2);
        EntityId vault = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("archive_vault"), At(17f, 3f));
        AddCrewed("observatory", 11f, 11f, 2);
        EntityId range = AddCrewed("testing_range", 19f, 11f, 2);
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("pylon"), At(10f, 7f));
        EntityId generator = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("generator"), At(7f, 8f));
        Fill(generator, StoreRole.InTray, new GoodAmount(new DefinitionId("coal"), 10), new GoodAmount(new DefinitionId("wood"), 10));
        Run(10f);
        GreatStudyRecord great = match.Definitions!.GetBuilding(new DefinitionId("study_hall")).Study!.Greater!;
        Fill(match.PlayerHq!.Id, StoreRole.Depot, [.. great.Cost]);
        Run(0.1f);
        Give(match, MatchOrder.MakeBigger(SideId.Cyan, hall));
        Run(great.Seconds + 1f);
        Give(match, MatchOrder.Study(SideId.Cyan, hall, new DefinitionId("convoys")));
        Fill(hall, StoreRole.InTray, new GoodAmount(new DefinitionId("bread"), 1));
        Give(match, MatchOrder.CopyPaper(SideId.Cyan, hall, known[2]));
        Give(match, MatchOrder.Study(SideId.Cyan, range, new DefinitionId("common_store")));
        TestRecord test = match.Definitions.GetBuilding(new DefinitionId("testing_range")).Study!.Tests[0];
        Fill(range, StoreRole.InTray, new GoodAmount(test.Good, test.Amount));
        Fill(vault, StoreRole.InTray, [.. known.Select(id => new GoodAmount(MatchDefinitions.PaperOn(id), 1))]);
        Run(4f);
        Select(shotId switch { HallShot => hall, VaultShot => vault, _ => range });
        return At(14f, 7f);
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}
