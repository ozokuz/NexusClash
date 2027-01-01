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
using NexusClash.Simulation.Units;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>
/// Tells the player what was stolen from their Stockpile and at which building or Unit, or which building made a batch that was worth
/// nothing, that somebody is robbing them right now, which Robot goes flat, which site no way leads to any more, or that a Watchtower sees enemies come, authored in theft_notice.tscn. A click takes the camera there.
/// More of the same from the same one adds up while the notice shows; anything else replaces it, but no Robot anything else, and no warning a theft.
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

    private bool EnemiesComeFirst => IsVisible && _shown is { IsOwnTrouble: false };

    public override void _Ready() => _button.Pressed += GoToTheft;

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.GoodsStolenSeen -= ShowTheft;
            _match.RobberyStartedSeen -= ShowRobbery;
            _match.BatchSpoiledSeen -= ShowSpoiled;
            _match.BatteryNews -= ShowBattery;
            _match.SiteWayLostSeen -= ShowWayLost;
            _match.EnemySightedSeen -= ShowSighting;
            _match.EffectsCleared -= Hide;
        }

        _match = match;
        Hide();
        if (_match != null)
        {
            _match.GoodsStolenSeen += ShowTheft;
            _match.RobberyStartedSeen += ShowRobbery;
            _match.BatchSpoiledSeen += ShowSpoiled;
            _match.BatteryNews += ShowBattery;
            _match.SiteWayLostSeen += ShowWayLost;
            _match.EnemySightedSeen += ShowSighting;
            _match.EffectsCleared += Hide;
        }
    }

    /// <summary>Keeps the notice below the HQ alert, which stands <paramref name="down"/> lower under the placement hint.</summary>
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

    /// <summary>A Robot can wait, and has a sign over it: it never takes the place of a theft.</summary>
    private void ShowBattery(TickEvent news)
    {
        if (EnemiesComeFirst)
        {
            return;
        }

        switch (news)
        {
            case BatteryLow low:
                Show(new Loss(low.Side, low.Position, low.Unit, default, 1, LossKind.LowBattery) { Trouble = low.Trouble });
                break;
            case RobotFlat flat:
                Show(new Loss(flat.Side, flat.Position, flat.Unit, default, 1, LossKind.Flat));
                break;
            // Whoever is in danger has a notice under the clock as long as that goes on.
            case AirLow { Trouble: AirTrouble.JobTooFar } low:
                Show(new Loss(low.Side, low.Position, low.Unit, default, 1, LossKind.LowAir));
                break;
            case NetworkBurnedOut burned:
                Show(new Loss(burned.Side, burned.Position, burned.Building, default, 1, LossKind.BurnedOut));
                break;
        }
    }

    private void ShowWayLost(SiteWayLost lost)
    {
        if (!EnemiesComeFirst)
        {
            Show(new Loss(lost.Side, lost.Position, lost.Site, default, 1, LossKind.WayLost));
        }
    }

    /// <summary>Those who are at it already count for more than those who come.</summary>
    private void ShowSighting(EnemySighted sighted)
    {
        if (!IsVisible || _shown is { Kind: LossKind.Sighted } or { IsOwnTrouble: true })
        {
            Show(new Loss(sighted.Side, sighted.Position, sighted.Watchtower, default, sighted.Count, LossKind.Sighted));
        }
    }

    private void Show(Loss loss)
    {
        // A Spectator hears of every loss, but none is theirs.
        if (_match?.Controls(loss.Side) != true)
        {
            return;
        }

        if (!IsVisible || (loss.Kind is LossKind.Underway or LossKind.Sighted && _shown?.From != loss.From))
        {
            NexusClashAudio.PlayCue(this, AudioCue.Alert);
        }
        else if (_shown is { } last && last.Kind == loss.Kind && last.Trouble == loss.Trouble && last.Good == loss.Good && (last.From == loss.From || loss.IsOwnTrouble))
        {
            loss = loss with { Amount = last.Amount + loss.Amount };
        }

        _shown = loss;
        _remainingSeconds = DurationSeconds;
        string robbed = _match.TryGetBuilding(loss.From, out Building? building) ? building.DisplayName
            : _match.TryGetUnit(loss.From, out Unit? unit) ? unit.DisplayName
            : _match.LastView?.TryGetCart(loss.From, out _) == true ? "Cart"
            : "Stockpile";
        string goods = loss.Kind is LossKind.Underway or LossKind.Sighted || loss.IsOwnTrouble ? string.Empty : $"{loss.Amount} {_match.Config.Goods.GetDisplayName(loss.Good)}";
        _button.Text = loss.Kind switch
        {
            LossKind.Underway => $"Your {robbed} is being robbed",
            LossKind.Sighted => $"Your {robbed} sees {(loss.Amount == 1 ? "an enemy" : $"{loss.Amount} enemies")} coming",
            LossKind.LowBattery when loss.Amount > 1 => $"{loss.Amount} of your Robots go flat: {BatteryText.Why(loss.Trouble)}",
            LossKind.LowBattery => $"Your {robbed} goes flat: {BatteryText.Why(loss.Trouble)}",
            LossKind.Flat when loss.Amount > 1 => $"{loss.Amount} of your Robots are flat: others can give them some charge",
            LossKind.Flat => $"Your {robbed} is flat: another can give it some charge",
            LossKind.LowAir => loss.Amount > 1 ? $"{loss.Amount} of your people: {AirText.Why(AirTrouble.JobTooFar)}" : $"Your {robbed}: {AirText.Why(AirTrouble.JobTooFar)}",
            LossKind.BurnedOut => $"The {_match.Config.PlayedEnvironment.Storm?.SurgeName} burned out your {robbed}: switch your power off until it is over",
            LossKind.WayLost => $"No way leads to your {robbed} any more: the Workers have stopped",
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

    /// <summary>Goods the player lost or never got and the building or Unit they were at, the Robot that is of no use, or the enemies a Watchtower saw.</summary>
    private readonly record struct Loss(SideId Side, System.Numerics.Vector3 Position, EntityId From, DefinitionId Good, int Amount, LossKind Kind)
    {
        public ChargeTrouble Trouble { get; init; }

        /// <summary>True for news of the player's own people, network or sites, which never takes the place of what enemies do.</summary>
        public bool IsOwnTrouble => Kind is LossKind.LowBattery or LossKind.Flat or LossKind.LowAir or LossKind.BurnedOut or LossKind.WayLost;
    }

    private enum LossKind
    {
        Stolen,
        Spoiled,
        Underway,
        LowBattery,
        Flat,
        LowAir,
        BurnedOut,
        WayLost,
        Sighted,
    }
}
