using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

[TestSuite]
public sealed class SideColoursTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ARunningMatchTakesOtherSideColoursAtOnceAndGivesThemBack()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_side_colours_248.cfg");
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            GameSettings settings = GameSettings.From(null)!;
            Building hq = nav.MatchController.PlayerHq!;
            Color Worn() => hq.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>()
                .Select(mesh => mesh.MaterialOverride).OfType<StandardMaterial3D>().First(material => material == SidePaletteResource.Default.Of(SideId.Cyan).BuildingMaterial).AlbedoColor;
            MinimapView minimap = nav.Hud!.Minimap;
            Color Marker(bool isFriend) => MinimapView.MarkerColor(minimap, isFriend);
            (Color friend, Color enemy) = (Marker(true), Marker(false));
            int redrawn = 0;
            nav.MatchController.ViewUpdated += _ => redrawn++;
            Color standard = Worn();

            settings.SideColours.Value = SideColours.ColourBlind;
            AssertThat(Worn()).IsNotEqual(standard);
            AssertThat(Worn()).IsEqual(SidePaletteResource.Default.Of(SideId.Cyan).Colour);
            AssertThat(redrawn).IsEqual(1);
            // On the Minimap there is nothing but the brightness to tell them apart by.
            AssertThat(Marker(true).Luminance / Marker(false).Luminance).IsGreater(1.5f);

            settings.SideColours.Reset();
            AssertThat(Worn().IsEqualApprox(standard)).IsTrue();
            AssertThat((Marker(true), Marker(false))).IsEqual((friend, enemy));
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
