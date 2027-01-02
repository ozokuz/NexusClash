using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What the Bot does at the events that come to one world only.</summary>
internal sealed partial class FieldEventDirector
{
    /// <summary>As much fuel as it takes to have more steam than any rival, by what that steam tells.</summary>
    private void Burn(Call call, BurnAtHoles rules)
    {
        int rival = 0;
        foreach (FieldPart part in call.View.Parts)
        {
            rival = part.Side != null && !call.IsOurs(part) ? SimMath.Max(rival, part.State * rules.SteamAt) : rival;
        }

        BringBest(call, rules.Fuels, call.View.Phase == (int)HolePhase.Waits ? rival + rules.PerTrip - call.Own.Score : 0, rules.PerTrip, call.Prize(rules.Gift), call.Own.Score);
    }

    /// <summary>The gift that brings back most beyond what it costs, if nobody gives a finer one: that is as likely as not.</summary>
    private void Give(Call call, GiveToBog rules)
    {
        if (call.View.Phase != (int)BogPhase.Waits || call.Own.Score >= rules.Amount)
        {
            return;
        }

        if (call.Own.Said >= 0)
        {
            Bring(call, rules.Steps[call.Own.Said], rules.Amount - call.Own.Score, rules.Amount, GainOf(call, rules, call.Own.Said));
            return;
        }

        int best = -1;
        double most = 0d;
        for (int i = 0; i + 1 < rules.Steps.Count; i++)
        {
            GoodAmount gift = new(rules.Steps[i], rules.Amount);
            double more = GainOf(call, rules, i) - call.Desk.WorthOf(gift);
            if (more > most && call.Desk.CanSpare(gift))
            {
                (best, most) = (i, more);
            }
        }

        if (best >= 0)
        {
            Bring(call, rules.Steps[best], rules.Amount, rules.Amount, GainOf(call, rules, best));
        }
    }

    private static double GainOf(Call call, GiveToBog rules, int gift) => call.Prize([new GoodAmount(rules.Steps[SimMath.Min(gift + 1, rules.Steps.Count - 1)], rules.Returns)], 0.5d);

    /// <summary>One Worker for each house that there is time for, the best first.</summary>
    private static void Search(Call call, SearchTown rules)
    {
        int rows = rules.Finds.Count;
        int hands = call.Desk.HandsAt(call.Now.Id);
        for (int house = call.View.Parts.Count - 1; house >= 0 && hands < SimMath.Max(1, call.Record.RoughWorkers); house--)
        {
            FieldPart part = call.View.Parts[house];
            int row = house / rules.PerRow;
            int left = call.View.Seconds + ((rows - 1 - call.View.Phase - row) * rules.RowSeconds);
            if (part.State == (int)HouseState.Closed && (part.Side == null || call.IsOurs(part)) && left > call.Way + rules.SearchSeconds
                && Stand(call, house, part.Place, 1, call.Prize([rules.Finds[row]]), rules.SearchSeconds))
            {
                hands++;
            }
        }
    }
}
