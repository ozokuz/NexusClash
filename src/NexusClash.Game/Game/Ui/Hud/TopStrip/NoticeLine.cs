using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The one-line notice for refused orders and Combat unit notes, authored in notice_line.tscn.
/// Repeats refresh the timer instead of stacking; a different message replaces it.
/// </summary>
public sealed partial class NoticeLine : Node
{
    public const string ScenePath = "res://Game/Ui/Hud/TopStrip/notice_line.tscn";
    public const float DurationSeconds = 2f;
    public const float MaxWidth = 640f;

    [Export] private UiPanel _panel = null!;
    [Export] private Label _label = null!;

    /// <summary>How far above the bottom edge the notice is meant to sit (clear of the build bar).</summary>
    [Export] private float _bottomOffset = 142f;

    private float _remainingSeconds;
    private int _repeatCount;
    private ulong _lastTicksUsec;

    public UiPanel Panel => _panel;
    public Label Label => _label;
    public string Message => _label.Text;
    public bool IsVisible => GodotObject.IsInstanceValid(_panel) && _panel.Visible;
    public float RemainingSeconds => IsVisible ? _remainingSeconds : 0f;
    public int RepeatCount => IsVisible ? _repeatCount : 0;
    public float BottomOffset => _bottomOffset;

    /// <summary>How much higher than usual the notice sits, for something above the Build bar.</summary>
    public float Lift { get; set; }

    /// <summary>Adds the authored notice line (notice_line.tscn), hidden.</summary>
    public static NoticeLine Create(Node parent, string name = "NoticeLine")
    {
        UiPanel panel = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<UiPanel>();
        panel.Name = name;
        parent.AddChild(panel);
        return panel.GetNode<NoticeLine>("%NoticeLineLogic");
    }

    public override void _Ready()
    {
        _lastTicksUsec = Time.GetTicksUsec();
    }

    public void Show(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        if (IsVisible && _label.Text == message)
        {
            _repeatCount++;
        }
        else
        {
            _label.Text = message;
            _repeatCount = 0;
        }

        _remainingSeconds = DurationSeconds;
        if (!_panel.Visible)
        {
            _panel.Visible = true;
        }
        _panel.RefitToContent();
        Place();
    }

    /// <summary>Puts the notice at the bottom centre, wherever its new size leaves it.</summary>
    private void Place()
    {
        Vector2 room = _panel.GetParentAreaSize();
        Vector2 size = _panel.CustomMinimumSize;
        _panel.Position = new Vector2(Mathf.Round((room.X - size.X) * 0.5f), room.Y - _bottomOffset - Lift - size.Y);
    }

    public void Hide()
    {
        _remainingSeconds = 0f;
        _repeatCount = 0;
        if (_panel.Visible)
        {
            _panel.Visible = false;
        }
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = _lastTicksUsec > 0 ? (float)((now - _lastTicksUsec) / 1_000_000.0) : (float)delta;
        _lastTicksUsec = now;
        Tick(Mathf.Clamp(unscaledDt, 0f, 0.25f));
    }

    public void Tick(float unscaledDeltaTime)
    {
        if (!IsVisible)
        {
            return;
        }

        _remainingSeconds -= unscaledDeltaTime;
        if (_remainingSeconds <= 0f)
        {
            Hide();
        }
    }
}
