using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// The one-line notice for refused orders and Combat robot notes, authored in notice_line.tscn.
/// Repeats refresh the timer instead of stacking; a different message replaces it.
/// </summary>
public sealed partial class NoticeLine : Node
{
    public const string ScenePath = "res://Game/Ui/Hud/TopStrip/notice_line.tscn";
    public const float DurationSeconds = 2f;
    public const float MaxWidth = 640f;

    [Export] private UiPanel panel = null!;
    [Export] private Label label = null!;

    /// <summary>How far above the bottom edge the notice is meant to sit (clear of the build bar).</summary>
    [Export] private float bottomOffset = 142f;

    private float remainingSeconds;
    private int repeatCount;
    private ulong lastTicksUsec;

    public UiPanel Panel => panel;
    public Label Label => label;
    public string Message => label.Text;
    public bool IsVisible => GodotObject.IsInstanceValid(panel) && panel.Visible;
    public float RemainingSeconds => IsVisible ? remainingSeconds : 0f;
    public int RepeatCount => IsVisible ? repeatCount : 0;
    public float BottomOffset => bottomOffset;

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
        lastTicksUsec = Time.GetTicksUsec();
    }

    public void Show(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        if (IsVisible && label.Text == message)
        {
            repeatCount++;
        }
        else
        {
            label.Text = message;
            repeatCount = 0;
        }

        remainingSeconds = DurationSeconds;
        if (!panel.Visible)
        {
            panel.Visible = true;
        }
        panel.RefitToContent();
    }

    public void Hide()
    {
        remainingSeconds = 0f;
        repeatCount = 0;
        if (panel.Visible)
        {
            panel.Visible = false;
        }
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        float unscaledDt = lastTicksUsec > 0 ? (float)((now - lastTicksUsec) / 1_000_000.0) : (float)delta;
        lastTicksUsec = now;
        Tick(Mathf.Clamp(unscaledDt, 0f, 0.25f));
    }

    public void Tick(float unscaledDeltaTime)
    {
        if (!IsVisible)
        {
            return;
        }

        remainingSeconds -= unscaledDeltaTime;
        if (remainingSeconds <= 0f)
        {
            Hide();
        }
    }
}
