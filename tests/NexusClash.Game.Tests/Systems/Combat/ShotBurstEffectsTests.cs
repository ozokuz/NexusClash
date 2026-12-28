using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Systems.Combat;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Screens;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>A rocket shows a burst where it lands, as wide as it hurts; a shot without a blast shows none.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ShotBurstEffectsTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase("boomer", 1)]
    [TestCase("combat_robot", 0)]
    public void AShotBurstsWhereItLandsWhenItsWeaponHasABlast(string shooter, int bursts)
    {
        using OpenCountry country = new();
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [ShippedSnaggletooths.Id, new DefinitionId("clankers")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        nav.Arena!.FogOfWar.ExploreWholeMap();
        nav.Arena.FogOfWar.ToggleFullMapReveal();
        Vector3 at = OpenGround.Near(match, Vector3.Zero, 14f);
        Unit unit = match.SpawnUnit(SideId.Cyan, new DefinitionId(shooter), at);
        match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, at + new Vector3(6f, 0f, 0f));
        match.Simulation!.SetAmmo(unit.Id, 8);
        Explosions explosions = nav.GetNode<Explosions>("MatchSystems/Explosions");

        int shots = 0;
        for (int i = 0; i < 40 && shots == 0; i++)
        {
            match.RunTicks(1);
            shots = 8 - match.Simulation.GetUnit(unit.Id).Weapon!.Ammo;
        }

        AssertThat(shots).IsEqual(1);
        AssertThat(explosions.Running.Count).IsEqual(bursts);
        if (bursts > 0)
        {
            Vector3 burst = explosions.Running[0].GlobalPosition;
            AssertThat(new Vector2(burst.X - at.X - 6f, burst.Z - at.Z).Length()).IsLess(2.1f);
        }
    }

    [TestCase(AbilitySlot.FirstCombat, 4, 1.5f)]
    [TestCase(AbilitySlot.SecondCombat, 1, 3.5f)]
    public void WhatAHeroBlowsUpShowsAsWideAsItHurts(AbilitySlot slot, int blasts, float radius)
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [ShippedSnaggletooths.Id, new DefinitionId("clankers")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        nav.Arena!.FogOfWar.ExploreWholeMap();
        Vector3 at = OpenGround.Near(match, Vector3.Zero, 14f);
        Unit hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Grizzik, at);
        Explosions explosions = nav.GetNode<Explosions>("MatchSystems/Explosions");
        match.RunTicks(1);

        match.Submit(MatchOrder.CastAbility(SideId.Cyan, hero.Id, slot, (at + new Vector3(6f, 0f, 0f)).ToNumerics()));
        match.RunTicks(2);

        AssertThat(explosions.Running.Count).IsEqual(blasts);
        foreach (ExplosionVisual blast in explosions.Running)
        {
            AssertThat(blast.Reach).IsEqual(radius);
            Vector3 off = blast.GlobalPosition - (slot == AbilitySlot.FirstCombat ? at + new Vector3(6f, 0f, 0f) : at);
            AssertThat(new Vector2(off.X, off.Z).Length()).IsLess(3.1f);
        }
    }
}
