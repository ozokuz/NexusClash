using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Player;
using NexusClash.Ui.Hud.Panels;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Panels;

/// <summary>The rules of the panels (#282): where they stand, what closes what, and what Escape closes. Every panel here is 300 × 200, or 100 × 30 when minimised.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PanelDeskTests
{
    private readonly Dictionary<string, Vector2> _sizes = [];
    private PanelDesk _desk = new();

    [BeforeTest]
    public void SetUp()
    {
        _sizes.Clear();
        _desk = new PanelDesk();
        _desk.Fit(new Vector2(1280f, 720f), []);
    }

    [TestCase]
    public void OpeningAPanelClosesWhatItWouldCoverButStepsAsideForAPinnedOne()
    {
        DeskPanel first = Add("first", PanelPlace.TopRight(14f, 64f));
        DeskPanel second = Add("second", PanelPlace.TopRight(14f, 100f));
        DeskPanel elsewhere = Add("elsewhere", PanelPlace.TopLeft(14f, 64f));
        _desk.Open(elsewhere);
        _desk.Open(first);

        _desk.Open(second);
        AssertThat(first.IsShown).IsFalse();
        AssertThat(elsewhere.IsOpen).IsTrue();

        _desk.SetPinned(second, true);
        _desk.Open(first);
        AssertThat(second.IsOpen && first.IsOpen).IsTrue();
        AssertThat(_desk.RectOf(first).Intersects(_desk.RectOf(second))).IsFalse();

        // Without room it covers the pinned one, which stays.
        _desk.Close(first);
        _desk.Fit(new Vector2(320f, 240f), []);
        _desk.Open(first);
        AssertThat(second.IsOpen && first.IsOpen).IsTrue();
    }

    [TestCase]
    public void EscapeClosesTheLastOpenedPanelButNoneThatIsPinnedOrWasThereFromTheStart()
    {
        DeskPanel start = Add("start", PanelPlace.TopLeft(14f, 64f), PanelStart.Open);
        DeskPanel pinned = Add("pinned", PanelPlace.TopLeft(14f, 400f));
        DeskPanel older = Add("older", PanelPlace.TopRight(14f, 64f));
        DeskPanel newer = Add("newer", PanelPlace.TopRight(14f, 400f));
        _desk.Restore(definition => definition.StartOf(isWatching: false));
        foreach (DeskPanel panel in new[] { older, newer, pinned })
        {
            _desk.Open(panel);
        }

        _desk.SetPinned(pinned, true);

        AssertThat(_desk.CloseLast()).IsTrue();
        AssertThat(Shown()).ContainsExactly("start", "pinned", "older");
        AssertThat(_desk.CloseLast()).IsTrue();
        AssertThat(_desk.CloseLast()).IsFalse();
        AssertThat(Shown()).ContainsExactly("start", "pinned");
    }

    [TestCase]
    public void APanelStaysInTheWindowWhateverChangesAndGrowsDownwards()
    {
        DeskPanel panel = Add("panel", PanelPlace.TopLeft(14f, 64f));
        _desk.Open(panel);
        _desk.Drag(panel, new Vector2(5000f, 380f));
        _desk.Drop(panel);
        AssertThat(_desk.RectOf(panel)).IsEqual(new Rect2(980f, 380f, 300f, 200f));

        _sizes["panel"] = new Vector2(300f, 300f);
        AssertThat(_desk.RectOf(panel).Position.Y).IsEqual(380f);
        _sizes["panel"] = new Vector2(300f, 500f);
        AssertThat(_desk.RectOf(panel).End.Y).IsEqual(720f);
        _sizes["panel"] = new Vector2(300f, 200f);

        // It stands as far from the same edges in any window, and comes back from a small one.
        _desk.Fit(new Vector2(1920f, 1080f), []);
        AssertThat(_desk.RectOf(panel).Position).IsEqual(new Vector2(1620f, 740f));
        _desk.Fit(new Vector2(640f, 300f), []);
        AssertThat(new Rect2(0f, 0f, 640f, 300f).Encloses(_desk.RectOf(panel))).IsTrue();
        _desk.Fit(new Vector2(1280f, 720f), []);
        AssertThat(_desk.RectOf(panel).Position).IsEqual(new Vector2(980f, 380f));
    }

    [TestCase]
    public void APanelAtHomeKeepsClearOfTheBarsAndADraggedOneStaysWhereItIs()
    {
        DeskPanel home = Add("home", PanelPlace.TopRight(14f, 64f));
        DeskPanel dragged = Add("dragged", PanelPlace.TopLeft(14f, 64f));
        _desk.Open(home);
        _desk.Open(dragged);
        _desk.Drag(dragged, new Vector2(100f, 500f));
        _desk.Drop(dragged);
        Rect2 before = _desk.RectOf(home);
        Rect2 selection = new(950f, 200f, 330f, 520f);

        _desk.Fit(new Vector2(1280f, 720f), [selection, new Rect2(0f, 450f, 400f, 270f)]);
        AssertThat(_desk.RectOf(home).Intersects(selection)).IsFalse();
        AssertThat(_desk.RectOf(dragged).Position).IsEqual(new Vector2(100f, 500f));

        // While it can't go home it stays there, though the bars change.
        for (int look = 0; look < 10; look++)
        {
            _desk.Fit(new Vector2(1280f, 720f), [selection]);
        }

        Rect2 aside = _desk.RectOf(home);
        _desk.Fit(new Vector2(1280f, 720f), [new(960f, 200f, 320f, 520f)]);
        AssertThat(_desk.RectOf(home)).IsEqual(aside);

        _desk.Fit(new Vector2(1280f, 720f), []);
        AssertThat(_desk.RectOf(home)).IsEqual(before);
    }

    /// <summary>Texts wrap a frame after they are shown, so a panel is taller at first than it stays. One that grows while the player reads it only moves when it has to.</summary>
    [TestCase]
    public void APanelWhoseSizeChangedFindsItsPlaceAnew()
    {
        DeskPanel pinned = Add("pinned", PanelPlace.TopLeft(14f, 64f), PanelStart.Pinned);
        DeskPanel opened = Add("opened", PanelPlace.TopLeft(206f, 64f));
        _desk.Restore(definition => definition.StartOf(isWatching: false));
        _sizes["opened"] = new Vector2(300f, 900f);
        _desk.Open(opened);
        _sizes["opened"] = new Vector2(300f, 200f);

        _desk.Fit(new Vector2(1280f, 720f), []);
        AssertThat(_desk.RectOf(opened).Position).IsEqual(new Vector2(322f, 64f));
        AssertThat(_desk.RectOf(pinned).Position).IsEqual(new Vector2(14f, 64f));

        for (int look = 0; look < 10; look++)
        {
            _desk.Fit(new Vector2(1280f, 720f), []);
        }

        _sizes["opened"] = new Vector2(500f, 400f);
        _desk.Fit(new Vector2(1280f, 720f), []);
        AssertThat(_desk.RectOf(opened).Position).IsEqual(new Vector2(322f, 64f));
        _sizes["pinned"] = new Vector2(400f, 200f);
        _desk.Fit(new Vector2(1280f, 720f), []);
        AssertThat(_desk.RectOf(opened).Intersects(_desk.RectOf(pinned))).IsFalse();
    }

    private DeskPanel Add(string id, PanelPlace home, PanelStart start = PanelStart.Closed)
    {
        _sizes[id] = new Vector2(300f, 200f);
        DeskPanel? panel = null;
        panel = _desk.Add(new HudPanelDefinition(id, id, id, GameActions.ToggleRivals, home) { AtStart = start },
            () => panel!.State.IsMinimised ? new Vector2(100f, 30f) : _sizes[id]);
        _desk.SetAvailable(panel, true);
        return panel;
    }

    private string[] Shown() => [.. _desk.Panels.Where(panel => panel.IsShown).Select(panel => panel.Definition.Id)];
}
