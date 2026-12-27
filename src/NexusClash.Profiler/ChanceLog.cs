using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Profiler;

/// <summary>Every Map event and every answer in a Glade of one match in turn, with what the Sides were worth, to tell whether the first of them decides who wins and whether an answer pays.</summary>
internal sealed class ChanceLog(SideId[] sides)
{
    /// <summary>How long after an answer the Side is looked at again, in seconds.</summary>
    private const int LaterSeconds = 180;

    private readonly List<EventLine> _events = [];
    private readonly List<AnswerLine> _answers = [];
    private int[] _worthsAtCall = [];

    /// <param name="First">The Seats that came first and had done something there.</param>
    /// <param name="Worths">What each Side was worth when it was called, in Credits; zeros in a mode without a Market.</param>
    internal sealed record EventLine(string Event, long Second, int[] First, int[] Worths);

    /// <param name="Price">What its Goods would sell for, in Credits.</param>
    /// <param name="Gain">What it brings as a Bot reckons, in Credits; a card counts as something odd.</param>
    /// <param name="Worths">What each Side was worth then.</param>
    internal sealed record AnswerLine(string Choice, long Second, int Seat, int Crew, int Seconds, int Price, int Gain, int[] Worths)
    {
        /// <summary>What each Side was worth some minutes later; empty when the match was over by then.</summary>
        public int[] Later { get; set; } = [];

        /// <summary>The changed rule of the Glade, null for none.</summary>
        public string? Twist { get; init; }

        /// <summary>What came with every Choice, null for a Glade that is whole.</summary>
        public string? Prize { get; init; }

        /// <summary>How much of the gain that was, in Credits.</summary>
        public int PrizeGain { get; init; }
    }

    public IReadOnlyList<EventLine> Events => _events;

    public IReadOnlyList<AnswerLine> Answers => _answers;

    public void Call(Match match) => _worthsAtCall = Worths(match);

    public void Close(Match match, MapEventEnd end, IEnumerable<SideId> first) =>
        _events.Add(new EventLine(end.Event.Value, match.Tick / TickRate.TicksPerSecond, [.. first.Select(Seat)], _worthsAtCall));

    public void Answer(Match match, GladeState glade, SideId side, DefinitionId choice)
    {
        GladeRecord content = match.ContentOf(glade);
        GladeChoiceRecord chosen = content.Choices.First(each => each.Id == choice);
        PlainValues values = new(match, side);
        _answers.Add(new AnswerLine(
            $"{content.Id.Value}.{choice.Value}", match.Tick / TickRate.TicksPerSecond, Seat(side), chosen.Crew, chosen.Seconds,
            (int)chosen.Price.Sum(price => values.WorthOf(new GoodAmount(price.Good, price.Amount))), (int)EffectWorth.Of(chosen.Effects, values), Worths(match))
        {
            Twist = glade.Parts.Twist?.Value,
            Prize = glade.Parts.Prize?.Value,
            PrizeGain = match.WholeOf(glade).Prize is { } prize ? (int)EffectWorth.Of(prize.Gives, values) : 0,
        });
    }

    /// <summary>Looks at the match after a tick.</summary>
    public void Note(Match match)
    {
        long second = match.Tick / TickRate.TicksPerSecond;
        foreach (AnswerLine line in _answers)
        {
            if (line.Later.Length == 0 && second >= line.Second + LaterSeconds)
            {
                line.Later = Worths(match);
            }
        }
    }

    private int Seat(SideId side) => System.Array.IndexOf(sides, side);

    private int[] Worths(Match match) => [.. sides.Select(side => (int)((match.WorthOf(side)?.Worth.Hundredths ?? 0) / 100))];

    /// <summary>What things are worth to anybody: today's price, or what a Good normally costs in a mode without a Market.</summary>
    private sealed class PlainValues(Match match, SideId side) : IValuer
    {
        public WorthGuessRecord Guesses => match.Mode.BusinessBot?.Guesses ?? match.Mode.FieldBot?.Guesses ?? new();

        public BotDaringRecord Daring { get; } = new();

        public double SecondsLeft => Guesses.LongestMinutes * 60d;

        public double ClaimWorth => Guesses.OddCredits;

        public double RenownWorth => Guesses.RenownCredits;

        public double WorthOf(GoodAmount goods) => !match.Definitions.HasGood(goods.Good) || match.Market?.Trades(goods.Good) == false ? 0d
            : goods.Amount * (match.Market is { } market ? market.PriceOf(goods.Good).Hundredths / 100d : match.ValueTo(side, goods.Good));

        public double WorthOf(CardRecord card, DefinitionId? good) => Guesses.OddCredits;

        public double WorthOf(DefinitionId building) => match.Definitions.GetBuilding(building).Cost.Sum(WorthOf);
    }
}
