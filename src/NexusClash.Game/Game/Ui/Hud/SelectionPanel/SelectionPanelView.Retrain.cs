using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.Systems.Production;
using NexusClash.Ui.Hud.FactoryPanel;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// Retraining in the selection panel: a button for each job the selected Units can take, which the
/// player picks before right-clicking a building, and who is inside a selected building.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private GridContainer _retrainGrid = null!;
    [Export] private PackedScene _retrainButtonScene = null!;

    private readonly List<UnitQueueButton> _retrainButtons = [];
    private List<RetrainOffer> _retrainOffers = [];

    /// <summary>Raised when the player clicks a job's button.</summary>
    public event Action<DefinitionId>? RetrainJobPicked;

    /// <summary>The job the player has picked for the selected Units, whose button is lit.</summary>
    public DefinitionId? PickedRetrainJob { get; set; }

    /// <summary>The buttons shown now, one for each job on offer.</summary>
    public IReadOnlyList<UnitQueueButton> RetrainButtons => _retrainGrid.Visible ? _retrainButtons : [];

    /// <summary>Shows what the local player's selected Units can Retrain for; nothing for a building or a read-only Spectator.</summary>
    private void RefreshRetrainButtons(IReadOnlyList<UnitView>? views)
    {
        List<RetrainOffer> offered = views != null && _side != null && _match is { LastView: MatchView view, Definitions: MatchDefinitions definitions }
            ? RetrainJobs.OfferedTo(views.Where(unit => unit.Side == _side.Side), _side.Side, view, definitions)
            : [];
        UiKit.SetActive(_retrainGrid, offered.Count > 0);
        _retrainOffers = offered;
        if (offered.Count == 0)
        {
            return;
        }

        if (!offered.Select(offer => offer.Change.To).SequenceEqual(_retrainButtons.Select(button => button.Type)))
        {
            MakeRetrainButtons(offered);
        }

        for (int i = 0; i < offered.Count; i++)
        {
            _retrainButtons[i].ShowCost(offered[i].Cost, StockpileAmounts(), _match?.Config?.Goods);
            _retrainButtons[i].Button.ThemeTypeVariation = offered[i].Change.To == PickedRetrainJob ? UiStyles.ToggleOnButton : UiStyles.UnitButton;
        }

        if (PickedRetrainJob is DefinitionId picked)
        {
            UiKit.SetActive(_detailsText, true);
            UiKit.SetText(_detailsText, $"Right-click a building to Retrain as {NameOf(picked)}");
        }
    }

    private void MakeRetrainButtons(List<RetrainOffer> offered)
    {
        foreach (UnitQueueButton old in _retrainButtons)
        {
            _retrainGrid.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _retrainButtons.Clear();
        foreach (RetrainRecord change in offered.Select(offer => offer.Change))
        {
            if ((_match?.Config?.Units ?? UnitCatalog.Default).Find(change.To) is not UnitDefinition unit)
            {
                continue;
            }

            UiButton button = _retrainButtonScene.Instantiate<UiButton>();
            button.Name = $"RetrainBtn_{change.To}";
            _retrainGrid.AddChild(button);
            UnitQueueButton job = button.GetNode<UnitQueueButton>("%QueueLogic");
            job.Bind(unit, [], () => RetrainTooltip(change, unit));
            job.Picked += OnRetrainJobPicked;
            _retrainButtons.Add(job);
        }
    }

    /// <summary>The tooltip of the button for <paramref name="job"/>, as it reads now; null when it isn't on offer.</summary>
    public TooltipContent? RetrainTooltip(DefinitionId job) => _retrainButtons.Find(button => button.Type == job)?.Tooltip();

    private TooltipContent RetrainTooltip(RetrainRecord change, UnitDefinition unit)
    {
        // The price goes down and up again as the Hero comes and goes.
        RetrainOffer offer = _retrainOffers.Find(each => each.Change.To == change.To) is { Change: not null } current ? current : new RetrainOffer(change, 0f);
        return new TooltipContent
        {
            Title = $"Retrain as {unit.DisplayName}",
            Body = $"Then right-click a building that trains it. Takes {change.Seconds:0.#} s.{(unit.HalfPlaces < UnitRecord.WholePlace ? $" {UnitPlaces.HalfNote}" : string.Empty)}{(offer.Discount > 0f ? $"\n{offer.Discount * 100f:0}% less, rounded up, in a building near your Hero." : string.Empty)}",
            Cost = offer.Cost,
            Goods = _match?.Config?.Goods,
            Available = StockpileAmounts(),
            CostEffect = _match?.DescribePurchase(offer.Cost, _selectedViews.Count(selected => selected.Side == _side?.Side && RetrainJobs.CanTake(selected, change))),
        };
    }

    private void OnRetrainJobPicked(string job)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        RetrainJobPicked?.Invoke(new DefinitionId(job));
        RefreshNow();
    }

    /// <summary>Who is inside a building and what they do there: "Inside 2/4", then a line for each Unit; null for a building nobody enters, and for one with a crew or only places for a Storm, which have their own section.</summary>
    private string? InteriorText(InteriorView? interior)
    {
        if (interior is null or { CrewSpeed: not null } or { Places: 0 })
        {
            return null;
        }

        StringBuilder text = new($"Inside {interior.Units.Count(unit => unit is { IsSheltering: false, HurtSeconds: null })}/{interior.Places}");
        if (interior.IsClosed)
        {
            text.Append($"\n{ClosedText()}");
        }

        foreach (InsideUnitView unit in interior.Units.Where(unit => unit is { IsSheltering: false, HurtSeconds: null }))
        {
            text.Append($"\n{NameOf(unit.Definition)}");
            if (unit.Job is DefinitionId job)
            {
                text.Append($" → {NameOf(job)}  {Mathf.RoundToInt(unit.Progress * 100f)}% ({unit.RemainingSeconds:0.0}s left)");
            }
        }

        return text.ToString();
    }

    private string ClosedText() => $"Evacuated: nobody goes in until above {(_match?.Definitions?.Rules.ReopenAboveHpShare ?? 0f) * 100f:0}% HP";

    private string NameOf(DefinitionId id) => MatchConfig.DisplayNameOf(id, _match?.Config);
}
