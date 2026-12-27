using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// How a Bot gets on with neutral peoples. It picks the few whose flag brings it most Renown for what their wishes cost, and fulfils those in every Weather cycle: all of them or none, as a people counts only that. It goes by the
/// kinds of their wishes and never by who they are, and by what everybody can read about who is liked how much.
/// </summary>
internal sealed class PeopleDirector(MatchRandom random)
{
    private readonly Delays<(EntityId People, int Cycle)> _delays = new(random);

    /// <summary>Those it courts now, best first.</summary>
    private readonly List<EntityId> _courted = [];
    private readonly List<EntityId> _crowd = [];
    private int _cycle = -1;

    /// <summary>At how many places in its town a show couldn't settle, as somebody there wouldn't make way.</summary>
    private int _fullPlaces;

    /// <summary>How long a crowd has to be there longer than a show, as not all of it comes at once, in seconds.</summary>
    private const int CrowdSpare = 15;

    /// <summary>Lets the crowd of a show go once that is over.</summary>
    public void Watch(FieldDesk desk)
    {
        if (_crowd.Count == 0)
        {
            return;
        }

        bool isShow = false;
        foreach (PeopleView people in desk.Peoples)
        {
            isShow |= people.Stage?.Host == desk.Side && !desk.IsStormNear && NextOf(desk, people) is FillHouse;
        }

        if (!isShow)
        {
            desk.SendHome(_crowd);
            _crowd.ForEach(desk.LetGo);
            _crowd.Clear();
        }
    }

    public void Tick(FieldDesk desk, BotCombatDirector combat)
    {
        if (desk.Peoples.Count == 0 || desk.Mode.Events?.Peoples is not PeoplesRecord rules)
        {
            return;
        }

        Shield(desk, combat);
        if (desk.HasActed || desk.Daring.Courts == 0 || desk.Seconds < desk.Rules.FirstSeconds)
        {
            return;
        }

        if (_cycle != desk.Cycle)
        {
            _cycle = desk.Cycle;
            Choose(desk, rules);
        }

        foreach (PeopleView people in desk.Peoples)
        {
            if (desk.HasActed)
            {
                return;
            }

            if (_courted.Contains(people.Id) && _delays.IsDue((people.Id, desk.Cycle), desk.Seconds, desk.Daring.LeastSeconds, desk.Daring.MostSeconds, desk.Daring.HeedPerMille))
            {
                Please(desk, rules, people);
            }
        }
    }

    // --- Whom ----------------------------------------------------------------------------------

    private void Choose(FieldDesk desk, PeoplesRecord rules)
    {
        List<(double Gain, EntityId People)> found = [];
        foreach (PeopleView people in desk.Peoples)
        {
            double gain = GainOf(desk, rules, people);
            if (gain > 0d)
            {
                found.Add((gain, people.Id));
            }
        }

        found.Sort((a, b) => a.Gain != b.Gain ? b.Gain.CompareTo(a.Gain) : a.People.CompareTo(b.People));
        _courted.Clear();
        for (int i = 0; i < found.Count && i < desk.Daring.Courts; i++)
        {
            _courted.Add(found[i].People);
        }
    }

    /// <summary>What it brings to be liked best by <paramref name="people"/>, over what that costs; 0 for a people it can't or needn't please.</summary>
    private static double GainOf(FieldDesk desk, PeoplesRecord rules, PeopleView people)
    {
        LikingView own = OwnOf(desk, people);
        NeutralPeopleRecord record = rules.Get(people.People);
        if (own.GrudgeCycles > 0)
        {
            return 0d;
        }

        int rival = 0;
        foreach (LikingView liking in people.Likings)
        {
            rival = desk.IsFriend(liking.Side) ? rival : SimMath.Max(rival, liking.Liking);
        }

        int wanted = SimMath.Min(rules.MostLiking, SimMath.Max(rules.FlagLiking, rival + 1));
        double cost = 0d;
        for (int i = 0; i < record.Wishes.Count; i++)
        {
            cost += CostOf(desk, people, record.Wishes[i], i < own.Wishes.Count ? own.Wishes[i] : default);
        }

        int cycles = wanted - own.Liking;
        bool isSafe = cycles <= 0 && people.Flag is SideId holder && desk.IsFriend(holder) && !record.Forgets && !HasToGoOn(desk, record);
        if (isSafe || double.IsPositiveInfinity(cost) || (rival >= rules.MostLiking && own.Liking < rival && people.Flag != desk.Side))
        {
            return 0d;
        }

        // A flag that a rival has counts twice, and most when that rival is about to win by it.
        double renown = rules.FlagRenown * desk.RenownWorth * desk.Daring.RenownPerMille / 1000d * desk.Daring.NervePerMille / 1000d;
        renown *= people.Flag is not SideId other || desk.IsFriend(other) ? 1d : other == desk.NearWinner ? 3d : 1.5d;
        cost *= SimMath.Max(1, cycles);
        return desk.Pays(renown, cost) ? renown - cost : 0d;
    }

