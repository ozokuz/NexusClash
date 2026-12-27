using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.World.MapEvents;

/// <summary>The table of the Tender with its clerk: whoever has the job brings the Goods here.</summary>
public sealed partial class TenderProp : MapEventProp
{
    private LowestOfferView? _shown;
    private bool _isOurs;

    public override string Note => _shown?.Side is not SideId side ? string.Empty
        : $"{SideNames.Of(side)} {(_shown.IsDelivering ? "does it" : "asks")} for {CreditsText.Whole(_shown.Price)}";

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        _shown = mapEvent.Contest as LowestOfferView;
        _isOurs = _shown is { IsDelivering: true, Side: SideId side } && match.TeamOf(side) == match.TeamOf(match.LocalSide);
    }

    /// <summary>What is missing most.</summary>
    public override EventWork? WorkAt(Vector3 point) => !_isOurs || _shown == null || _shown.Wants.All(want => want.Brought >= want.Amount) ? null
        : new BringWork(_shown.Wants.MaxBy(want => want.Amount - want.Brought).Good);
}
