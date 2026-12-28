using System.Linq;
using GdUnit4;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.Panels;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Notices;

/// <summary>Which notices show and in what order: a running deadline first, a dismissed one once more before it is too late, and nothing that moves away under the mouse.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class NoticeBoardTests
{
    private NoticeBoard _board = null!;

    [BeforeTest]
    public void SetUp() => _board = new NoticeBoard();

    [TestCase]
    public void TheNearestDeadlineComesFirstAndTheRestIsFolded()
    {
        _board.Update([Telling("offer", null), Telling("strike", 3f), Deadline("contract", 200f), Deadline("event", 40f), Deadline("auction", 20f), Telling("shock", 90f)]);

        AssertThat(Shown()).IsEqual("auction event contract strike");
        AssertThat(string.Join(' ', _board.More.Select(notice => notice.Key))).IsEqual("shock offer");

        // Lives go before any deadline.
        AssertThat(_board.Update([Deadline("event", 40f), Deadline("auction", 20f), Telling("air", null) with { IsUrgent = true }])).IsTrue();
        AssertThat(Shown()).IsEqual("air auction event");
    }

    /// <summary>One countdown ticks once a second and another all the time, so of two that end together now this is nearer and now that.</summary>
    [TestCase]
    public void DeadlinesThatEndTogetherKeepTheirOrder()
    {
        _board.Update([Deadline("trader", 60f), Deadline("glade", 60.4f)]);
        _board.Update([Deadline("trader", 60f), Deadline("glade", 59.5f)]);
        AssertThat(Shown()).IsEqual("trader glade");

        _board.Update([Deadline("trader", 59f), Deadline("glade", 40f), Deadline("auction", 58.5f)]);
        AssertThat(Shown()).IsEqual("glade auction trader");
    }

    [TestCase]
    public void ADismissedDeadlineComesBackOnceBeforeItsEnd()
    {
        _board.Update([Deadline("contract", 100f)]);
        _board.Dismiss(_board.Lines[0]!);
        AssertThat(Shown()).IsEmpty();

        AssertThat(_board.Update([Deadline("contract", 10f)])).IsTrue();
        AssertThat(Shown()).IsEqual("contract");
        AssertThat(_board.Update([Deadline("contract", 9f)])).IsFalse();
        _board.Dismiss(_board.Lines[0]!);
        _board.Update([Deadline("contract", 5f)]);
        AssertThat(Shown()).IsEmpty();

        // Nobody is bothered again with what they can do nothing about.
        _board.Update([Telling("strike", 100f)]);
        _board.Dismiss(_board.Lines[0]!);
        _board.Update([Telling("strike", 5f)]);
        AssertThat(Shown()).IsEmpty();
    }

    /// <summary>A Final Call on the player is loud from its first second, and still warns again before it is too late.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void ADeadlineDismissedWhileItIsLoudComesBackOnceToo(bool isAllHidden)
    {
        _board.IsUrgentOnly = isAllHidden;
        _board.Update([FinalCall(120f)]);
        _board.Dismiss(_board.Lines[0]!);
        AssertThat(_board.Update([FinalCall(60f)])).IsFalse();
        AssertThat(Shown()).IsEmpty();

        AssertThat(_board.Update([FinalCall(10f)])).IsTrue();
        AssertThat(Shown()).IsEqual("call");
        _board.Dismiss(_board.Lines[0]!);
        AssertThat(_board.Update([FinalCall(2f)])).IsFalse();
        AssertThat(Shown()).IsEmpty();
    }

    [TestCase]
    public void ALoudDeadlineIsNeverFoldedBehindSoonerOnesThatThePlayerCantActOn()
    {
        Notice[] others = [Other("a", 1f), Other("b", 2f), Other("c", 3f), Other("d", 4f)];
        _board.Update([.. others, Deadline("auction", 40f)]);
        AssertThat(Shown()).IsEqual("a b c d");

        _board.Update([.. others, Deadline("auction", 10f)]);
        AssertThat(Shown()).IsEqual("auction a b c");

        // A bid at the last moment gives it more time, and the line stays where it is.
        _board.Update([.. others, Deadline("auction", 20f)]);
        AssertThat(Shown()).IsEqual("auction a b c");

        static Notice Other(string key, float seconds) => Deadline(key, seconds) with { CanAct = false };
    }

    [TestCase]
    public void UnderHideAllOnlyWhatNeedsThePlayerNowIsLeft()
    {
        _board.Update([Deadline("auction", 5f), Deadline("contract", 100f), Telling("strike", 5f)]);
        _board.IsUrgentOnly = true;

        AssertThat(Shown()).IsEqual("auction");
        AssertThat(_board.More.Count).IsEqual(0);
    }

    [TestCase]
    public void LinesUnderTheMouseStayWhereTheyAreUnlessSomethingIsUrgent()
    {
        _board.Update([Deadline("event", 40f), Deadline("contract", 100f)]);
        _board.IsHeld = true;

        _board.Update([Deadline("contract", 99f), Deadline("auction", 30f)]);
        AssertThat(Shown()).IsEqual("- contract auction");
        _board.Update([Deadline("contract", 98f), Deadline("auction", 29f), Deadline("call", 5f)]);
        AssertThat(Shown()).IsEqual("call auction contract");
    }

    [TestCase]
    public void APanelIsUnreadUntilItIsOpenedOrItsNoticeDismissed()
    {
        _board.Update([Deadline("auction", 40f), Deadline("contract", 100f)]);
        AssertThat(_board.IsUnread(HudPanelTable.Deals)).IsTrue();
        AssertThat(_board.IsUnread(HudPanelTable.Glades)).IsFalse();
        _board.Read(HudPanelTable.Deals);
        AssertThat(_board.IsUnread(HudPanelTable.Deals)).IsFalse();

        _board.Update([Deadline("next auction", 40f)]);
        AssertThat(_board.IsUnread(HudPanelTable.Deals)).IsTrue();
        _board.Dismiss(_board.Lines[0]!);
        AssertThat(_board.IsUnread(HudPanelTable.Deals)).IsFalse();
    }

    private string Shown() => string.Join(' ', _board.Lines.Select(notice => notice?.Key ?? "-"));

    private static Notice Deadline(string key, float seconds) => new(key, HudPanelTable.Deals, key) { SecondsLeft = seconds, IsDeadline = true, CanAct = true };

    private static Notice FinalCall(float seconds) => Deadline("call", seconds) with { LoudSeconds = float.MaxValue };

    private static Notice Telling(string key, float? seconds) => new(key, HudPanelTable.Deals, key) { SecondsLeft = seconds };
}
