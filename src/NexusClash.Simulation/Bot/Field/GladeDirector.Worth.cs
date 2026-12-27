using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What a Glade and each of its Choices are worth to a Bot, as far as its Side knows what is there.</summary>
internal sealed partial class GladeDirector
{
    /// <summary>The least it takes to get through a Cover, in seconds, whatever its kind.</summary>
    private const double LeastCuttingSeconds = 30d;

    /// <summary>How a Choice is looked at.</summary>
    /// <param name="After">What is there once somebody dealt with what moved in; null when nothing is in the way.</param>
    /// <param name="Before">Until a crew can begin, in seconds from now; <paramref name="SinceOpen"/> the same from when the Glade is open.</param>
    /// <param name="Labour">How much of <paramref name="Before"/> the fighters for an answer by force take besides.</param>
    private readonly record struct Outlook(FieldDesk Desk, GladesRecord Rules, GladeView Glade, GladeRecord? After, int Fighters, double Before, double SinceOpen, double Labour, bool HasCamp);

    /// <summary>What going to <paramref name="glade"/> brings on average, less all it costs.</summary>
    private static double GainOf(FieldDesk desk, GladesRecord rules, GladeView glade, int fighters)
    {
        List<GladeRecord> contents = GladeGuess.ContentsOf(glade, rules, desk.World, desk.Format, desk.Daring, desk.Faction);
        double share = desk.ShareOfTimeAt(glade.Position);
        if (contents.Count == 0 || share <= 0d)
        {
            return 0d;
        }

        double way = desk.WayTo(glade.Position);
        double camp = desk.Definitions.GetBuilding(rules.Camp!.Building).ConstructionSeconds / share;
        double before = way + (glade.IsOpen ? 0d : CuttingSecondsOf(rules, glade) / share) + camp;
        Outlook outlook = new(desk, rules, glade, glade.Content is GladeContentView inside ? GladeGuess.WithoutTenant(inside, rules, desk.Faction) : null, fighters, before, glade.IsOpen ? before : camp + (way * 2d), before, HasCamp: false);
        double sum = 0d;
        foreach (GladeRecord content in contents)
        {
            double best = 0d;
            foreach (GladeChoiceRecord choice in content.Choices)
            {
                best = glade.Content is GladeContentView known && !Allows(known, choice) ? best : SimMath.Max(best, NetOf(outlook, choice));
            }

            // What lives there or runs out harms whoever opens it and then finds nothing they can do in time.
            double harm = glade.IsOpen ? 0d : EffectWorth.Of(content.AtOpen, desk) + (best <= 0d && content.Clock is GladeClockRecord clock ? EffectWorth.Of(clock.AtEnd, desk) : 0d);
            sum += best + SimMath.Min(0d, harm);
        }

        double trust = desk.Daring.NervePerMille / 1000d * (glade.Content == null ? desk.Daring.GuessPerMille / 1000d : 1d);
        double cost = desk.LabourOf(2, (way * 2d) + before);
        return desk.Pays(sum / contents.Count * trust, cost) ? (sum / contents.Count * trust) - cost : 0d;
    }

    /// <summary>What <paramref name="choice"/> brings, less its price and the time of its people: below zero for one they can't give, or not in time. One that gets rid of what moved in counts with the best that can be done afterwards.</summary>
    private static double NetOf(Outlook outlook, GladeChoiceRecord choice)
    {
        GladeContentView? known = outlook.Glade.Content;
        if (known != null && IsLate(known, choice, outlook.Before))
        {
            return double.NegativeInfinity;
        }

        double net = (WorthOf(outlook, choice) * (known?.KeepsPerMille ?? 1000) / 1000d) - CostOf(outlook.Desk, choice, outlook.Labour, outlook.Fighters, outlook.HasCamp) - WayOutOf(outlook, choice);
        return outlook.After is GladeRecord after && known != null && GladeGuess.IsAboutTenant(known, outlook.Rules, choice.Id) && net > double.NegativeInfinity
            ? net + BestAfter(outlook with { After = null, Before = outlook.Before + choice.Seconds, SinceOpen = outlook.SinceOpen + choice.Seconds, HasCamp = outlook.HasCamp || choice.IsPeaceful }, after, known)
            : net;
    }

