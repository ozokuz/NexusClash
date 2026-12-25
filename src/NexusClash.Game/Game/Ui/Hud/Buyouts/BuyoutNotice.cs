using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Buyouts;

/// <summary>
/// Tells everybody of a Final Call that starts, stops or runs out, when Shares that somebody holds get cheaper and when the Closing Bell is near. Authored in
/// buyout_notice.tscn: a line for each piece of news, the newest last, and only the newest about any one Side. It turns red while a Final Call on the player is one of them.
/// </summary>
public sealed partial class BuyoutNotice : Node
{
    public const float DurationSeconds = 10f;

    private const int MaxLines = 3;
    private const float LineHeight = 21f;

    [Export] private UiPanel _panel = null!;
    [Export] private Label _label = null!;

    private readonly List<Line> _lines = [];
    private MatchController? _match;
    private BuyoutsView? _before;
    private long _tickBefore;
    private float _top;

    private sealed record Line(string Text, bool IsUrgent, SideId? About)
    {
        public float SecondsLeft { get; set; } = DurationSeconds;
    }

    public UiPanel Panel => _panel;
    public bool IsVisible => _panel.Visible;
    public string Text => _label.Text;

    public override void _Ready() => _top = _panel.OffsetTop;

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.BuyoutNews -= Tell;
            _match.ViewUpdated -= Follow;
            _match.EffectsCleared -= Clear;
        }

        _match = match;
        _before = null;
        Clear();
        if (_match != null)
        {
            _match.BuyoutNews += Tell;
            _match.ViewUpdated += Follow;
            _match.EffectsCleared += Clear;
        }
    }

    /// <summary>Keeps the notice below the alerts, which stand <paramref name="down"/> lower under a tall Stockpile bar, and no higher than <paramref name="least"/>.</summary>
    public void PlaceUnderAlerts(float down, float least) => _panel.OffsetTop = _panel.OffsetBottom = Mathf.Max(_top + down, least);

    public override void _Process(double delta)
    {
        if (!IsVisible)
        {
            return;
        }

        foreach (Line line in _lines)
        {
            line.SecondsLeft -= (float)delta;
        }

        if (_lines.RemoveAll(line => line.SecondsLeft <= 0f) > 0)
        {
            Draw();
        }
    }

    private void Tell(TickEvent news)
    {
        SideId? reader = _match!.ControlledSeat;
        switch (news)
        {
            case FinalCallStarted call:
                bool isMe = call.Side == reader;
                Add($"Final Call: {BuyoutText.Offer(call.Buyer, call.Side, reader)} in {BuyoutText.Clock(call.EndsAt - call.Tick)}{(isMe ? ". Take a Share from it to stop it" : string.Empty)}", isMe, call.Side, AudioCue.Bell);
                break;
            case FinalCallStopped stopped:
                Add($"The Final Call on {(stopped.Side == reader ? "you" : SideNames.Of(stopped.Side))} stopped", false, stopped.Side);
                break;
            case SideBoughtOut bought:
                Add($"{(bought.Buyer == reader ? "You" : SideNames.Of(bought.Buyer))} bought {SideNames.Of(bought.Side)}. It is a Branch now", false, bought.Side, AudioCue.Buyout);
                break;
        }
    }

    /// <summary>What no event tells, because it only follows from the time.</summary>
    private void Follow(MatchView view)
    {
        (BuyoutsView? before, long tickBefore) = (_before, _tickBefore);
        (_before, _tickBefore) = (view.Buyouts, view.Tick);
        if (view.Buyouts is not BuyoutsView now || before == null || view.Tick < tickBefore || _match!.EffectsSuppressed)
        {
            return;
        }

        if (now.HeldPricePerMille < before.HeldPricePerMille)
        {
            Add(now.HeldPricePerMille == 1000
                ? "A Share that somebody holds costs no more than an open one now"
                : $"A Share that somebody holds costs only {now.HeldPricePerMille / 1000f:0.##}× the open price now", false, null);
        }

        long notice = NoticeTicksOf(_match);
        if (tickBefore < now.ClosingBellTick - notice && view.Tick >= now.ClosingBellTick - notice)
        {
            Add($"The Closing Bell rings in {BuyoutText.Clock(now.ClosingBellTick - view.Tick)}. The highest Worth wins", false, null, AudioCue.Bell);
        }
    }

    /// <summary>How long before the Closing Bell everybody hears of it.</summary>
    public static long NoticeTicksOf(MatchController match) =>
        (long)(match.Definitions?.ModeOrDefault(match.Config.Mode).Economy?.Buyouts?.BellNoticeSeconds ?? 0) * TickRate.TicksPerSecond;

    private void Add(string text, bool isUrgent, SideId? about, AudioCue cue = AudioCue.Alert)
    {
        NexusClashAudio.PlayCue(this, cue);
        _lines.RemoveAll(line => about != null && line.About == about);
        _lines.Add(new Line(text, isUrgent, about));
        if (_lines.Count > MaxLines)
        {
            _lines.RemoveAt(0);
        }

        Draw();
    }

    private void Clear()
    {
        _lines.Clear();
        Draw();
    }

    private void Draw()
    {
        UiKit.SetText(_label, string.Join("\n", _lines.Select(line => line.Text)));
        _panel.ThemeTypeVariation = _lines.Any(line => line.IsUrgent) ? "AlertPanel" : "NoticePanel";
        _panel.CustomMinimumSize = new Vector2(0f, 15f + (LineHeight * _lines.Count));
        _panel.Visible = _lines.Count > 0;
    }
}
