using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// Tells the player what was stolen from their Stockpile and at which building or Unit, authored in theft_notice.tscn. A click takes the
/// camera there. More of the same Good from the same one adds up while the notice shows; any other theft replaces it.
/// </summary>
public sealed partial class TheftNotice : Node
{
    public const float DurationSeconds = 8f;

    private const float Top = 106f;
    private const float PlacementHintHeight = 42f;
    private const float SidePadding = 18f;

    [Export] private UiButton _button = null!;

    private MatchController? _match;
    private GoodsStolen? _shown;
    private float _remainingSeconds;

    public UiButton Button => _button;
    public bool IsVisible => _button.Visible;

    public override void _Ready() => _button.Pressed += GoToTheft;

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.GoodsStolenSeen -= Show;
            _match.EffectsCleared -= Hide;
        }

        _match = match;
        Hide();
        if (_match != null)
        {
            _match.GoodsStolenSeen += Show;
            _match.EffectsCleared += Hide;
        }
    }

    /// <summary>Keeps the notice below the HQ alert, which makes room for the placement hint and stands <paramref name="down"/> lower under a tall Stockpile bar.</summary>
    public void PlaceUnderAlert(float down, bool isPlacing) => _button.OffsetTop = Top + down + (isPlacing ? PlacementHintHeight : 0f);

    public override void _Process(double delta)
    {
        if (!IsVisible)
        {
            return;
        }

        _remainingSeconds -= (float)delta;
        if (_remainingSeconds <= 0f)
        {
            Hide();
        }
    }

    private void Show(GoodsStolen theft)
    {
        // A Spectator hears of every theft, but none is theirs.
        if (_match == null || theft.Side != _match.ControlledSide)
        {
            return;
        }

        if (!IsVisible)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Alert);
        }
        else if (_shown is { } last && last.From == theft.From && last.Good == theft.Good)
        {
            theft = theft with { Amount = last.Amount + theft.Amount };
        }

        _shown = theft;
        _remainingSeconds = DurationSeconds;
        string robbed = _match.TryGetBuilding(theft.From, out Building? building) ? building.DisplayName
            : _match.TryGetUnit(theft.From, out Unit? unit) ? unit.DisplayName
            : "Stockpile";
        _button.Text = $"{theft.Amount} {_match.Config.Goods.GetDisplayName(theft.Good)} stolen from your {robbed}";
        float half = (_button.Label.GetMinimumSize().X * 0.5f) + SidePadding;
        _button.OffsetLeft = -half;
        _button.OffsetRight = half;
        _button.Visible = true;
    }

    private void Hide()
    {
        _shown = null;
        _button.Visible = false;
    }

    private void GoToTheft()
    {
        if (_shown is { } theft && GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(theft.Position.ToGodot());
        }
    }
}
