using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// How a Bot plays a Match mode that is won on the Market (<see cref="MatchModeRecord.BusinessBot"/>): one set of directors for its purse and all the bases
/// it gives Orders for. What it remembers is no match state, as with every Bot.
/// </summary>
internal sealed class BusinessMind
{
    private readonly BotGroundPaths _paths;
    private readonly WorkDirector _work = new();
    private readonly TradeDirector _trade = new();
    private readonly ShareDirector _shares = new();
    private readonly HeroDirector _hero = new();
    private readonly GrowthDirector _growth;
    private readonly DealDirector _deals;
    private readonly BusinessBotRecord _rules;
    private readonly BotCharacterRecord _character;
    private readonly Dictionary<EntityId, FactoryRecipeRecord> _wanted = [];
    private MarketOutlook? _outlook;

    public BusinessMind(BusinessBotRecord rules, BotCharacterRecord character, BotGroundPaths paths)
    {
        _rules = rules;
        _character = character;
        _paths = paths;
        _growth = new GrowthDirector(_work);
        _deals = new DealDirector(_work);
    }

    public void Decide(Match match, SideId seat, IOrderSink sink)
    {
        if (match.Market == null || match.Mode.Economy == null || match.IsBranch(seat))
        {
            return;
        }

        _outlook ??= new MarketOutlook(match.Market, match.Mode.Economy, _rules);
        _outlook.Look();
        BusinessWorld world = new(match, seat, sink, _rules, _character, _outlook, _paths, _wanted);
        _trade.CountUpkeep(world);
        _work.Tick(world, _trade.Upkeep);
        _trade.Prepare(world, _work.Now);
        _growth.Reserve(world);
        _deals.Reserve(world);
        _shares.Tick(world, _growth.BestReturn);
        _deals.Tick(world);
        _growth.Tick(world, _trade.Upkeep);
        _hero.Tick(world);
        _trade.Tick(world);
    }
}
