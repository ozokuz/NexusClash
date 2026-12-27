using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Passes on what a Bot orders, and remembers it: two Bots that know the same order the same.</summary>
internal sealed class ListeningBot(MatchBot bot) : IOrderSource, IOrderSink
{
    private readonly List<(long Tick, MatchOrder Order)> _orders = [];
    private Match? _match;
    private IOrderSink? _sink;

    /// <summary>The Orders that were carried out.</summary>
    public IReadOnlyList<(long Tick, MatchOrder Order)> Orders => _orders;

    /// <summary>All of them as text, up to <paramref name="tick"/>.</summary>
    public string[] Until(long tick) => [.. _orders.Where(each => each.Tick < tick).Select(each => $"{each.Tick} {each.Order.Kind} {each.Order.Target} {each.Order.Definition} {string.Join(' ', each.Order.Units)} {each.Order.Point}")];

    public bool Gave(MatchOrderKind kind) => _orders.Exists(each => each.Order.Kind == kind);

    public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
    {
        (_match, _sink) = (match, sink);
        bot.Produce(match, phase, this);
    }

    public OrderOutcome Submit(SideId issuer, MatchOrder order)
    {
        OrderOutcome outcome = _sink!.Submit(issuer, order);
        if (outcome.Applied)
        {
            _orders.Add((_match!.Tick, order));
        }

        return outcome;
    }
}
