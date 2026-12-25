using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Info card's Crank button for one of the player's own buildings that has one, authored in
/// crank_bar.tscn: it turns the Crank on and off, and says how long the building lasts meanwhile.
/// </summary>
public sealed partial class CrankBar : HBoxContainer
{
    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _button = null!;

    private BuildingView? _building;
    private CrankRecord? _crank;
    private MatchController? _match;

    public bool IsShown => Visible;
    public UiButton Button => _button;

    /// <summary>"Explodes in 33 s"; empty while the Crank is off, or a Hero keeps it from wearing the building down.</summary>
    public string StatusText => _statusLabel.Visible ? _statusLabel.Text : string.Empty;
    private bool IsCranked => _building?.Conditions.HasFlag(BuildingConditionFlags.Cranked) ?? false;

    public override void _Ready() => UiKit.AddTooltip(_button, Tooltip);

    /// <summary>Shows the button for <paramref name="building"/> when it can be Cranked and the player <paramref name="controls"/> it, or else hides it.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (!controls || match?.Definitions?.GetBuilding(building.Definition).Crank is not CrankRecord crank)
        {
            Clear();
            return;
        }

        _building = building;
        _crank = crank;
        _match = match;
        UiKit.SetActive(this, true);
        _button.Text = IsCranked ? "Stop Cranking" : "Crank";
        _button.ThemeTypeVariation = IsCranked ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        float lossPerSecond = building.MaxHp * crank.HpShareLostPerSecond;
        UiKit.SetActive(_statusLabel, IsCranked && !building.Conditions.HasFlag(BuildingConditionFlags.Kicked) && lossPerSecond > 0f);
        if (_statusLabel.Visible)
        {
            UiKit.SetText(_statusLabel, $"Explodes in {Mathf.CeilToInt((building.Hp ?? 0) / lossPerSecond)} s");
        }
    }

    /// <summary>Hides the button and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _crank = null;
        _match = null;
        UiKit.SetActive(this, false);
    }

    public TooltipContent Tooltip() => new()
    {
        Title = IsCranked ? "Stop Cranking" : "Crank",
        Body = _crank == null ? string.Empty
            : $"Works {_crank.WorkFactor:0.#}× as fast, but doesn't heal and loses {_crank.HpShareLostPerSecond * 100f:0.#}% of its HP a second. "
                + $"At 0 HP it explodes: {_crank.BlastDamage} damage to everything within {_crank.BlastRadius:0.#} m, yours too.",
    };

    /// <summary>Connected to the button in crank_bar.tscn.</summary>
    public void OnCrankPressed()
    {
        if (_building is not BuildingView building || _match is not MatchController match
            || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(
            MatchOrder.SetCranked(building.Side, building.Id, !IsCranked),
            outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
    }
}
