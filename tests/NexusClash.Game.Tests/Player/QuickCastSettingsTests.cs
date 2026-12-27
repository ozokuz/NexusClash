using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>Which value of quick cast goes for an ability, what settings.cfg keeps of it, and which Heroes the settings list (#247).</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class QuickCastSettingsTests
{
    private const string SettingsPath = "user://test_settings_quick_cast_247.cfg";

    [TestCase]
    public void AnAbilitysOwnValueBeatsItsHerosAndThatTheGeneralOneAlsoAfterARestart()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        UnitDefinition foreman = UnitCatalog.Default.Find(HeroIds.Foreman)!;
        UnitDefinition bulwark = UnitCatalog.Default.Find(HeroIds.Bulwark)!;
        QuickCastSettings casts = GameSettings.From(null)!.QuickCasts;
        casts.General.Value = QuickCast.OnPress;
        casts.SetOwn(foreman, null, QuickCast.OnRelease);
        casts.SetOwn(foreman, AbilitySlot.Support, QuickCast.Off);

        GameSettings restarted = new();
        restarted.UseSettingsPath(SettingsPath);
        foreach (QuickCastSettings each in new[] { casts, restarted.QuickCasts })
        {
            AssertThat(each.For(bulwark, AbilitySlot.Support)).IsEqual(QuickCast.OnPress);
            AssertThat(each.For(foreman, AbilitySlot.SecondCombat)).IsEqual(QuickCast.OnRelease);
            AssertThat(each.For(foreman, AbilitySlot.Support)).IsEqual(QuickCast.Off);
            each.SetOwn(foreman, AbilitySlot.Support, null);
            AssertThat(each.For(foreman, AbilitySlot.Support)).IsEqual(QuickCast.OnRelease);
            each.ClearOwn();
            AssertThat(each.For(foreman, AbilitySlot.Support)).IsEqual(QuickCast.OnPress);
        }

        restarted.Free();
    }

    [TestCase]
    public void AHeroOfAnotherVersionKeepsItsValueAndAnUnknownValueIsDropped()
    {
        ConfigFile file = new();
        file.SetValue("casts", "hero_to_come/leap", "OnPress");
        file.SetValue("casts", "foreman_01", "OnBlink");
        file.SetValue("casts", "bulwark", 7);
        QuickCastSettings casts = new();
        casts.ReadOwn(file, "casts");
        ConfigFile written = new();
        casts.WriteOwn(written, "casts");

        AssertThat(written.GetSectionKeys("casts")).IsEqual(new[] { "hero_to_come/leap" });
        AssertThat(written.GetValue("casts", "hero_to_come/leap").AsString()).IsEqual("OnPress");
    }

    [TestCase]
    public void AnyHeroOfTheCatalogIsListedWithTheAbilitiesThatAreAimed()
    {
        AbilityDefinition passive = Ability("p", AbilityKind.Passive, AbilityTargeting.Self);
        AbilityDefinition onItself = Ability("s", AbilityKind.Castable, AbilityTargeting.Self);
        AbilityDefinition aimed = Ability("a", AbilityKind.Castable, AbilityTargeting.Point);
        AbilityDefinition aimedInTrade = Ability("t", AbilityKind.Castable, AbilityTargeting.Self);
        aimedInTrade.WithoutCombat = Ability("t_in_trade", AbilityKind.Castable, AbilityTargeting.Building);
        var catalog = UnitCatalog.For(new UnitCatalogResource
        {
            Units = [Hero("new_hero", passive, onItself, aimed, passive, aimedInTrade), Hero("nothing_to_aim", passive, onItself, onItself, passive, onItself)],
        });

        IReadOnlyList<QuickCastHero> heroes = QuickCastSettings.HeroesOf(catalog);
        AssertThat(heroes[0].Hero.Id).IsEqual("new_hero");
        AssertThat(heroes[0].Slots.ToArray()).IsEqual(new[] { AbilitySlot.SecondCombat, AbilitySlot.Support });
        AssertThat(heroes.Any(hero => hero.Hero.Id == "nothing_to_aim" || !hero.Hero.IsHero)).IsFalse();
        AssertThat(heroes.Any(hero => hero.Hero.DefinitionId == HeroIds.Foreman)).IsTrue();
    }

    private static AbilityDefinition Ability(string id, AbilityKind kind, AbilityTargeting targeting) => new() { Id = id, Kind = kind, Targeting = targeting };

    private static UnitDefinition Hero(string id, params AbilityDefinition[] abilities) => new() { Id = id, DisplayName = id, Abilities = abilities };
}
