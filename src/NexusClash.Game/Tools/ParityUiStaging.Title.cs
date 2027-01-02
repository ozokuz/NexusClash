using Godot;
using NexusClash.Simulation;
using NexusClash.Match;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Tools;

/// <summary>The title screen, Match setup and Field Guide shots.</summary>
public static partial class ParityUiStaging
{
    /// <summary>Match setup with a mode that has settings of its own, at its fullest: four Seats.</summary>
    public const string EconomySetupShot = "screen_match_setup_economy";

    /// <summary>What one chooses of the Map events, over that.</summary>
    public const string EventsSetupShot = "screen_match_setup_events";

    /// <summary>A world without a picture yet, on its card.</summary>
    public const string WorldSetupShot = "screen_match_setup_world";

    /// <summary>The page of a world that has its own, with its id behind this.</summary>
    public const string WorldPageShot = "screen_field_guide_world_";

    private const string FixedHostAddress = "192.168.1.10:7777";
    private const string FixedMapSeed = "12345";

    private static Node StageTitle(Node parent, string shotId)
    {
        var titleRoot = TitleSceneRoot.Instantiate();
        parent.AddChild(titleRoot);
        TitleScreenController title = titleRoot.TitleController;

        switch (shotId)
        {
            case "screen_lan_host":
                title.OpenMatchSetup();
                title.MatchSetup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
                PinHostAddressText(title);
                PinMapSeed(title);
                break;
            case "screen_match_setup_four":
                title.OpenMatchSetup();
                title.MatchSetup.ChooseFormat(MatchFormat.FreeForAllFour);
                title.MatchSetup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
                title.MatchSetup.ChooseFaction(SideId.Orange, ElaranStaging.Elarans);
                title.MatchSetup.ChooseFaction(SideId.Magenta, ElaranStaging.Elarans);
                PinHostAddressText(title);
                PinMapSeed(title);
                break;
            case EconomySetupShot:
            case EventsSetupShot:
                title.OpenMatchSetup();
                title.MatchSetup.ModeRow.Pick(System.Linq.Enumerable.ToList(MatchConfig.OfferedModes).FindIndex(mode => mode.OwnSettings != null));
                title.MatchSetup.ChooseFormat(MatchFormat.FreeForAllFour);
                PinMapSeed(title);
                if (shotId == EventsSetupShot)
                {
                    title.MatchSetup.EconomyRows.EventsRow.Button.EmitSignal(BaseButton.SignalName.Pressed);
                }

                break;
            case FactionPickerStaging.PickerShot:
            case FactionPickerStaging.LargePickerShot:
            case FactionPickerStaging.SearchShot:
            case FactionPickerStaging.LargeSetupShot:
                FactionPickerStaging.Stage(title, shotId);
                PinMapSeed(title);
                break;
            case MineralPlanetStaging.SetupShot:
            case MineralPlanetStaging.LongSetupShot:
            case MineralPlanetStaging.LongEventsShot:
                MineralPlanetStaging.OpenSetup(title, shotId);
                PinMapSeed(title);
                break;
            case LongFrostStaging.SetupShot:
                title.OpenMatchSetup();
                title.MatchSetup.EnvironmentRow.Pick(System.Linq.Enumerable.ToList(MatchConfig.AvailableEnvironments).FindIndex(world => world.Water != null));
                PinMapSeed(title);
                break;
            case WorldSetupShot:
                title.OpenMatchSetup();
                title.MatchSetup.EnvironmentRow.Pick(System.Linq.Enumerable.ToList(MatchConfig.AvailableEnvironments).FindIndex(world => world.Picture == null));
                PinMapSeed(title);
                break;
            case string when shotId.StartsWith(WorldPageShot):
                OpenFieldGuideAt(title, System.Linq.Enumerable.First(MatchConfig.AvailableEnvironments, world => shotId == WorldPageShot + world.Id).GuidePage!.Title);
                break;
            case "screen_lan_join":
                title.OpenJoinMatch();
                break;
            case "screen_settings":
                title.OpenSettings();
                break;
            case "screen_controls":
                title.OpenControls();
                break;
            case "screen_field_guide":
                title.OpenFieldGuide();
                break;
            case "screen_field_guide_worlds":
                OpenFieldGuideAt(title, "Match modes");
                break;
            case "screen_field_guide_animals":
                OpenFieldGuideAt(title, "Long Combined: animals");
                break;
            case "screen_field_guide_special_places":
                OpenFieldGuideAt(title, "Long Combined: places");
                break;
            case "screen_field_guide_longer_modes":
                OpenFieldGuideAt(title, "What the longer modes");
                break;
            case "screen_field_guide_short_economy":
                OpenFieldGuideAt(title, "Short Economy");
                break;
            case "screen_field_guide_glades":
                OpenFieldGuideAt(title, "Glades");
                break;
            case "screen_field_guide_glade_signs":
                OpenFieldGuideAt(title, "Glade signs: two");
                break;
            case "screen_field_guide_odd_signs":
                OpenFieldGuideAt(title, "Glade signs: something");
                break;
            case "screen_field_guide_map_events":
                OpenFieldGuideAt(title, "Map events");
                break;
            case "screen_field_guide_what_can_come":
                OpenFieldGuideAt(title, "Map events: what");
                break;
            case "screen_field_guide_neighbours":
                OpenFieldGuideAt(title, "Long Combined: who");
                break;
            case "screen_field_guide_schemes":
                OpenFieldGuideAt(title, "Schemes and Tells");
                break;
            case "screen_field_guide_auctions":
                OpenFieldGuideAt(title, "Auctions, Patents");
                break;
            case "screen_field_guide_weather":
                OpenFieldGuideAt(title, "Long Combined: the weather");
                break;
            case "screen_field_guide_snow":
                OpenFieldGuideAt(title, "Long Combined: a world of snow");
                break;
            case "screen_field_guide_heroes":
                OpenFieldGuideAt(title, "Heroes");
                break;
            case "screen_field_guide_snaggletooths":
                OpenFieldGuideAt(title, "The Snaggletooths");
                break;
            case "screen_field_guide_gorrakai":
                OpenFieldGuideAt(title, "The Gorrakai");
                break;
            case "screen_field_guide_cinderhoard":
                OpenFieldGuideAt(title, "The Cinderhoard");
                break;
            case "screen_field_guide_blackquill":
                OpenFieldGuideAt(title, "The Blackquill");
                break;
            case "screen_field_guide_combhold":
                OpenFieldGuideAt(title, "The Combhold");
                break;
        }

        return titleRoot;
    }

    /// <summary>Opens the Field Guide at the page whose title starts with <paramref name="start"/>.</summary>
    private static void OpenFieldGuideAt(TitleScreenController title, string start)
    {
        title.OpenFieldGuide();
        FieldGuide guide = FieldGuide.Find(title)!;
        while (!guide.PageTitleLabel.Text.StartsWith(start) && guide.PageIndex < guide.PageCount - 1)
        {
            guide.NextButton.InvokeClick();
        }
    }

    // LAN Match setup shows this machine's LAN address; pin a sample one so the baseline is stable.
    private static void PinHostAddressText(TitleScreenController title)
    {
        if (title?.MatchSetup == null)
        {
            return;
        }

        UiKit.SetText(title.MatchSetup.HostAddressLabel, FixedHostAddress);
    }

    // Match setup draws a fresh Map seed each visit; type a fixed one so the Map preview is stable.
    private static void PinMapSeed(TitleScreenController title)
    {
        LineEdit seed = title.MatchSetup.SeedField.SeedEdit;
        seed.Text = FixedMapSeed;
        seed.EmitSignal(LineEdit.SignalName.TextChanged, FixedMapSeed);
    }
}
