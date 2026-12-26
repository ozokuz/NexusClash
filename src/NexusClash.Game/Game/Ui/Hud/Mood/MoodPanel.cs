using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Mood;

/// <summary>
/// How the player's people feel and why, authored in mood_panel.tscn: the step with what it does, and a line for all that moves it. A click on the word in the Stockpile bar opens and
/// closes it. In a Walkout it opens by itself, with what people ask for and the buttons to have that brought or not.
/// </summary>
public sealed partial class MoodPanel : PanelContainer
{
    [Export] private Label _title = null!;
    [Export] private Label _effect = null!;
    [Export] private Label _causes = null!;
    [Export] private Label _habits = null!;
    [Export] private Control _wishRow = null!;
    [Export] private Label _wish = null!;
    [Export] private UiButton _answerButton = null!;

    private MatchController? _match;
    private SideId? _side;
    private bool _wasWalkout;
    private bool _isOpen;
    private bool _hasRoom = true;

    /// <summary>False where something else needs the place: in a Walkout it then says only what people ask for.</summary>
    public bool HasRoom
    {
        get => _hasRoom;
        set
        {
            if (_hasRoom != value)
            {
                _hasRoom = value;
                Refresh();
            }
        }
    }

    public string Title => _title.Text;
    public string CausesText => _causes.Text;
    public string WishText => _wishRow.Visible ? _wish.Text : string.Empty;
    public UiButton AnswerButton => _answerButton;

    private MoodView? Mood => _side is SideId side && _match != null && IsInstanceValid(_match) ? _match.LastView?.SideOf(side)?.Mood : null;

    public override void _Ready() => UiKit.AddTooltip(_answerButton, () => Mood?.Wish is not WishView wish || _match == null ? new TooltipContent()
        : wish.IsPromised ? new TooltipContent { Title = "Don't bring it", Body = "What was brought goes back into your stores. The people stay where they are until their time is up." }
        : new TooltipContent
        {
            Title = "Bring it",
            Body = "Haulers bring it to your HQ like a Bill. Once it is all there, everybody goes back to what they did, and grumbles. If it isn't there in time they leave, "
                + "and each of them joins a rival with happier people and a free bed, if there is one.",
        });

    /// <summary>Follows the mood of <paramref name="side"/>; nobody's for a Spectator.</summary>
    public void Bind(MatchController? match, SideId? side)
    {
        (_match, _side, _wasWalkout, _isOpen) = (match, side, false, false);
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    public void Toggle()
    {
        _isOpen = !_isOpen;
        Refresh();
    }

    /// <summary>Shows what the last view says.</summary>
    public void Refresh()
    {
        MoodView? mood = Mood;
        _isOpen |= mood?.Wish != null && !_wasWalkout;
        _wasWalkout = mood?.Wish != null;
        bool isShown = _isOpen && mood != null && _match!.LastView?.Weather is not { Phase: not Simulation.Weather.WeatherPhase.Calm };
        UiKit.SetActive(this, isShown);
        if (!isShown || _match!.Config.MoodOf(_side!.Value) is not MoodDefinition rules)
        {
            return;
        }

        MoodStepDefinition step = rules.Steps[(int)mood!.Step];
        UiKit.SetText(_title, step.DisplayName);
        SetStyle(_title, StyleOf(mood.Step));
        UiKit.SetText(_effect, step.Describe());
        UiKit.SetText(_causes, MoodText.Causes(mood, _match.Config, _side.Value));
        string habits = MoodText.Habits(mood, _match.Config, rules.ToRecord());
        bool isShort = !_hasRoom && mood.Wish != null;
        UiKit.SetActive(_effect, !isShort);
        UiKit.SetActive(_causes, !isShort);
        UiKit.SetActive(_habits, habits.Length > 0 && !isShort);
        UiKit.SetText(_habits, habits);
        UiKit.SetActive(_wishRow, mood.Wish != null);
        if (mood.Wish is WishView wish)
        {
            UiKit.SetText(_wish, MoodText.Wish(wish, _match.Config) + (wish.IsPromised ? $"\nHaulers bring it: {wish.Brought}/{wish.Amount}" : string.Empty));
            UiKit.SetActive(_answerButton, wish.Good != null);
            _answerButton.Text = wish.IsPromised ? "Don't bring it" : "Bring it";
            _answerButton.ThemeTypeVariation = wish.IsPromised ? UiStyles.HudSmallButton : UiStyles.HudSmallAmberButton;
        }
    }

    /// <summary>How a step reads: good at the best, amber and bad below what is normal.</summary>
    public static UiTextStyle StyleOf(MoodStep step) => step switch
    {
        MoodStep.Best => UiTextStyle.SmallBoldGood,
        MoodStep.Normal => UiTextStyle.SmallBold,
        MoodStep.Low => UiTextStyle.SmallBoldAmber,
        _ => UiTextStyle.SmallBoldBad,
    };

    internal static void SetStyle(Label label, UiTextStyle style)
    {
        if (label.ThemeTypeVariation != style.Variation)
        {
            label.ThemeTypeVariation = style.Variation;
        }
    }

    /// <summary>Connected in mood_panel.tscn.</summary>
    public void OnAnswerPressed()
    {
        if (_side is SideId side && Mood?.Wish is WishView wish)
        {
            HudOrders.Give(this, _match, MatchOrder.AnswerWish(side, !wish.IsPromised));
        }
    }

    /// <summary>Connected in mood_panel.tscn.</summary>
    public void OnClosePressed() => Toggle();
}
