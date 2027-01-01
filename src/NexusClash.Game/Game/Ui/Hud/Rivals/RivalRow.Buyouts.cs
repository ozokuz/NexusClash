using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Rivals;

/// <summary>
/// What buyouts add to a Side's row: the Final Call on it, with a button that takes a Share from its buyer, the Branches it has and since when, and in the player's own row which of
/// their Sides they give Orders for.
/// </summary>
public sealed partial class RivalRow
{
    [Export] private Control _call = null!;
    [Export] private Label _callText = null!;
    [Export] private UiButton _takeShare = null!;
    [Export] private Control _branchesSpace = null!;
    [Export] private Label _branches = null!;
    [Export] private Control _playAs = null!;
    [Export] private Container _playAsList = null!;
    [Export] private PackedScene _playAsScene = null!;

    private readonly List<UiButton> _playAsButtons = [];
    private SideId? _buyer;

    /// <summary>The player wants to take a Share from this buyer to stop the Final Call.</summary>
    public event Action<SideId?>? TakeShareAsked;

    /// <summary>The player wants to give Orders for this Side.</summary>
    public event Action<SideId>? PlayAsAsked;

    public string CallText => _call.Visible ? _callText.Text : string.Empty;
    public UiButton TakeShareButton => _takeShare;
    public string BranchesText => _branchesSpace.Visible ? _branches.Text : string.Empty;

    /// <summary>A button for each Side the player gives Orders for, in Seat order; none while that is only their own.</summary>
    public IReadOnlyList<UiButton> PlayAsButtons => _playAs.Visible ? _playAsButtons : [];

    /// <summary>Shows how <paramref name="side"/> stands in <paramref name="view"/>. In the player's own row <paramref name="playing"/> is the Side they give Orders for now.</summary>
    public void ShowBuyouts(SideView side, MatchView view, SideId? player, SideId? playing)
    {
        FinalCall? call = view.Buyouts?.FinalCallOn(side.Side);
        _buyer = call?.Buyer;
        UiKit.SetActive(_call, call != null);
        if (call is FinalCall running)
        {
            UiKit.SetText(_callText, $"{BuyoutText.Clock(running.EndsAt - view.Tick)}  {BuyoutText.Offer(running.Buyer, side.Side, player)}{(SchemesText.SharesClosedFor(view, side.Side) > 0 ? " (stands still)" : string.Empty)}");
            UiKit.SetActive(_takeShare, player is SideId taker && view.SideOf(taker)?.Team != view.SideOf(running.Buyer)?.Team);
        }

        string branches = string.Join(", ", view.Sides.Where(each => each.Owner == side.Side)
            .Select(each => $"{SideNames.Of(each.Side)} since {BuyoutText.TimeOf(BuyoutText.OwnedSince(view.Buyouts!.Done, each.Side))}"));
        UiKit.SetActive(_branchesSpace, branches.Length > 0);
        UiKit.SetText(_branches, $"Owns {branches}");
        ShowPlayAs(playing != null && view.Controlled.Count > 1 ? view.Controlled : [], playing);
    }

    private void ShowPlayAs(IReadOnlyList<SideId> sides, SideId? playing)
    {
        UiKit.SetActive(_playAs, sides.Count > 0);
        if (!_playAsButtons.Select(button => button.Text).SequenceEqual(sides.Select(SideNames.Of)))
        {
            foreach (UiButton button in _playAsButtons)
            {
                _playAsList.RemoveChild(button);
                button.QueueFree();
            }

            _playAsButtons.Clear();
            foreach (SideId side in sides)
            {
                UiButton button = _playAsScene.Instantiate<UiButton>();
                _playAsList.AddChild(button);
                button.Text = SideNames.Of(side);
                button.Pressed += () => PlayAsAsked?.Invoke(side);
                UiKit.AddTooltip(button, () => PlayAsTooltip(side));
                _playAsButtons.Add(button);
            }
        }

        for (int i = 0; i < _playAsButtons.Count; i++)
        {
            _playAsButtons[i].ThemeTypeVariation = sides[i] == playing ? UiStyles.ChoiceSelectedButton : UiStyles.SegmentButton;
        }
    }

    private void ReadyBuyouts()
    {
        _takeShare.Pressed += () => TakeShareAsked?.Invoke(_buyer);
        UiKit.AddTooltip(_takeShare, TakeShareTooltip);
    }

    private TooltipContent TakeShareTooltip()
    {
        TooltipContent share = _shares.TooltipOf(_buyer);
        return new TooltipContent
        {
            Title = "Stop the Final Call",
            Body = $"The buyer needs its Shares until the clock runs out. {share.Body}",
            Warning = share.Warning,
        };
    }

    private static TooltipContent PlayAsTooltip(SideId side) => new()
    {
        Title = $"Give Orders for {SideNames.Of(side)}",
        Body = "The Stockpile above, the Market and the selection are this Side's then. A click on something of another Side of yours does the same.",
    };
}
