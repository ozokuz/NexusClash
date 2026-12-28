using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.World;

namespace NexusClash.Ui.Hud;

/// <summary>Buyouts in the HUD: the news for everybody, the clocks over the HQs, and the HUD of the Side the player gives Orders for now.</summary>
public sealed partial class ArenaHudController
{
    [Export] private BuyoutNotice _buyoutNotice = null!;
    [Export] private FinalCallClocks _finalCallClocks = null!;

    private MatchController? _buyoutsOf;

    public BuyoutNotice BuyoutNotice => _buyoutNotice;
    public FinalCallClocks FinalCallClocks => _finalCallClocks;

    private void BindBuyouts(MatchController? match)
    {
        if (_buyoutsOf != null && IsInstanceValid(_buyoutsOf))
        {
            _buyoutsOf.LocalSideChanged -= FollowLocalSide;
            _buyoutsOf.BuyoutNews -= OpenTheSides;
        }

        _buyoutsOf = match;
        _buyoutNotice.Bind(match);
        _finalCallClocks.Bind(match);
        if (match != null)
        {
            match.LocalSideChanged += FollowLocalSide;
            match.BuyoutNews += OpenTheSides;
        }
    }

    /// <summary>The one thing that opens a panel by itself: the player loses the Side unless they stop a Final Call on it in time, and that is done in the panel of the Sides.</summary>
    private void OpenTheSides(TickEvent news)
    {
        if (news is FinalCallStarted call && _buyoutsOf is { IsSpectating: false, EffectsSuppressed: false } match && match.Controls(call.Side))
        {
            _panels.Open(HudPanelTable.Rivals);
        }
    }

    /// <summary>Shows the Stockpile and the rest of the Side the player gives Orders for now. A Branch builds nothing, so it has no Build bar.</summary>
    private void FollowLocalSide()
    {
        if (_boundMatch is not MatchController match || match.IsSpectating)
        {
            return;
        }

        SideId side = match.LocalSide;
        _placementController?.CancelPlacement();
        _selectionManager?.Clear();
        BindSideState(match.GetSide(side));
        _buildBar.Panel.Visible = match.OwnerOf(side) == side;
        _rivals.Refresh();
    }
}
