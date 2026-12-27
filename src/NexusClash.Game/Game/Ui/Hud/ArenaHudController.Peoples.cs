using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Peoples;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Neutral peoples in the HUD: the button and the panel, and what is heard of them.</summary>
public sealed partial class ArenaHudController
{
    [Export] private PeoplesPanel _peoples = null!;
    [Export] private UiButton _peoplesButton = null!;

    private MatchController? _peoplesOf;

    public PeoplesPanel Peoples => _peoples;
    public UiButton PeoplesButton => _peoplesButton;

    private void MakeRoomForPeoples()
    {
        _peoplesButton.Pressed += OnPeoplesPressed;
        _eventsButton.Pressed += CloseSecondPanel;
        _peoples.LookAsked += LookAt;
        UiKit.AddTooltip(_peoplesButton, new TooltipContent
        {
            Title = "Peoples",
            Body = "Who else lives here, what they want, and what they think of every Side.",
        });
    }

    private void BindPeoples(MatchController? match)
    {
        if (_peoplesOf != null && IsInstanceValid(_peoplesOf))
        {
            _peoplesOf.NeutralNews -= HearPeople;
            _peoplesOf.RenownNews -= HearRenown;
        }

        _peoplesOf = match;
        _peoples.Bind(match, _boundInput);
        if (match != null)
        {
            match.NeutralNews += HearPeople;
            match.RenownNews += HearRenown;
        }
    }

    private void RefreshPeoples() => UiKit.SetActive(_peoplesButton, _peoples.HasPeoples);

    /// <summary>It lies where the deck of the Map events does, so one of them is open at a time.</summary>
    private void OnPeoplesPressed()
    {
        if (_eventDeck.IsOpen)
        {
            _eventDeck.Visible = false;
        }

        _peoples.Toggle();
    }

    private void CloseSecondPanel() => _peoples.Visible = false;

    private void HearPeople(PeopleTurned news)
    {
        string text = PeopleText.News(news, _peoplesOf!.ControlledSeat == null ? null : _peoplesOf.LocalSide);
        if (text.Length == 0)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, news.News switch
        {
            PeopleNews.RiverBack => AudioCue.StormBreaks,
            PeopleNews.Attacked or PeopleNews.Grudge or PeopleNews.EnvoyThrownOut or PeopleNews.GateShut => AudioCue.RivalTier,
            _ => AudioCue.Neighbours,
        });
        ShowNotice(text);
        _minimapView.Ping(news.Position.ToGodot());
    }

    private void HearRenown(RenownStretch stretch)
    {
        NexusClashAudio.PlayCue(this, stretch.Cycles > 0 ? AudioCue.RivalTier : AudioCue.Forecast);
        ShowNotice(PeopleText.Renown(stretch, _peoplesOf!.ControlledSeat == null ? null : _peoplesOf.LocalSide));
    }
}
