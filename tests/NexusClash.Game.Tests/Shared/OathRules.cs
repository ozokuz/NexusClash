using System;
using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Factions.Rules;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using NexusClash.Tools;
using NexusClash.Ui.Kit;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A test-only Faction that swears Oaths, the Swearers, in the default match rules for as long as the returned
/// token lives. They are the Clankers with a Stone to swear at, Honour to earn, and a Piper without a weapon
/// who strengthens Combat robots.
/// </summary>
internal static class OathRules
{
    public static readonly DefinitionId Swearers = new("test_swearers");
    public static readonly DefinitionId Stone = new("test_stone");
    public static readonly DefinitionId Honour = new("test_honour");
    public static readonly DefinitionId Piper = new("test_piper");
    public static readonly DefinitionId TearItDown = new("test_tear");

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.GoodCatalog, rules.FactionCatalog, rules.BuildingCatalog, rules.UnitCatalog);
        rules.GoodCatalog = new GoodCatalogResource
        {
            Goods =
            [
                .. MatchGoods.Shipped.All.Select(good => GoodCatalog.GetDefinition(good)!),
                new GoodDefinition { Id = Honour.Value, DisplayName = "Honour", Use = "Test Good" },
            ],
        };
        rules.BuildingCatalog = new BuildingCatalogResource
        {
            Buildings =
            [
                .. BuildingCatalog.Default.All.Where(building => building.Id != BuildingIds.RobotFactory.Value),
                TestCatalogs.CopyBuilding(BuildingIds.RobotFactory, factory => factory.Produces = [.. factory.Produces, Piper.Value]),
                TestCatalogs.CopyBuilding(BuildingIds.MetalFactory, stone =>
                {
                    stone.Id = Stone.Value;
                    stone.DisplayName = "Stone";
                    stone.IsAutomaticFactory = false;
                }),
            ],
        };
        rules.UnitCatalog = new UnitCatalogResource
        {
            Units =
            [
                .. UnitCatalog.Default.All,
                TestCatalogs.CopyUnit(UnitIds.CombatRobot, piper =>
                {
                    piper.Id = Piper.Value;
                    piper.DisplayName = "Piper";
                    piper.WeaponDamage = 0;
                    piper.MagazineCapacity = 0;
                    piper.WeaponGood = string.Empty;
                    piper.Aura = new AuraDefinition { Radius = 6f, Units = ["combat_robot"], DamageFactor = 1.15f, SpeedFactor = 1.1f, StandBehind = 3f, EscortSlack = 0.5f, EscortReach = 2f };
                }),
            ],
        };
        FactionDefinition[] shipped = rules.FactionCatalog!.Factions;
        var swearers = (FactionDefinition)shipped[0].Duplicate();
        swearers.Id = Swearers.Value;
        swearers.DisplayName = "Swearers";
        swearers.Buildings = [.. swearers.Buildings, Stone.Value];
        swearers.Oaths = MakeOaths();
        rules.FactionCatalog = new FactionCatalogResource { Factions = [shipped[0], swearers] };
        return restore;
    }

    /// <summary>The Swearers for each of <paramref name="sides"/> Sides.</summary>
    public static MatchSettings Settings(int sides = 2) =>
        MatchSettings.Default with { Factions = [.. Enumerable.Repeat(Swearers, sides)] };

    public static OathsDefinition MakeOaths() => new()
    {
        SwornAt = Stone.Value,
        Good = Honour.Value,
        SecondsBetween = 20f,
        BrokenDamageFactor = 0.8f,
        BrokenSeconds = 30f,
        Oaths =
        [
            new OathDefinition
            {
                Id = TearItDown.Value, DisplayName = "Tear It Down", Description = "Destroy an enemy building within {Seconds} s. Pays {Reward} Honour.",
                Icon = UiIcons.Get(UiIcon.Unit), Task = OathTask.DestroyBuildings, Count = 1, Seconds = 120f, Reward = 20,
            },
            new OathDefinition
            {
                Id = "test_ground", DisplayName = "Hold the Ground",
                Description = "Keep {Count} fighters closer to an enemy HQ than to yours for {HoldSeconds} s without a break, within {Seconds} s. Pays {Reward} Honour.",
                Icon = UiIcons.Get(UiIcon.Unit), Task = OathTask.HoldGround, Count = 4, Seconds = 120f, HoldSeconds = 40f, Reward = 15,
            },
            new OathDefinition
            {
                Id = "test_hall", DisplayName = "Raise the Hall", Description = "Finish {Count} buildings within {Seconds} s. Pays {Reward} Honour.",
                Icon = UiIcons.Get(UiIcon.Unit), Task = OathTask.FinishBuildings, Count = 2, Seconds = 120f, Reward = 8,
            },
        ],
        Statuses =
        [
            new RuleStatusDefinition { Id = "sworn", Title = "{subject}", Description = "A sworn Oath. Everyone sees it." },
            new RuleStatusDefinition { Id = "kept", Title = "Kept: {subject}", Tone = RuleTone.Good },
            new RuleStatusDefinition { Id = "broken", Title = "Broken: {subject}", Tone = RuleTone.Bad },
            new RuleStatusDefinition { Id = "weakened", Title = "Oathbreakers", Description = "Their Units deal {BrokenDamageFactor:%} less damage.", Tone = RuleTone.Bad },
            new RuleStatusDefinition { Id = "offered", Title = "Oaths on offer", ChoicePrompt = "Swear an Oath", ChoiceBlocked = "Needs a finished Stone" },
            new RuleStatusDefinition { Id = "no_place", Title = "Build a Stone to swear Oaths" },
        ],
        Measures =
        [
            new RuleMeasureDefinition { Id = "destroyed", Text = "{amount}/{goal} buildings destroyed" },
            new RuleMeasureDefinition { Id = "forward", Text = "{amount}/{goal} fighters in place" },
            new RuleMeasureDefinition { Id = "held", Text = "Held for {amount} of {goal} s" },
            new RuleMeasureDefinition { Id = "finished", Text = "{amount}/{goal} buildings finished" },
        ],
    };

    private sealed class Restore(
        MatchRulesResource rules, GoodCatalogResource? goods, FactionCatalogResource? factions, BuildingCatalogResource? buildings, UnitCatalogResource? units) : IDisposable
    {
        public void Dispose()
        {
            rules.GoodCatalog = goods;
            rules.FactionCatalog = factions;
            rules.BuildingCatalog = buildings;
            rules.UnitCatalog = units;
        }
    }
}
