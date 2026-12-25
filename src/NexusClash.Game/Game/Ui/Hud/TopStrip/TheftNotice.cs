using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// Tells the player what was stolen from their Stockpile and at which building or Unit, or which building made a batch that was worth
/// nothing, authored in theft_notice.tscn. A click takes the camera there. More of the same from the same one adds up while the
/// notice shows; anything else replaces it.
/// </summary>
public sealed partial class TheftNotice : Node
{
    public const float DurationSeconds = 8f;

    private const float Top = 106f;
    private const float PlacementHintHeight = 42f;
    private const float SidePadding = 18f;

    [Export] private UiButton _button = null!;

    private MatchController? _match;
    private Loss? _shown;
    private float _remainingSeconds;

    public UiButton Button => _button;
    public bool IsVisible => _button.Visible;

    public override void _Ready() => _button.Pressed += GoToTheft;

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.GoodsStolenSeen -= ShowTheft;
            _match.BatchSpoiledSeen -= ShowSpoiled;
            _match.EffectsCleared -= Hide;
        }

        _match = match;
        Hide();
        if (_match != null)
        {
            _match.GoodsStolenSeen += ShowTheft;
            _match.BatchSpoiledSeen += ShowSpoiled;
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

    private void ShowTheft(GoodsStolen theft) => Show(new Loss(theft.Side, theft.Position, theft.From, theft.Good, theft.Amount, IsSpoiled: false));

    private void ShowSpoiled(BatchSpoiled batch) => Show(new Loss(batch.Side, batch.Position, batch.Building, batch.Good, batch.Amount, IsSpoiled: true));

    private void Show(Loss loss)
    {
        // A Spectator hears of every loss, but none is theirs.
        if (_match == null || loss.Side != _match.ControlledSide)
        {
            return;
        }

        if (!IsVisible)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Alert);
        }
        else if (_shown is { } last && last.From == loss.From && last.Good == loss.Good && last.IsSpoiled == loss.IsSpoiled)
        {
            loss = loss with { Amount = last.Amount + loss.Amount };
        }

        _shown = loss;
        _remainingSeconds = DurationSeconds;
        string robbed = _match.TryGetBuilding(loss.From, out Building? building) ? building.DisplayName
            : _match.TryGetUnit(loss.From, out Unit? unit) ? unit.DisplayName
            : "Stockpile";
        string goods = $"{loss.Amount} {_match.Config.Goods.GetDisplayName(loss.Good)}";
        _button.Text = loss.IsSpoiled ? $"Counterfeit: {goods} from your {robbed} came to nothing" : $"{goods} stolen from your {robbed}";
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
        if (_shown is { } loss && GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(loss.Position.ToGodot());
        }
    }

    /// <summary>Goods the player lost or never got, and the building or Unit they were at.</summary>
    private readonly record struct Loss(SideId Side, System.Numerics.Vector3 Position, EntityId From, DefinitionId Good, int Amount, bool IsSpoiled);
}
