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
/// nothing, or that somebody is robbing them right now, authored in theft_notice.tscn. A click takes the camera there. More of the same from the same one adds up while the
/// notice shows; anything else replaces it.
/// </summary>
public sealed partial class TheftNotice : Node
{
    public const float DurationSeconds = 8f;

    private const float Top = 106f;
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
            _match.RobberyStartedSeen -= ShowRobbery;
            _match.BatchSpoiledSeen -= ShowSpoiled;
            _match.EffectsCleared -= Hide;
        }

        _match = match;
        Hide();
        if (_match != null)
        {
            _match.GoodsStolenSeen += ShowTheft;
            _match.RobberyStartedSeen += ShowRobbery;
            _match.BatchSpoiledSeen += ShowSpoiled;
            _match.EffectsCleared += Hide;
        }
    }

    /// <summary>Keeps the notice below the HQ alert, which stands <paramref name="down"/> lower under a tall Stockpile bar and the placement hint.</summary>
    public void PlaceUnderAlert(float down) => _button.OffsetTop = Top + down;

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

    private void ShowTheft(GoodsStolen theft) => Show(new Loss(theft.Side, theft.Position, theft.From, theft.Good, theft.Amount, LossKind.Stolen));

    /// <summary>Says it before anything is gone; what they take then stands there instead, and stays there when the next ones come for more.</summary>
    private void ShowRobbery(RobberyStarted robbery)
    {
        if (IsVisible && _shown is { Kind: LossKind.Stolen } last && last.From == robbery.Target)
        {
            _remainingSeconds = DurationSeconds;
            return;
        }

        Show(new Loss(robbery.Side, robbery.Position, robbery.Target, default, 0, LossKind.Underway));
    }

    private void ShowSpoiled(BatchSpoiled batch) => Show(new Loss(batch.Side, batch.Position, batch.Building, batch.Good, batch.Amount, LossKind.Spoiled));

    private void Show(Loss loss)
    {
        // A Spectator hears of every loss, but none is theirs.
        if (_match?.Controls(loss.Side) != true)
        {
            return;
        }

        if (!IsVisible || (loss.Kind == LossKind.Underway && _shown?.From != loss.From))
        {
            NexusClashAudio.PlayCue(this, AudioCue.Alert);
        }
        else if (_shown is { } last && last.From == loss.From && last.Good == loss.Good && last.Kind == loss.Kind)
        {
            loss = loss with { Amount = last.Amount + loss.Amount };
        }

        _shown = loss;
        _remainingSeconds = DurationSeconds;
        string robbed = _match.TryGetBuilding(loss.From, out Building? building) ? building.DisplayName
            : _match.TryGetUnit(loss.From, out Unit? unit) ? unit.DisplayName
            : _match.LastView?.TryGetCart(loss.From, out _) == true ? "Cart"
            : "Stockpile";
        string goods = loss.Kind == LossKind.Underway ? string.Empty : $"{loss.Amount} {_match.Config.Goods.GetDisplayName(loss.Good)}";
        _button.Text = loss.Kind switch
        {
            LossKind.Underway => $"Your {robbed} is being robbed",
            LossKind.Spoiled => $"Counterfeit: {goods} from your {robbed} came to nothing",
            _ => $"{goods} stolen from your {robbed}",
        };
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
    private readonly record struct Loss(SideId Side, System.Numerics.Vector3 Position, EntityId From, DefinitionId Good, int Amount, LossKind Kind);

    private enum LossKind
    {
        Stolen,
        Spoiled,
        Underway,
    }
}
