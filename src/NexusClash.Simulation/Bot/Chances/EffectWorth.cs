using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot.Chances;

/// <summary>
/// What <see cref="EventEffect"/>s are worth to a Bot that gets them, in Credits, and below zero for those that hurt it. It goes by what an effect says of itself and never by where it was met, so a new Glade or Map event
/// made of known parts needs nothing here. A part it doesn't know counts as something odd (<see cref="WorthGuessRecord.OddCredits"/>).
/// </summary>
internal static class EffectWorth
{
    public static double Of(ValueList<EventEffect> effects, IValuer values)
    {
        double worth = 0d;
        foreach (EventEffect effect in effects)
        {
            worth += Of(effect, values);
        }

        return worth;
    }

    public static double Of(EventEffect effect, IValuer values)
    {
        WorthGuessRecord guesses = values.Guesses;
        return effect switch
        {
            GiveGoods give => Of(give.Amounts, values),
            LeavePresents leave => Of(leave.Presents, values),
            DeliverGoods deliver => Times(deliver.Times, deliver.EverySeconds, values) * values.WorthOf(new GoodAmount(deliver.Good, deliver.Amount)),
            PayWinner pay => pay.Credits,
            PayEverybody pay => pay.Amount,
            GiveClaims give => give.Claims * values.ClaimWorth,
            PlayCardFor play => Share(play.Whose, values) * values.WorthOf(play.Card, play.Good),
            PassStarOn pass => values.WorthOf(pass.Card, null) - pass.Price,
            GiveRenown give => give.Renown * values.RenownWorth * values.Daring.RenownPerMille / 1000d,
            // As many steps of Liking as a flag takes are worth about the Renown of that flag.
            ImpressNeighbours impress => impress.Liking * values.RenownWorth * values.Daring.RenownPerMille / 1000d,
            GivePeople people => Share(people.Whose, values) * people.Count * guesses.PersonCredits * (people.AreHurt || people.UntilStorm ? 0.5d : 1d),
            FoundBase found => found.Homes * guesses.HomePeople * guesses.PersonCredits,
            GiveKnowledge give => give.Knowledge * guesses.KnowledgeCredits,
            LiftMood lift => lift.Steps * lift.WeatherCycles * guesses.OddCredits / 2d,
            SettleInGlade settle => values.WorthOf(settle.Building) * guesses.BuildingPerMille / 1000d,
            RaiseRow raise => raise.Count * values.WorthOf(raise.Building) * guesses.BuildingPerMille / 1000d,
            OpenDeposit open => open.Count * values.WorthOf(new GoodAmount(open.Good, open.Yield)) * guesses.YieldPerMille / 1000d,
            HandOut hand => Share(hand.To, values) * hand.Count * Of(hand.Burden, values),
            HandOutRelic relics => relics.Relics.Count == 0 ? 0d : Of(relics.Relics[0], values),
            LeadHome lead => lead.Count * Of(lead.AtHome, values),
            OpenLock locks => ((locks.Locks - 1) * Of(locks.Others, values) + Of(locks.Last, values)) / SimMath.Max(1, locks.Locks),
            Repeat repeat => (double)(repeat.Times == 0 ? guesses.MostRepeats : SimMath.Min(guesses.MostRepeats, repeat.Times)) * Of(repeat.Parts, values),
            StirSleeper stir => stir.PerMille / 1000d * Of(stir.Woken, values),
            AskGoods ask => ask.Good is DefinitionId good ? -values.WorthOf(new GoodAmount(good, ask.Amount)) : -guesses.OddCredits / 2d,
            TellOfGlades tell => tell.Count * guesses.OddCredits * guesses.HintPerMille / 1000d,
            HoldUpBuildings hold => -Share(hold.Whose, values) * hold.Count * guesses.HarmCredits,
            CallWorker call => -Share(call.Whose, values) * guesses.HarmCredits / 2d,
            SendCreature send => IsPeaceful(send.Task) ? 0d : -send.Count * guesses.HarmCredits,
            DirectCreatures direct => IsPeaceful(direct.Task) ? 0d : -guesses.HarmCredits,
            HurtCrew or Blast or BringWeather or WakeGlade or Sing or ShutLanes => -guesses.HarmCredits,
            HardenStorm harden => -harden.Steps * guesses.HarmCredits,
            TurnAwayPeople or OffendPeoples => -guesses.OddCredits / 2d,
            EndRepeats or EndDanger or EndStorm => guesses.HarmCredits / 2d,

            // It is done with the place, which says nothing about what it brings.
            ClearMiddle or KeepCrew => 0d,
            _ => guesses.OddCredits,
        };
    }

    /// <summary>What it is worth to have <paramref name="burden"/> at home.</summary>
    public static double Of(BurdenRecord burden, IValuer values) =>
        Of(burden.Gives, values) + (burden.Becomes is DefinitionId building ? values.WorthOf(building) * values.Guesses.BuildingPerMille / 1000d : 0d)
        + (burden.Hatches != null ? values.Guesses.OddCredits / 2d : 0d) + (burden.Relic is { } relic ? SimMath.Max(relic.SalePrice, values.Guesses.OddCredits * 2d) : 0d);

    public static double Of(GoodAmounts goods, IValuer values)
    {
        double worth = 0d;
        foreach (GoodAmount amount in goods)
        {
            worth += values.WorthOf(amount);
        }

        return worth;
    }

    /// <summary>True for a creature that is told to do nothing to whoever gave the answer.</summary>
    public static bool IsPeaceful(CreatureTask task) =>
        task.SparesWinner || task.Kind is CreatureTaskKind.Stay or CreatureTaskKind.ComeHome or CreatureTaskKind.Leave or CreatureTaskKind.Wander or CreatureTaskKind.LieDown;

    /// <summary>How much of something it feels itself: all of what it is given, and the other way round a part of what a rival is given.</summary>
    private static double Share(Whose whose, IValuer values) => whose switch
    {
        Whose.WinnersRival or Whose.OpenersRival => -values.Guesses.RivalPerMille / 1000d,
        Whose.All => 0.5d,
        _ => 1d,
    };

    /// <summary>How often something comes that comes every <paramref name="everySeconds"/>, as far ahead as it looks.</summary>
    private static double Times(int times, int everySeconds, IValuer values)
    {
        double most = SimMath.Min(values.SecondsLeft, values.Guesses.LongestMinutes * 60d) / SimMath.Max(1, everySeconds);
        return times == 0 ? most : SimMath.Min(times, most);
    }
}
