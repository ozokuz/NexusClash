using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "short-economy" two-process scenario: the Host picks Short Economy with a short match length and turns the Traders off, which the Guest sees in
/// Match setup. The Guest sells some Wood on the Market and reads the Host's books with a Scheme, the Host finds the Tell and exposes the Guest, and the Guest bids at the
/// first auction. The Host plays the time in between faster. Both see the result at the Closing Bell, and are back in Match setup with the same settings.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int ShortEconomySeconds = 345;
    private const float ShortEconomyHaste = 15f;
    private const int ShortEconomySale = 10;

    private static readonly DefinitionId _shortEconomy = new("short_economy");
    private static readonly DefinitionId _leakedBooks = new("leaked_books");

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

    private static bool IsExposed(MatchController match) =>
        match.LastView?.Market?.Ticker.OfType<SenderExposed>().Any(news => news.Side == SideId.Orange) == true;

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
        else if (_step == 1 && !TryStartFromMatchSetup() && RunningShortEconomy() is { } match)
        {
            // What the Back Market sells is random.
            match.Simulation!.GiveScheme(SideId.Orange, _leakedBooks);
            AdvanceStep(2);
        }
        else if (_step == 2 && RunningShortEconomy() is { LastView: { } view } read && view.Tells.FirstOrDefault(tell => tell.Scheme == _leakedBooks) is TellView tell)
        {
            if (tell.Sender != null)
            {
                Fail($"The Tell names {tell.Sender} before anybody looked into it.");
                return;
            }

            read.Submit(MatchOrder.ExposeScheme(SideId.Cyan, tell.Id));
            AdvanceStep(3);
        }
        else if (_step == 3 && RunningShortEconomy() is { } played)
        {
            // Quickly to the auction, and once the Guest leads it, to the Closing Bell.
            AuctionView? auction = played.LastView!.AuctionHouse?.Current;
            played.SimulationSpeed = !IsExposed(played) || (auction != null && auction.Leader != SideId.Orange) ? 1f : ShortEconomyHaste;
        }
        else if (_step == 3 && IsOnShortEconomyResult())
        {
            GD.Print("[LanLoopback:Host] Exposed the Guest, and the Closing Bell ended the match.");
            AdvanceStep(4);
        }
        else if (_step == 4 && _stepElapsed > 2f)
        {
            // The Guest has seen its own result screen by now.
            MatchFlowController.Find(this)?.BackToMatchSetup();
            AdvanceStep(5);
        }
        else if (_step == 5 && title is { IsMatchSetupOpen: true } && LanSession.From(this) is { Phase: LanSessionPhase.InMatchSetup, HasGuest: true })
        {
            if (!IsShortEconomyAsChosen(title.MatchSetup.Settings))
            {
                Fail($"Match setup came back with {title.MatchSetup.Settings}.");
                return;
            }

            AdvanceStep(6);
        }
        else if (_step == 6 && _stepElapsed > 2.5f)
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
            if (nav.Hud.Market.Picked != _wood)
            {
                // The Market has no panel yet in the first frames of a match.
                return;
            }

            nav.Hud.Market.Refresh();
            nav.Hud.Market.GoodPanel.Trade(-ShortEconomySale);
            AdvanceStep(3);
        }
        else if (_step == 3 && RunningShortEconomy() is { LastView: { } view } holder && view.SideOf(SideId.Orange) is { Books: { } now, Pocket: { } pocket }
            && now.Credits.Hundredths > _creditsBefore && pocket.Held.Contains(_leakedBooks))
        {
            GD.Print("[LanLoopback:Guest] Sold Wood, and plays a Scheme on the Host.");
            HumanPlayerInput input = ((NavSceneRoot)GetTree().CurrentScene).PlayerInput;
            input.AimScheme(_leakedBooks);
            if (!input.ConfirmSchemeOnSide(SideId.Cyan))
            {
                Fail($"The Guest could not use its Scheme on {holder.OwnerOf(SideId.Cyan)}.");
                return;
            }

            AdvanceStep(4);
        }
        else if (_step == 4 && RunningShortEconomy() is { } found && IsExposed(found))
        {
            GD.Print("[LanLoopback:Guest] Was exposed.");
            AdvanceStep(5);
        }
        else if (_step == 5 && RunningShortEconomy() is { } bidding && AuctionBar.BidIn(bidding) != null)
        {
            ((NavSceneRoot)GetTree().CurrentScene).Hud!.Deals.Refresh();
            ((NavSceneRoot)GetTree().CurrentScene).Hud!.Deals.AuctionBar.BidButton.InvokeClick();
            AdvanceStep(6);
        }
        else if (_step == 6 && RunningShortEconomy() is { } bid && bid.LastView!.AuctionHouse?.Current?.Leader == SideId.Orange)
        {
            GD.Print("[LanLoopback:Guest] Leads the first auction.");
            AdvanceStep(7);
        }
        else if (_step == 7 && IsOnShortEconomyResult())
        {
            GD.Print("[LanLoopback:Guest] Saw the result at the Closing Bell.");
            AdvanceStep(8);
        }
        else if (_step == 8 && isShown && LanSession.From(this)?.Phase == LanSessionPhase.InMatchSetup)
        {
            Pass("Guest saw the Host's settings, sold Wood, played a Scheme, was exposed, led an auction, played to the Closing Bell and followed the Host back to Match setup.");
        }
    }
}
