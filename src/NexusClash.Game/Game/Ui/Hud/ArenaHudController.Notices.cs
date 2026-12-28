using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud;

/// <summary>The notices in the HUD: under the clock at the right edge, where everything else keeps clear of the room that they may take. A click opens the panel at the matter, whose button is marked until then.</summary>
public sealed partial class ArenaHudController
{
    [Export] private NoticeList _notices = null!;

    /// <summary>The panels that no notice belongs to.</summary>
    private static readonly HudPanelDefinition[] _withoutNotices = [HudPanelTable.Market, HudPanelTable.SmallMarket, HudPanelTable.WatchedSide];

    private readonly HashSet<HudPanelDefinition> _unread = [];

    /// <summary>Where the notices stand below the clock.</summary>
    private float _noticesTop;

    public NoticeList Notices => _notices;

    /// <summary>Where what stands at the right edge below the clock begins.</summary>
    private float BelowNotices => (_notices.Visible ? _notices : _matchTimer).GetGlobalRect().End.Y + PanelGap;

    private void MakeRoomForNotices()
    {
        _notices.Picked += OpenMatter;
        _notices.Changed += MarkUnread;
        _panels.LayoutChanged += MarkUnread;
        _noticesTop = _notices.OffsetTop;
        _stockpileBar.Panel.ItemRectChanged += PlaceNotices;
        _stockpileBar.Panel.VisibilityChanged += PlaceNotices;
        PlaceNotices();
    }

    /// <summary>Under the clock, or below the Stockpile bar where its many Goods in Long Combined reach as far as the lines.</summary>
    private void PlaceNotices()
    {
        float height = _notices.Size.Y;
        float left = _notices.GetGlobalRect().Position.X;
        Control bar = _stockpileBar.Panel;
        _notices.OffsetTop = bar.Visible && bar.GetGlobalRect().End.X + PanelGap > left ? Mathf.Max(_noticesTop, bar.GetGlobalRect().End.Y + PanelGap) : _noticesTop;
        _notices.OffsetBottom = _notices.OffsetTop + height;
    }

    private void BindNotices(MatchController? match)
    {
        _notices.Bind(match, _effects.Lists);
        _unread.Clear();
    }

    /// <summary>A mode where nothing comes and goes keeps the room for other things. The research screen takes the whole window, so only what is urgent is over it.</summary>
    private void RefreshNotices()
    {
        _notices.Visible = HudPanelTable.All.Except(_withoutNotices).Any(panel => _panels[panel].IsAvailable) || _trade.Offers != null;
        _notices.ShowUrgentOnly(_panels.IsAllHidden || _research.Visible);
    }

    /// <summary>Marks the button of a panel once something in it is new, and takes the mark away once nothing is, whichever way it was read.</summary>
    private void MarkUnread()
    {
        foreach (HudPanelDefinition definition in HudPanelTable.All)
        {
            if (_panels.IsOpen(definition))
            {
                _notices.Board.Read(definition);
            }

            bool isUnread = _notices.Board.IsUnread(definition);
            if (isUnread ? _unread.Add(definition) : _unread.Remove(definition))
            {
                _panels[definition].WantsAttention = isUnread;
            }
        }
    }

    private void OpenMatter(Notice notice)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (_panels.IsAllHidden)
        {
            _panels.SetAllHidden(false);
        }

        if (!notice.Glade.IsNone)
        {
            _boundInput?.PickGlade(notice.Glade);
        }

        if (notice.Patent is { } patent)
        {
            _deals.AuctionBar.ShowPatent(patent);
        }

        if (notice.Panel is HudPanelDefinition panel)
        {
            _panels.Open(panel);
        }
        else if (notice.Partner is { } partner)
        {
            _trade.OpenFor(partner);
        }

        if (notice.Panel == HudPanelTable.Events)
        {
            _eventCard.Unfold();
        }
    }
}
