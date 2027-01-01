using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// Every Faction in the shipped catalogue has the models, icons and texts of all it can reach, so a new
/// Faction is covered by being listed. Its rules are checked in the simulation tests (ShippedFactionTests).
/// </summary>
[TestSuite]
public sealed class ShippedFactionAssetsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EveryFactionsModelsIconsAndTextsLoad()
    {
        var config = MatchConfig.LoadDefault();
        List<string> problems = [];

        AssertThat(MatchConfig.AvailableFactions.Count).IsGreater(0);
        foreach (DefinitionId faction in MatchConfig.AvailableFactions.Select(faction => new DefinitionId(faction.Id)))
        {
            config.SideFactions = [faction, faction];
            MatchDefinitions reached = config.BuildMatchDefinitions();
            foreach (GoodRecord record in reached.Goods)
            {
                GoodDefinition good = config.GetGoodDefinition(record.Id)!;
                Require(good.Icon != null, "an icon", record.Id);
                Require(HasText(good.DisplayName) && HasText(good.Use), "a name and use", record.Id);
            }

            foreach (UnitRecord record in reached.Units)
            {
                UnitDefinition unit = config.Units.Find(record.Id)!;
                Require(unit.Icon != null, "an icon", record.Id);
                Require(HasText(unit.DisplayName) && HasText(unit.Description), "a name and description", record.Id);
                Require(HasModel<Unit>(unit.Scene), "a model", record.Id);
                foreach (AbilityDefinition ability in unit.Abilities)
                {
                    DefinitionId id = new(ability.Id);
                    Require(ability.Icon != null, "an icon", id);
                    Require(HasText(ability.DisplayName) && HasText(ability.Description), "a name and description", id);
                    Require(ability.AreaScene == null || HasModel<Node3D>(ability.AreaScene), "a model for its area", id);
                }
            }

            foreach (BuildingRecord record in reached.Buildings)
            {
                BuildingDefinition building = config.Buildings.Find(record.Id)!;
                Require(building.PreviewIcon != null || !record.Buildable, "a preview icon", record.Id);
                Require(HasText(building.DisplayName) && HasText(building.Description), "a name and description", record.Id);
                Require(HasModel<Building>(building.Scene), "a model", record.Id);
            }

            void Require(bool has, string what, DefinitionId of)
            {
                if (!has)
                {
                    problems.Add($"{faction}: \"{of}\" has no {what}.");
                }
            }
        }

        AssertThat(string.Join("\n", problems)).IsEmpty();
    }

    /// <summary>The Goods that come with a world are in no Faction's reach, nor are their Resource Stations and the shared production buildings.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EveryGoodAndBuildingOfNoFactionHasItsModelsIconsAndTexts()
    {
        List<string> problems = [];
        HashSet<DefinitionId> builtOver = [.. MatchConfig.LoadDefault().BuildDefinitions().Environments.SelectMany(world => world.Modes).SelectMany(mode => mode.Recipes).Select(recipe => recipe.OnDeposit).OfType<DefinitionId>()];
        foreach (DefinitionId id in GoodCatalog.All)
        {
            GoodDefinition good = GoodCatalog.GetDefinition(id)!;
            Require(good.Icon != null, "an icon", id);
            Require(HasText(good.DisplayName) && HasText(good.Use), "a name and use", id);
            if (GoodCatalog.GetDepositDefinition(id) is DepositDefinition deposit)
            {
                Require(HasModel<DepositScene>(deposit.Scene), "a Deposit model", id);
                Require(BuildingCatalog.Default.All.Any(building => building.StationGoodId == id) || builtOver.Contains(id), "a Resource Station, nor a building that works over it", id);
            }
        }

        foreach (BuildingDefinition building in BuildingCatalog.Default.All.Where(building => building.Buildable))
        {
            DefinitionId id = new(building.Id);
            Require(building.PreviewIcon != null, "a preview icon", id);
            Require(HasText(building.DisplayName) && HasText(building.Description), "a name and description", id);
            Require(HasModel<Building>(building.Scene), "a model", id);
        }

        AssertThat(string.Join("\n", problems)).IsEmpty();

        void Require(bool has, string what, DefinitionId of)
        {
            if (!has)
            {
                problems.Add($"\"{of}\" has no {what}.");
            }
        }
    }

    private static bool HasText(string text) => !string.IsNullOrWhiteSpace(text);

    /// <summary>True when <paramref name="scene"/> makes a <typeparamref name="T"/> that draws something.</summary>
    private static bool HasModel<T>(PackedScene? scene)
        where T : Node
    {
        Node? root = scene?.Instantiate();
        try
        {
            return root is T && root.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false).Any(node => node is MeshInstance3D { Mesh: not null });
        }
        finally
        {
            root?.Free();
        }
    }
}