    private static double BestAfter(Outlook outlook, GladeRecord after, GladeContentView known)
    {
        double best = 0d;
        foreach (GladeChoiceRecord next in after.Choices)
        {
            best = GladeGuess.IsAboutTenant(known, outlook.Rules, next.Id) || !Allows(known, next) ? best : SimMath.Max(best, NetOf(outlook, next));
        }

        return best;
    }

    private static double WorthOf(Outlook outlook, GladeChoiceRecord choice) => GladeGuess.KeptOf(EffectWorth.Of(choice.Effects, outlook.Desk), outlook.Glade.Content, outlook.Desk);

    /// <summary>True for a Choice that can't be given before the clock there runs out.</summary>
    private static bool IsLate(GladeContentView content, GladeChoiceRecord choice, double before) => !choice.HoldsToClock && !content.IsAsleep && content.SecondsLeft is float left && left < before + choice.Seconds;

    /// <summary>What it takes the crew to cut its way out again when the Cover closes behind it before it is done; 0 as long as its Side knows of no such thing.</summary>
    private static double WayOutOf(Outlook outlook, GladeChoiceRecord choice) =>
        choice.IsPeaceful && GladeGuess.CloseSecondsOf(outlook.Glade, outlook.Rules) is double close && close < outlook.SinceOpen + choice.Seconds
            ? outlook.Desk.LabourOf(CrewFor(choice), CuttingSecondsOf(outlook.Rules, outlook.Glade)) : 0d;

    private static double CuttingSecondsOf(GladesRecord rules, GladeView glade) => glade.Danger is GladeDanger danger ? SimMath.Max(rules.LeastOpenSecondsOf(danger), LeastCuttingSeconds) : 0d;

    /// <summary>What it takes to give <paramref name="choice"/>: its price and the time of its people; infinite when it can't at all.</summary>
    private static double CostOf(FieldDesk desk, GladeChoiceRecord choice, double before, int fighters, bool hasCamp)
    {
        if (!choice.IsPeaceful)
        {
            return choice.BeatsCreatures || fighters < choice.Fighters ? double.PositiveInfinity : desk.LabourOf(choice.Fighters, choice.Seconds + before) / 2d;
        }

        if (!hasCamp && !desk.CarriesAnywhere)
        {
            return double.PositiveInfinity;
        }

        double cost = desk.LabourOf(CrewFor(choice), choice.Seconds + choice.StormSeconds);
        foreach (GladePriceRecord price in choice.Price)
        {
            // It pays with whichever the Map asks for, and until it knows that it reckons with what it has.
            GoodAmount plain = new(price.Scarcest.Count > 0 ? price.Scarcest.MinBy(desk.SpareOf) : price.Good, price.Amount);
            GoodAmount paid = !desk.CanSpare(plain) && price.Otherwise is GoodAmount other && desk.CanSpare(other) ? other : plain;
            cost += desk.CanSpare(paid) ? desk.WorthOf(paid) : double.PositiveInfinity;
        }

        return CrewFor(choice) > desk.Daring.MostHands ? double.PositiveInfinity : cost;
    }

    /// <summary>The same for the way its crews have learned.</summary>
    private static double WayCostOf(FieldDesk desk, GladeChoiceRecord choice, GladeWayView way) =>
        way.IsFree ? desk.LabourOf(CrewFor(choice), choice.Seconds * way.TimePercent / 100d) : CostOf(desk, choice, 0d, 0, hasCamp: false);

    private static int CrewFor(GladeChoiceRecord choice) => SimMath.Max(1, choice.Crew);

    private static bool Allows(GladeContentView content, GladeChoiceRecord choice)
    {
        foreach (GladeChoiceView each in content.Choices)
        {
            if (each.Id == choice.Id)
            {
                return each.Blocked == OrderRejection.None;
            }
        }

        return false;
    }
}
