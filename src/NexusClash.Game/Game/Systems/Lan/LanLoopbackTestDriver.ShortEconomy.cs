using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "short-economy" two-process scenario: the Host picks Short Economy with a short match length and turns the Traders off, which the Guest sees in
/// Match setup. The Guest sells some Wood on the Market and both play until the Closing Bell, see the result, and are back in Match setup with the same settings.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int ShortEconomySeconds = 12;
    private const int ShortEconomySale = 10;

    private static readonly DefinitionId _shortEconomy = new("short_economy");

    private long _creditsBefore;

    private static bool IsShortEconomyAsChosen(MatchSettings settings) =>
        settings.Mode == _shortEconomy && settings.Economy == new EconomySettings { LengthSeconds = ShortEconomySeconds, HasTraders = false };

    private bool IsOnShortEconomyResult() =>
        MatchFlowController.Find(this) is { CurrentScreen: MatchFlowScreen.Victory or MatchFlowScreen.Defeat }
        && LanSession.From(this)?.Phase == LanSessionPhase.OnResultScreen;

    /// <summary>The match both play, once it runs; fails when it isn't the one that was chosen.</summary>
    private MatchController? RunningShortEconomy()
    {
        if ((GetTree()?.CurrentScene as NavSceneRoot)?.Arena?.MatchController is not { IsInitialized: true, LastView: { } view } match
            || LanSession.From(this) is not { IsGameplayReady: true })
        {
            return null;
        }

        if (view.Buyouts?.ClosingBellTick != ShortEconomySeconds * TickRate.TicksPerSecond || view.Market is not { Landings.Count: 0 })
        {
            Fail($"The match rings its bell at tick {view.Buyouts?.ClosingBellTick} with {view.Market?.Landings.Count} landings.");
            return null;
        }

        return match;
    }

    private void TickShortEconomyHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0 && title != null)
        {
            title.EnsureTitleUi();
            OpenLanMatchSetup(title, PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, _shortEconomy) with { Economy = new EconomySettings { LengthSeconds = ShortEconomySeconds } });
            title.MatchSetup.EconomyRows.TradersRow.Toggle.InvokeClick();
            AdvanceStep(1);
        }
        else if (_step == 1 && !TryStartFromMatchSetup() && RunningShortEconomy() != null)
        {
            AdvanceStep(2);
        }
        else if (_step == 2 && IsOnShortEconomyResult())
        {
            GD.Print("[LanLoopback:Host] The Closing Bell ended the match.");
            AdvanceStep(3);
        }
        else if (_step == 3 && _stepElapsed > 2f)
        {
            // The Guest has seen its own result screen by now.
            MatchFlowController.Find(this)?.BackToMatchSetup();
            AdvanceStep(4);
        }
        else if (_step == 4 && title is { IsMatchSetupOpen: true } && LanSession.From(this) is { Phase: LanSessionPhase.InMatchSetup, HasGuest: true })
        {
            if (!IsShortEconomyAsChosen(title.MatchSetup.Settings))
            {
                Fail($"Match setup came back with {title.MatchSetup.Settings}.");
                return;
            }

            AdvanceStep(5);
        }
        else if (_step == 5 && _stepElapsed > 2.5f)
        {
            Pass("Host played Short Economy to the Closing Bell and is back in Match setup with its settings.");
        }
    }

    private void TickShortEconomyGuest()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        bool isShown = title is { IsMatchSetupOpen: true, MatchSetup: { IsGuestView: true } setup } && IsShortEconomyAsChosen(setup.Settings)
            && setup.EconomyRows.LengthRow.IsVisibleInTree() && setup.EconomyRows.TradersRow is { IsOn: false } && setup.EconomyRows.TradersRow.IsVisibleInTree();
        if (_step == 0)
        {
            JoinHostFromTitle();
        }
        else if (_step == 1 && isShown)
        {
            GD.Print("[LanLoopback:Guest] Match setup shows the Host's settings of Short Economy.");
            AdvanceStep(2);
        }
        else if (_step == 2 && RunningShortEconomy() is { } match && match.LastView?.SideOf(SideId.Orange) is SideView { Books: { } books })
        {
            _creditsBefore = books.Credits.Hundredths;
            var nav = (NavSceneRoot)GetTree().CurrentScene;
            nav.Hud!.Market.Pick(_wood);
            nav.Hud.Market.Refresh();
            nav.Hud.Market.GoodPanel.Trade(-ShortEconomySale);
            AdvanceStep(3);
        }
        else if (_step == 3 && IsOnShortEconomyResult())
        {
            if (MatchController.FindFor(this)?.LastView?.SideOf(SideId.Orange)?.Books is not { } after || after.Credits.Hundredths <= _creditsBefore)
            {
                Fail("The Guest's sale brought it no Credits.");
                return;
            }

            GD.Print("[LanLoopback:Guest] Sold Wood, and saw the result at the Closing Bell.");
            AdvanceStep(4);
        }
        else if (_step == 4 && isShown && LanSession.From(this)?.Phase == LanSessionPhase.InMatchSetup)
        {
            Pass("Guest saw the Host's settings, sold Wood, played to the Closing Bell and followed the Host back to Match setup.");
        }
    }
}