    /// <summary>True for a wish that is an insult once somebody stops to fulfil it.</summary>
    private static bool HasToGoOn(FieldDesk desk, NeutralPeopleRecord people)
    {
        foreach (PeopleWish wish in people.Wishes)
        {
            if (wish is LightCrossings lights && desk.CountOf(lights.Lamp) > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What <paramref name="wish"/> costs in each cycle; infinite for one it can't fulfil.</summary>
    private static double CostOf(FieldDesk desk, PeopleView people, PeopleWish wish, WishProgress progress)
    {
        switch (wish)
        {
            case BringGoods goods:
                double way = desk.WayTo(PlaceOf(desk, people)) * 2d * ((goods.Amount + goods.PerTrip - 1) / goods.PerTrip);
                return CheapestOf(desk, goods, goods.Amount) is DefinitionId good ? desk.WorthOf(new GoodAmount(good, goods.Amount)) + desk.LabourOf(1, way) : double.PositiveInfinity;
            case LightCrossings lights:
                return progress.IsMet ? 0d : desk.WorthOf(lights.Lamp) * SimMath.Max(1, progress.Want - progress.Have) / 2d;
            case FillHouse house:
                int crowd = desk.People * house.PerMille / 1000 + 1;
                return crowd > desk.Daring.MostHands || people.Stage is not StageView stage || (stage.Host is SideId host && host != desk.Side) || (stage.Host == null && stage.Last == desk.Side)
                    ? double.PositiveInfinity
                    : desk.LabourOf(crowd, house.Seconds + (2 * CrowdSpare));
            case BringCase:
                return progress.IsMet || people.Court is { Offences.Count: > 0 } ? 0d : double.PositiveInfinity;
            default:
                // Something that nobody may do: it takes no more than to leave it be, if it isn't there already.
                return progress.IsMet ? 0d : double.PositiveInfinity;
        }
    }

    // --- How -----------------------------------------------------------------------------------

    private void Please(FieldDesk desk, PeoplesRecord rules, PeopleView people)
    {
        NeutralPeopleRecord record = rules.Get(people.People);
        switch (NextOf(desk, people))
        {
            case BringGoods goods:
                Bring(desk, people, goods);
                break;
            case LightCrossings lights when desk.CanAfford(lights.Lamp) && !IsBuilding(desk, lights.Lamp):
                Vector3 place = desk.DarkCrossing(lights.Lamp, lights.Reach) ?? desk.Home;
                if (desk.FindPlace(lights.Lamp, place, (int)(lights.Reach / Buildings.BuildGrid.CellSize) + 4, EntityId.None) is { } placement)
                {
                    desk.Does(MatchOrder.PlaceBuilding(desk.Side, lights.Lamp, placement));
                }

                break;
            case FillHouse house:
                Play(desk, people, record, house);
                break;
            case BringCase when people.Court is { Offences: { Count: > 0 } offences }:
                desk.Does(MatchOrder.ChooseAtEvent(desk.Side, people.Id, CourtAnswer.Complain(offences[0].By, offences[0].Kind)));
                break;
            default:
                Send(desk, people);
                break;
        }
    }

    /// <summary>The first wish that is still open in this cycle; null when it did all it can.</summary>
    private static PeopleWish? NextOf(FieldDesk desk, PeopleView people)
    {
        ValueList<PeopleWish> wishes = desk.Mode.Events!.Peoples!.Get(people.People).Wishes;
        LikingView own = OwnOf(desk, people);
        for (int i = 0; i < wishes.Count && i < own.Wishes.Count; i++)
        {
            if (!own.Wishes[i].IsMet && wishes[i] is BringGoods or LightCrossings or FillHouse or BringCase)
            {
                return wishes[i];
            }
        }

        return null;
    }

    private static void Bring(FieldDesk desk, PeopleView people, BringGoods wish)
    {
        int left = wish.Amount - OwnProgress(desk, people, wish).Have;
        int hands = SimMath.Max(1, SimMath.Min(2, (left + wish.PerTrip - 1) / wish.PerTrip)) - desk.HandsAt(people.Id);
        if (hands > 0 && left > 0 && !desk.IsStormNear && CheapestOf(desk, wish, left) is DefinitionId good && desk.PickHands(hands, desk.Home) is { Count: > 0 } able)
        {
            desk.Does(MatchOrder.DeliverToEvent(desk.Side, able, people.Id, good));
        }
    }

    /// <summary>Invites them, and has as many as it takes stand before the stage for as long as it takes.</summary>
    private void Play(FieldDesk desk, PeopleView people, NeutralPeopleRecord record, FillHouse house)
    {
        if (people.Stage!.Host == null)
        {
            // Not at the end of a cycle: the crowd has to see all of it in the next.
            bool isInvited = desk.FindRoomInTown(record.Settlement, house.TownRange, _fullPlaces) is not Vector3 room || desk.Does(MatchOrder.ChooseAtEvent(desk.Side, people.Id, 0, room));
            _fullPlaces = isInvited ? 0 : _fullPlaces + 1;

            return;
        }

        int wanted = people.Stage.Wanted + 1 - _crowd.Count;
        if (people.Stage.Host == desk.Side && wanted > 0 && !desk.IsStormNear && desk.SecondsToStorm > house.Seconds + CrowdSpare && desk.FreeHands >= wanted)
        {
            Vector3 stage = PlaceOf(desk, people);
            List<EntityId> able = desk.PickHands(wanted, stage);
            if (desk.Does(MatchOrder.GroupMove(MatchOrderKind.Move, desk.Side, [.. able], stage, 0.7f, 1f)))
            {
                desk.Keep(able);
                _crowd.AddRange(able);
            }
        }
    }

    /// <summary>Once their wishes are met, somebody stays there to speak for the Side, and asks them to shut the gate to whoever has to be stopped.</summary>
    private static void Send(FieldDesk desk, PeopleView people)
    {
        if (desk.Envoys is not SendEnvoys rule)
        {
            return;
        }

        if (people.Envoy is EnvoyView envoy && envoy.Side == desk.Side)
        {
            if (envoy.FavoursLeft > 0 && RivalAt(desk, people) is SideId rival && people.Favours.Count == 0)
            {
                desk.Does(MatchOrder.AskFavour(desk.Side, people.Id, FavourKind.Gate, rival));
            }

            return;
        }

        if (desk.HasEnvoyOnTheWay(people.Id))
        {
            return;
        }

        int amount = SimMath.Max(rule.Gift, (people.Envoy?.Amount ?? 0) + 1);
        DefinitionId? last = OwnOf(desk, people).LastGift;
        foreach (DefinitionId good in rule.Goods)
        {
            if (good != last && desk.CanSpare(new GoodAmount(good, amount)) && !desk.IsStormNear && desk.HandsAt(people.Id) == 0 && desk.PickHands(1, desk.Home) is [EntityId walker])
            {
                desk.Does(MatchOrder.SendEnvoy(desk.Side, walker, people.Id, good, amount));
                return;
            }
        }
    }

    /// <summary>The rival that is liked best there: the one about to win when it is liked at all.</summary>
    private static SideId? RivalAt(FieldDesk desk, PeopleView people)
    {
        SideId? best = null;
        int most = 0;
        foreach (LikingView liking in people.Likings)
        {
            int weight = liking.Liking + (liking.Side == desk.NearWinner ? 100 : 0);
            if (!desk.IsFriend(liking.Side) && liking.Liking > 0 && weight > most)
            {
                (best, most) = (liking.Side, weight);
            }
        }

        return best;
    }

    /// <summary>With its HQ under attack it has a court forbid that, or calls those who stand between two armies for whoever flies their flag.</summary>
    private static void Shield(FieldDesk desk, BotCombatDirector combat)
    {
        if (!combat.IsHqRecallActive || combat.HqThreat.IsNone)
        {
            return;
        }

        if (desk.ChairRest is <= 0f && desk.Does(MatchOrder.CallTruce(desk.Side)))
        {
            return;
        }

        foreach (PeopleView people in desk.Peoples)
        {
            if (people is { Truce.IsReady: true } && people.Flag == desk.Side && desk.Does(MatchOrder.ChooseAtEvent(desk.Side, people.Id, 0, desk.Home + ((desk.RivalHome ?? desk.Home) - desk.Home) * 0.1f)))
            {
                return;
            }
        }
    }

    private static DefinitionId? CheapestOf(FieldDesk desk, BringGoods wish, int amount)
    {
        DefinitionId? best = null;
        double least = double.PositiveInfinity;
        foreach (DefinitionId good in wish.AnyOf)
        {
            if (desk.CanSpare(new GoodAmount(good, amount)) && desk.WorthOf(new GoodAmount(good, amount)) is double worth && worth < least)
            {
                (best, least) = (good, worth);
            }
        }

        return best;
    }

    private static bool IsBuilding(FieldDesk desk, DefinitionId building)
    {
        foreach (Buildings.BuildingState each in desk.Buildings)
        {
            if (each.Definition == building && each.IsAlive && each.IsUnderConstruction)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector3 PlaceOf(FieldDesk desk, PeopleView people) => desk.Events!.Grounds[people.Ground].Position;

    private static LikingView OwnOf(FieldDesk desk, PeopleView people)
    {
        foreach (LikingView liking in people.Likings)
        {
            if (liking.Side == desk.Side)
            {
                return liking;
            }
        }

        return new LikingView(desk.Side, 0, 0, [], []);
    }

    private static WishProgress OwnProgress(FieldDesk desk, PeopleView people, PeopleWish wish)
    {
        ValueList<PeopleWish> wishes = desk.Mode.Events!.Peoples!.Get(people.People).Wishes;
        LikingView own = OwnOf(desk, people);
        for (int i = 0; i < wishes.Count && i < own.Wishes.Count; i++)
        {
            if (wishes[i] == wish)
            {
                return own.Wishes[i];
            }
        }

        return default;
    }
}
