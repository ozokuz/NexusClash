using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens.Title;

/// <summary>
/// The Faction picker of Match setup with all 42 Factions: what it shows, finding one by typing, using
/// it by keyboard alone, and fitting the smallest screen at the largest UI scale.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FactionPickerTests
{
    private const string TestSettingsPath = "user://test_settings_faction_picker_91.cfg";

    private Node3D? _titleHost;
    private IDisposable? _isolatedSettings;
    private IDisposable? _factions;
    private TitleScreenController _title = null!;

    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();
    private MatchSetupPanel Setup => _title.MatchSetup;
    private FactionPickerView Picker => Setup.FactionPicker;

    [BeforeTest]
    public void SetUp()
    {
        _isolatedSettings = UiTestHelper.UseIsolatedSettings(TestSettingsPath);
        _factions = PlannedFactions.Install();
        _title = UiTestHelper.CreateTitleScene(out Node3D host).TitleController;
        _titleHost = host;
        SceneRoutes.SceneChanger = _ => { };
        _title.CreateMatchButton.InvokeClick();
    }

    [AfterTest]
    public void TearDown()
    {
        GameSettings.From(null)!.SetUiScale(GameSettings.DefaultUiScale);
        LanTestHelper.CleanupLanAndUi(_titleHost);
        _factions?.Dispose();
        _isolatedSettings?.Dispose();
    }

    private static async Task Frames(int count = 4)
    {
        for (int i = 0; i < count; i++)
        {
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>Presses and releases a key as the keyboard would, through whatever has the focus.</summary>
    private static void Press(Key key, char unicode = '\0')
    {
        foreach (bool pressed in new[] { true, false })
        {
            using InputEventKey input = new() { Keycode = key, PhysicalKeycode = key, Unicode = pressed ? unicode : 0, Pressed = pressed };
            Tree.Root.PushInput(input);
        }
    }

    /// <summary>Types <paramref name="text"/>; Godot reports the changed text at the end of the frame.</summary>
    private static async Task Type(string text)
    {
        foreach (char letter in text)
        {
            Press((Key)char.ToUpperInvariant(letter), letter);
        }

        await Frames();
    }

    private async Task OpenPicker(SideId side)
    {
        Setup.FactionField(side).GrabFocus();
        Press(Key.Enter);
        await Frames();
    }

    private static void AssertOnScreen(Control control)
    {
        Rect2 screen = Tree.Root.GetVisibleRect();
        AssertThat(screen.Encloses(control.GetGlobalRect()))
            .OverrideFailureMessage($"{control.GetPath()} at {control.GetGlobalRect()} is not inside {screen}.").IsTrue();
    }

    private bool IsMarkedRowInView() => Picker.Scroll.GetGlobalRect().Grow(0.5f).Encloses(Picker.MarkedRow!.GetGlobalRect());

    private static Control? Focused => Tree.Root.GuiGetFocusOwner();

    private string[] Listed => [.. Picker.Rows.Where(row => row.Visible).Select(row => row.NameLabel.Text)];

    [TestCase]
    public async Task AFactionIsFoundAndPickedWithTheKeyboardAloneAndFocusReturnsToTheSeat()
    {
        await OpenPicker(SideId.Orange);
        AssertThat(Picker.IsOpen).IsTrue();

        await Type("lingering");
        AssertThat(Picker.MarkedRow!.NameLabel.Text).IsEqual("The Lingering");
        Press(Key.Enter);
        await Frames();

        FactionField orange = Setup.FactionField(SideId.Orange);
        AssertThat(Picker.IsOpen).IsFalse();
        AssertThat(orange.SelectedText).IsEqual("The Lingering");
        AssertThat(Setup.Settings.FactionOf(SideId.Orange)).IsEqual(new DefinitionId("the_lingering"));
        AssertThat(Setup.FactionField(SideId.Cyan).SelectedText).IsEqual("Clankers");
        AssertThat(Focused == orange).IsTrue();
    }

    [TestCase]
    public async Task EachFactionShowsItsNamePeopleRuleAndTwoHeroes()
    {
        await OpenPicker(SideId.Cyan);

        AssertThat(Listed.Length).IsEqual(42);
        FactionPickerRow elarans = Picker.Rows[1];
        AssertThat(elarans.NameLabel.Text).IsEqual("Elarans");
        AssertThat(elarans.PeopleLabel.Text).IsEqual("Humans");
        AssertThat(elarans.RuleLabel.Text).Contains("Retrain");
        AssertThat(elarans.HeroesLabel.Text).Contains("Captain Maren Vale").Contains("Archmage Ysolde Tarn");
    }

    [TestCase]
    public async Task TheMarkStartsOnTheSeatsFactionAndMovesWithTheKeyboardStayingInView()
    {
        Setup.ChooseFaction(SideId.Orange, new DefinitionId("somnari"));
        await OpenPicker(SideId.Orange);
        AssertThat(Picker.MarkedRow!.NameLabel.Text).IsEqual("Somnari");
        AssertThat(Picker.MarkedRow.CurrentLabel.Visible).IsTrue();
        AssertThat(IsMarkedRowInView()).IsTrue();

        Press(Key.Down);
        AssertThat(Picker.MarkedRow.NameLabel.Text).IsEqual("Greyfall");
        Press(Key.Up);
        Press(Key.Up);
        AssertThat(Picker.MarkedRow.NameLabel.Text).IsEqual("The Lingering");

        for (int i = 0; i < 20; i++)
        {
            Press(Key.Pagedown);
        }

        await Frames();
        AssertThat(Picker.MarkedRow.NameLabel.Text).IsEqual("The Registry");
        AssertThat(IsMarkedRowInView()).IsTrue();
        for (int i = 0; i < 20; i++)
        {
            Press(Key.Pageup);
        }

        await Frames();
        AssertThat(Picker.MarkedRow.NameLabel.Text).IsEqual("Clankers");
        AssertThat(IsMarkedRowInView()).IsTrue();
    }

    [TestCase]
    public async Task TypingFindsPeopleHeroesAndRulesAndMarksAFactionByNameFirst()
    {
        await OpenPicker(SideId.Cyan);

        await Type("maren");
        AssertThat(string.Join(", ", Listed)).IsEqual("Elarans");
        Picker.SearchField.Clear();
        await Type("Storm djinn");
        AssertThat(string.Join(", ", Listed)).IsEqual("Tempestari");
        Picker.SearchField.Clear();
        await Type("timetable");
        AssertThat(string.Join(", ", Listed)).IsEqual("Ratline Union");

        // Words like these are in many Rules, but only one Faction is called this.
        Picker.SearchField.Clear();
        await Type("the l");
        AssertThat(Listed.Length).IsGreater(1);
        AssertThat(Listed[0]).IsNotEqual("The Lingering");
        AssertThat(Picker.MarkedRow!.NameLabel.Text).IsEqual("The Lingering");
    }

    [TestCase]
    public async Task ASearchThatFindsNothingSaysSoAndEnterPicksNothing()
    {
        await OpenPicker(SideId.Cyan);

        await Type("zzz");
        AssertThat(Listed.Length).IsEqual(0);
        AssertThat(Picker.EmptyText.IsVisibleInTree()).IsTrue();
        Press(Key.Enter);
        AssertThat(Picker.IsOpen).IsTrue();

        for (int i = 0; i < 3; i++)
        {
            Press(Key.Backspace);
        }

        await Frames();
        AssertThat(Listed.Length).IsEqual(42);
        AssertThat(Picker.EmptyText.Visible).IsFalse();
        AssertThat(Picker.MarkedRow != null).IsTrue();
    }

    [TestCase]
    public async Task EscapeClosesOnlyThePickerWithoutPicking()
    {
        await OpenPicker(SideId.Orange);
        Press(Key.Down);
        Press(Key.Escape);
        await Frames();

        AssertThat(Picker.IsOpen).IsFalse();
        AssertThat(Setup.IsOpen).IsTrue();
        AssertThat(Setup.FactionField(SideId.Orange).SelectedText).IsEqual("Clankers");
        AssertThat(Focused == Setup.FactionField(SideId.Orange)).IsTrue();
    }

    [TestCase]
    public async Task TabStaysInThePickerAndTheCancelButtonClosesIt()
    {
        await OpenPicker(SideId.Orange);
        Press(Key.Tab);
        AssertThat(Focused == Picker.CancelButton).IsTrue();
        Press(Key.Tab);
        AssertThat(Focused == Picker.SearchField).IsTrue();
        await Type("rats");
        AssertThat(Picker.MarkedRow!.NameLabel.Text).IsEqual("Ratline Union");

        Press(Key.Tab);
        Press(Key.Escape);
        await Frames();
        AssertThat(Picker.IsOpen).IsFalse();
        AssertThat(Setup.IsOpen).IsTrue();
        AssertThat(Focused == Setup.FactionField(SideId.Orange)).IsTrue();
    }

    [TestCase]
    public async Task AClickPicksAFactionForABotsSeat()
    {
        await OpenPicker(SideId.Orange);
        Vector2 point = Picker.Rows.Single(row => row.NameLabel.Text == "Sylvaren").GetGlobalRect().GetCenter();
        foreach (bool pressed in new[] { true, false })
        {
            using InputEventMouseButton click = new() { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = point, GlobalPosition = point };
            Tree.Root.PushInput(click, inLocalCoords: true);
        }

        await Frames();
        AssertThat(Picker.IsOpen).IsFalse();
        AssertThat(Setup.FactionField(SideId.Orange).SelectedText).IsEqual("Sylvaren");
    }

    /// <summary>1280×720 with four Seats, at both ends of the UI scale the ticket names.</summary>
    [TestCase(1.0f)]
    [TestCase(1.5f)]
    public async Task EverySeatAndThePickerFitTheSmallestScreen(float uiScale)
    {
        // The headless window is square, whatever the project asks for.
        Vector2I headlessSize = Tree.Root.Size;
        using var restoreWindow = new Defer(() => Tree.Root.Size = headlessSize);
        Tree.Root.Size = new Vector2I(1280, 720);
        GameSettings.From(null)!.SetUiScale(uiScale);
        Setup.ChooseFormat(MatchFormat.FreeForAllFour);
        await Frames();
        AssertThat(Tree.Root.GetVisibleRect().Size.IsEqualApprox(new Vector2(1280f, 720f) / uiScale)).IsTrue();
        foreach (SideId side in SideIds.All)
        {
            AssertOnScreen(Setup.FactionField(side));
        }

        // Every name can be read in full beside its Seat.
        FactionField cyan = Setup.FactionField(SideId.Cyan);
        foreach (string name in MatchConfig.AvailableFactions.Select(faction => faction.DisplayName))
        {
            float needed = cyan.GetThemeFont("font").GetStringSize(name, fontSize: cyan.GetThemeFontSize("font_size")).X
                + cyan.GetThemeStylebox("normal").GetMinimumSize().X + cyan.Icon.GetWidth() + cyan.GetThemeConstant("h_separation");
            AssertThat(cyan.Size.X).OverrideFailureMessage($"{name} needs {needed}, but the field is {cyan.Size.X} wide.").IsGreaterEqual(needed);
        }

        AssertOnScreen(Setup.StartButton);
        AssertOnScreen(Setup.CancelButton);

        await OpenPicker(SideId.Magenta);
        AssertOnScreen(Picker.SearchField);
        AssertOnScreen(Picker.CancelButton);
        AssertOnScreen(Picker.Scroll);
        // Enough Factions at a glance to scan the list.
        AssertThat(Picker.Scroll.Size.Y / Picker.Rows[0].Size.Y).IsGreater(5f);
        AssertThat(Picker.Rows[^1].Size.X).IsLessEqual(Picker.Scroll.Size.X);
    }

    private sealed class Defer(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
