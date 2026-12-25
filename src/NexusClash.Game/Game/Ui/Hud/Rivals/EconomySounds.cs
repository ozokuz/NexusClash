using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>What a player hears of the Market's news without having done it: that somebody bought a Share of their Side or took one from it, and the Closing Bell itself.</summary>
public sealed partial class EconomySounds : Node
{
    private MatchController? _match;
    private MatchView? _before;

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Follow;
            _match.EffectsCleared -= Forget;
        }

        _match = match;
        Forget();
        if (match != null)
        {
            match.ViewUpdated += Follow;
            match.EffectsCleared += Forget;
        }
    }

    private void Follow(MatchView view)
    {
        MatchView? before = _before;
        _before = view;
        if (before == null || view.Tick < before.Tick || _match!.EffectsSuppressed)
        {
            return;
        }

        if (_match.ControlledSeat is SideId player && view.Market?.Ticker.Any(entry => IsTakenFrom(player, entry) && before.Market?.Ticker.Contains(entry) == false) == true)
        {
            NexusClashAudio.PlayCue(this, AudioCue.ShareBought);
        }

        if (view.Buyouts?.ClosingBellTick is long bell && before.Tick < bell && view.Tick >= bell)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Bell);
        }
    }

    private static bool IsTakenFrom(SideId player, TickerEntry news) =>
        news is ShareTraded { IsPurchase: true } trade && trade.Side != player && (trade.Of == player || trade.From == player);

    private void Forget() => _before = null;
}
