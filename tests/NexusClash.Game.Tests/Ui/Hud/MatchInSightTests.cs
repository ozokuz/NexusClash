using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>
/// The match stays in sight in every mode (#287), playing and watching. Every mode there is has a line here. Where one fails, the HUD takes too much, not the limit too little.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchInSightTests
{
    private const string SettingsPath = "user://test_settings_in_sight_287.cfg";
    private const int LayoutFrames = 8;

    /// <summary>How much of the screen the HUD may cover before the player opens anything.</summary>
    private const float MostCovered = 0.25f;

    private static readonly Vector2I[] _sizes = [new(1280, 720), new(1920, 1080)];

    private System.IDisposable? _isolated;
    private Vector2I _windowSize;
    private Node3D? _host;

    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    /// <summary>The middle of the screen: half its width and half its height, about its centre. At 1280×720 that is x 320 to 960 and y 180 to 540.</summary>
    private static Rect2 MiddleOf(Rect2 screen) => new(screen.Position + (screen.Size * 0.25f), screen.Size * 0.5f);

    [BeforeTest]
    public void SetUp()
    {
        _isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        _windowSize = Root.Size;
    }

    [AfterTest]
    public void TearDown()
    {
        Root.Size = _windowSize;
        LeaveMatch();
        _isolated?.Dispose();
    }

    [TestCase("short_combat", false)]
    [TestCase("short_combat", true)]
    [TestCase("short_economy", false)]
    [TestCase("short_economy", true)]
    [TestCase("long_combined", false)]
    [TestCase("long_combined", true)]
    public async Task TheHudCoversAtMostAQuarterOfTheScreenAndNothingOfItsMiddle(string mode, bool isWatching)
    {
        foreach (Vector2I size in _sizes)
        {
            Root.Size = size;
            ArenaHudController hud = await Start(mode, isWatching);
            Rect2 screen = Root.GetVisibleRect();
            (Control Drawn, Rect2 Place)[] covered = [.. Drawn(hud, screen)];

            string inMiddle = string.Join("\n", covered.Where(each => each.Place.Intersects(MiddleOf(screen))).Select(each => $"{hud.GetPathTo(each.Drawn)} {each.Place}"));
            AssertThat(inMiddle).OverrideFailureMessage($"In the middle at {size}:\n{inMiddle}").IsEmpty();
            float share = AreaOf([.. covered.Select(each => each.Place)]) / screen.Area;
            AssertThat(share).OverrideFailureMessage($"The HUD covers {share:P1} of the screen at {size}.").IsBetween(0.01f, MostCovered);
            LeaveMatch();
        }
    }

    [TestCase("short_economy")]
    [TestCase("long_combined")]
    public async Task AButtonStandsInTheSamePlaceForWhoeverWatches(string mode)
    {
        string[] playing = ButtonsOf(await Start(mode, isWatching: false));
        LeaveMatch();
        string[] watching = ButtonsOf(await Start(mode, isWatching: true));

        AssertThat(watching.Length).IsGreater(1);
        AssertThat(string.Join(' ', playing.Take(watching.Length))).IsEqual(string.Join(' ', watching));
        AssertThat(string.Join(' ', playing.Take(2))).IsEqual("EventsPanelButton GladesPanelButton");
    }

    private static string[] ButtonsOf(ArenaHudController hud) =>
        [.. hud.TopLeftButtons.GetChildren().OfType<UiButton>().Where(button => button.Visible).Select(button => button.Name.ToString()).Where(name => name.EndsWith("PanelButton", System.StringComparison.Ordinal))];

    /// <summary>A match of two Factions whose own rules have a panel, one second in.</summary>
    private async Task<ArenaHudController> Start(string mode, bool isWatching)
    {
        MatchSettings settings = MatchSettings.Default with { Factions = [new DefinitionId("gorrakai"), new DefinitionId("cinderhoard")] };
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(isWatching ? settings with { Seats = MatchSeats.BotVsBot } : settings, new DefinitionId(mode)));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetPhysicsProcess(false);
        nav.MatchController.RunTicks(20);
        for (int i = 0; i < LayoutFrames; i++)
        {
            await Root.ToSignal(Root.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        AssertThat(nav.MatchController.IsSpectating).IsEqual(isWatching);
        return nav.Hud!;
    }

    private void LeaveMatch()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    /// <summary>What draws something, with the part of the screen it takes. What stands over a building on the Map is part of the match, not of the HUD over it.</summary>
    private static IEnumerable<(Control Drawn, Rect2 Place)> Drawn(Node node, Rect2 within)
    {
        if (node is CanvasItem { Visible: false } or CanvasItem { Modulate.A: < 0.01f } or CanvasLayer { Visible: false } || node.Name == "FlowView" || node.Name == "StandstillSigns")
        {
            yield break;
        }

        if (node is Control control)
        {
            Rect2 place = control.GetGlobalRect().Intersection(within);
            if (place.HasArea() && control.SelfModulate.A > 0.01f && Draws(control))
            {
                yield return (control, place);
            }

            within = control.ClipContents ? place : within;
        }

        foreach ((Control, Rect2) below in node.GetChildren().SelectMany(child => Drawn(child, within)))
        {
            yield return below;
        }
    }

    private static bool Draws(Control control) => control switch
    {
        Label label => label.Text.Length > 0,
        RichTextLabel text => text.Text.Length > 0,
        TextureRect picture => picture.Texture != null,
        ColorRect colour => colour.Color.A > 0.01f,
        Button button => IsSeen(button.GetThemeStylebox("normal")),
        PanelContainer or Panel => IsSeen(control.GetThemeStylebox("panel")),
        Godot.Range => true,
        _ => control.GetType().GetMethod("_Draw", BindingFlags.Instance | BindingFlags.Public)?.DeclaringType?.Namespace?.StartsWith("NexusClash", System.StringComparison.Ordinal) == true,
    };

    private static bool IsSeen(StyleBox style) => style switch
    {
        StyleBoxEmpty => false,
        UiFrame frame => frame.IsSeen,
        StyleBoxFlat flat => (flat.DrawCenter && flat.BgColor.A > 0.01f) || (flat.BorderColor.A > 0.01f && flat.GetBorderWidthMin() + flat.BorderWidthLeft + flat.BorderWidthTop > 0),
        _ => true,
    };

    /// <summary>The area of all of <paramref name="places"/> together, with what several of them cover counted once.</summary>
    private static float AreaOf(Rect2[] places)
    {
        float[] lefts = [.. places.SelectMany(place => new[] { place.Position.X, place.End.X }).Distinct().Order()];
        return lefts.Zip(lefts.Skip(1)).Sum(column =>
        {
            float height = 0f;
            float reached = float.MinValue;
            foreach (Rect2 place in places.Where(place => place.Position.X <= column.First && place.End.X >= column.Second).OrderBy(place => place.Position.Y))
            {
                height += Mathf.Max(0f, place.End.Y - Mathf.Max(reached, place.Position.Y));
                reached = Mathf.Max(reached, place.End.Y);
            }

            return height * (column.Second - column.First);
        });
    }
}
