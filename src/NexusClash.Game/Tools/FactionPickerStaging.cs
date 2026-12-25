using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Tools;

/// <summary>
/// Stages Match setup with four Seats and all 42 Factions, the planned ones as stand-ins (see
/// <see cref="PlannedFactions"/>), for the parity screenshot set. The <c>_150</c> shots are captured
/// at 150% UI scale.
/// </summary>
internal static class FactionPickerStaging
{
    public const string PickerShot = "screen_faction_picker";
    public const string LargePickerShot = "screen_faction_picker_150";
    public const string SearchShot = "screen_faction_picker_search";
    public const string LargeSetupShot = "screen_match_setup_four_150";

    public static bool IsPickerShot(string shotId) => shotId is PickerShot or LargePickerShot or SearchShot or LargeSetupShot;

    /// <summary>The UI scale <paramref name="shotId"/> is captured at.</summary>
    public static float UiScaleOf(string shotId) => shotId is LargePickerShot or LargeSetupShot ? 1.5f : 1f;

    /// <summary>Opens Match setup in <paramref name="title"/>, and the picker for the Orange Seat unless the shot is of Match setup.</summary>
    public static void Stage(TitleScreenController title, string shotId)
    {
        // The panel keeps the list it opened with, so the match rules get theirs back at once.
        using IDisposable factions = PlannedFactions.Install();
        title.OpenMatchSetup();
        MatchSetupPanel setup = title.MatchSetup;
        setup.ChooseFormat(MatchFormat.FreeForAllFour);
        setup.ChooseSeat(SideId.Orange, SeatOccupant.Bot);
        setup.ChooseFaction(SideId.Orange, new DefinitionId("snaggletooths"));
        setup.ChooseFaction(SideId.Lime, new DefinitionId("the_quiet_signal"));
        setup.ChooseFaction(SideId.Magenta, ElaranStaging.Elarans);
        if (shotId == LargeSetupShot)
        {
            return;
        }

        setup.OpenFactionPicker(SideId.Orange);
        if (shotId == SearchShot)
        {
            LineEdit search = setup.FactionPicker.SearchField;
            search.Text = "build";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
        }
    }
}
