using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.IdleFinder;

/// <summary>Beside the Idle counts: how many of the local Side lie wounded with nobody on the way to them. A click sends Idle Workers; hidden while nobody lies there.</summary>
public sealed partial class WoundedButton : Node
{
    [Export] private UiButton _button = null!;
    [Export] private Label _count = null!;

    private MatchController? _match;

    public UiButton Button => _button;

    public string CountText => _count.Text;

    public override void _Ready()
    {
        _button.Visible = false;

        // The button is this node's parent, and takes no other child while it adds its own.
        Callable.From(AddTooltip).CallDeferred();
    }

    private void AddTooltip() =>
        UiKit.AddTooltip(_button, () => new TooltipContent
        {
            Title = "Wounded",
            Body = $"{Line()} Click to send Workers who are Idle, one to each. You can also select Workers and right-click one of the wounded.",
        });

    public void ShowFor(MatchController match)
    {
        _match = match;
        int all = Count(match, onlyAlone: false);
        UiKit.SetActive(_button, all > 0);
        int alone = Count(match, onlyAlone: true);
        UiKit.SetText(_count, alone.ToString());
        _button.Interactable = alone > 0;
    }

    /// <summary>Connected to the button's pressed signal in its scene.</summary>
    public void OnPressed() => HudOrders.Give(this, _match, MatchOrder.FetchWounded(_match!.LocalSide, [], EntityId.None));

    private static int Count(MatchController match, bool onlyAlone) =>
        match.LastView?.Wounded.Count(wounded => wounded.Side == match.LocalSide && !(onlyAlone && wounded.IsFetched)) ?? 0;

    private string Line()
    {
        WoundedView[] alone = [.. (_match?.LastView?.Wounded ?? []).Where(wounded => wounded.Side == _match!.LocalSide && !wounded.IsFetched)];
        return alone.Length == 0 ? "Somebody is on the way to each of them."
            : $"{alone.Length} {(alone.Length == 1 ? "lies" : "lie")} where they fell, the first for {alone.Min(wounded => wounded.SecondsLeft)} s more.";
    }
}
