using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Hud;

/// <summary>The notices in the HUD: under the clock at the right edge, where everything else keeps clear of the room that they may take. A click opens the panel at the matter, whose button is marked until then, or goes to its place on the Map.</summary>
public sealed partial class ArenaHudController
{
    [Export] private NoticeList _notices = null!;

    private readonly HashSet<HudPanelDefinition> _unread = [];

    public NoticeList Notices => _notices;

    /// <summary>Where what stands at the right edge below the clock begins.</summary>
    private float BelowNotices => (_notices.Visible ? _notices : _matchTimer).GetGlobalRect().End.Y + PanelGap;

    private void ListenForNotices()
    {
        _notices.Picked += OpenMatter;
        _notices.Changed += MarkUnread;
        _panels.LayoutChanged += MarkUnread;
    }

    private void BindNotices(MatchController? match)
    {
        _notices.Bind(match, _effects.Lists);
        _unread.Clear();
    }

    /// <summary>A mode where nothing comes and goes keeps the room for other things. The research screen takes the whole window, so only what is urgent is over it.</summary>
    private void RefreshNotices()
    {
        _notices.Visible = HudPanelTable.All.Any(panel => !panel.IsQuiet && _panels[panel].IsAvailable);
        _notices.ShowUrgentOnly(_panels.IsAllHidden || _research.IsOpen);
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

        _panels.Close(HudPanelTable.Research);
        switch (notice.Target)
        {
            case NoticeTarget.Place place:
                LookAtBuilding(place.Position, place.Building);
                _notices.Board.Read(notice);
                MarkUnread();
                return;
            case NoticeTarget.Glade glade:
                _boundInput?.PickGlade(glade.Id);
                break;
            case NoticeTarget.Licence licence:
                _deals.AuctionBar.ShowPatent(licence.Patent);
                break;
            case NoticeTarget.Partner partner:
                _trade.Pick(partner.Side);
                break;
        }

        if (notice.Panel is HudPanelDefinition panel)
        {
            _panels.Open(panel);
        }

        if (notice.Panel == HudPanelTable.Events)
        {
            _eventCard.Unfold();
        }
    }
}
