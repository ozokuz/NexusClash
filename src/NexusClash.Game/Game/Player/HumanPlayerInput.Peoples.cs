using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Peoples.Wishes;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Neutral peoples from the local player: a right-click on a settlement has the selected Workers bring what is wanted there. Fighters alone attack it, as they would anything that isn't theirs.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>What a right-click on <paramref name="building"/> does when it is the settlement of a people; empty for any other.</summary>
    private string PeopleHintFor(Building? building)
    {
        if (ActiveMatch is not { HasMatchEnded: false } match || PeopleIn(building, match) is not PeopleView people)
        {
            return string.Empty;
        }

        return WorkFor(people, match) is BringWork work ? $"Right-click to have the Workers {NameOf(work, match)}"
            : SelectedWorkers(match).Count == 0 ? $"Right-click to attack {MatchConfig.GetPeopleDisplayName(people.People)}. Every people will hear of it" : string.Empty;
    }

    /// <summary>Takes a right-click on a settlement as an Order for the selected Workers. Nobody attacks a people by accident while some are selected.</summary>
    private bool TryRightClickPeople(Building building)
    {
        if (ActiveMatch is not MatchController match || PeopleIn(building, match) is not PeopleView people || SelectedWorkers(match).Count == 0)
        {
            return false;
        }

        if (WorkFor(people, match) is BringWork work)
        {
            DoAtEvent(work);
        }

        return true;
    }

    private static PeopleView? PeopleIn(Building? building, MatchController match) => building == null ? null : match.LastView?.Peoples.FirstOrDefault(people => people.Building == building.Id);

    /// <summary>To bring one of the Goods they want: one that the Side has, if there is any. Null without a Worker, or for a people that wants none.</summary>
    private BringWork? WorkFor(PeopleView people, MatchController match)
    {
        if (SelectedWorkers(match).Count == 0 || MatchConfig.FindPeople(people.People)?.Wishes.OfType<BringGoodsDefinition>().FirstOrDefault() is not BringGoodsDefinition wish)
        {
            return null;
        }

        GoodAmounts? stock = match.LastView?.SideOf(LocalSide)?.Goods;
        DefinitionId[] goods = [.. wish.AnyOf.Select(good => new DefinitionId(good))];
        return new BringWork(goods.FirstOrDefault(good => stock is GoodAmounts held && held[good] > 0, goods[0]), people.Id);
    }

    /// <summary>The selected Worker nearest to <paramref name="people"/> takes them <paramref name="gift"/> and stays there as an envoy.</summary>
    public void SendEnvoy(PeopleView people, GoodAmount gift)
    {
        if (ActiveMatch is not MatchController match || match.LastView?.Events is not MapEventsView events)
        {
            return;
        }

        Vector3 there = events.Grounds[people.Ground].Position.ToGodot();
        if (SelectedWorkers(match).MinBy(unit => unit.GlobalPosition.DistanceSquaredTo(there)) is not Unit worker)
        {
            match.ReportRefusal("Select the Worker to send first");
            return;
        }

        OrderForEvent(MatchOrder.SendEnvoy(LocalSide, worker.Id, people.Id, gift.Good, gift.Amount));
    }

    /// <summary>The envoy at <paramref name="people"/> asks for a favour.</summary>
    /// <param name="against">Whom a gate shall be shut to.</param>
    public void AskFavour(PeopleView people, FavourKind kind, SideId? against = null) => OrderForEvent(MatchOrder.AskFavour(LocalSide, people.Id, kind, against));
}
