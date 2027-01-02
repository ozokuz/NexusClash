using System.Collections.Generic;
using System.Linq;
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
    private readonly Sight _sight = new();
    private readonly Stash _stash = new();
    private readonly WayCutter _cutter = new();
    private readonly GrowthDirector _growth;
    private readonly DealDirector _deals;
    private readonly BusinessBotRecord _rules;
    private readonly BotCharacterRecord _character;
    private readonly Dictionary<EntityId, FactoryRecipeRecord> _wanted = [];
    private MarketOutlook? _outlook;
    private Dealings? _dealings;

    public BusinessMind(BusinessBotRecord rules, BotCharacterRecord character, BotGroundPaths paths)
    {
        _rules = rules;
        _character = character;
        _paths = paths;
        _growth = new GrowthDirector(_work);
        _deals = new DealDirector(_work, _stash);
    }

    public void Decide(Match match, SideId seat, IOrderSink sink)
    {
        if (match.Market == null || match.Mode.Economy == null || match.IsBranch(seat))
        {
            return;
        }

        _outlook ??= new MarketOutlook(match.Market, match.Mode.Economy, _rules);
        _outlook.Look();
        BusinessWorld world = new(match, seat, sink, _rules, _character, _outlook, _paths, _wanted, _sight) { Work = _work, Target = _shares.Target };
        _trade.CountUpkeep(world);
        bool looks = _sight.Look(world);
        if (looks)
        {
            _dealings ??= new Dealings(MatchRandom.ForBot(match.Settings.MapSeed, seat), _outlook);
            _dealings.Doubts.Tick(world);
        }

        CutWays(world);
        TakeWrecks(world);
        _work.Tick(world, _trade.Upkeep);
        _trade.Prepare(world, _work.Now);
        _growth.Reserve(world);
        _deals.Reserve(world);
        _dealings?.Lots.Reserve(world);
        _dealings?.Events.Reserve(world);
        if (looks)
        {
            // Somebody with nothing to do soon finds something.
            _sight.Count(_work.Now, _outlook, SimMath.Max(_work.LastHand, _rules.MoveGain));
            _dealings!.Tick(world);
        }

        _shares.Tick(world, _growth.BestReturn);
        _deals.Tick(world);
        _growth.Tick(world, _trade.Upkeep);
        _hero.Tick(world);
        _trade.Tick(world);
    }

    /// <summary>Has Workers open the way to Deposits its buildings need, or to one of those, where a fill closes it.</summary>
    private void CutWays(BusinessWorld world)
    {
        OwnBase home = world.Home;
        if (home.Fill is BotFillGround ground)
        {
            _cutter.Tick(world.Match, home.Hq!, ground, home.Workers, worker => worker.Inside.IsNone && !_work.IsOnErrand(world, worker) && !worker.Gathering!.HasCargo, IsNeeded, world.Rules.Reach, [], world.Does);
        }

        bool IsNeeded(DefinitionId good) => home.Faction.Buildings.Any(id => world.Match.Definitions.GetBuilding(id) is { } building
            && ((building.StationGood == good && !building.GathersAroundDeposits) || world.Match.Definitions.RecipesOf(id).Any(recipe => recipe.OnDeposit == good)));
    }

    /// <summary>Has Workers take apart wrecks, where what those sell for is more than the same hands make elsewhere.</summary>
    private void TakeWrecks(BusinessWorld world)
    {
        OwnBase home = world.Home;
        if (home.Hq != null)
        {
            WreckTaker.Tick(world.Match, home.Hq, home.Workers, worker => worker.Inside.IsNone && worker.CanWork && !_work.IsOnErrand(world, worker) && !worker.Gathering!.HasCargo, WorthOf,
                SimMath.Max(_work.LastHand, world.Rules.MoveGain), home.FromHq, world.Rules.Reach, _ => false, world.Does);
        }

        double WorthOf(DefinitionId good) => world.Outlook.IndexOf(good) is >= 0 and int index && home.StockOf(index) < home.Room ? world.Outlook.PriceAt(index, 0d) : 0d;
    }

    /// <summary>Those who deal with Schemes, Tells, shocks, Patents, Map events and Glades, all of whom see only an <see cref="IDesk"/>.</summary>
    private sealed class Dealings
    {
        private readonly TellDirector _tells;
        private readonly SchemeDirector _schemes;
        private readonly ShockDirector _shocks;
        private readonly PatentDirector _patents;
        private readonly SurveyDirector _surveys;

        public Dealings(MatchRandom random, MarketOutlook outlook)
        {
            Doubts = new Doubts(random, outlook);
            Lots = new LotDirector(random);
            _tells = new TellDirector(random);
            _schemes = new SchemeDirector(random, Doubts);
            _shocks = new ShockDirector(random);
            _patents = new PatentDirector(random);
            Events = new EventDirector(random);
            _surveys = new SurveyDirector(random);
        }

        public Doubts Doubts { get; }

        public LotDirector Lots { get; }

        public EventDirector Events { get; }

        public void Tick(IDesk desk)
        {
            _tells.Tick(desk);
            _shocks.Tick(desk);
            Lots.Tick(desk);
            _patents.Tick(desk);
            _schemes.Tick(desk);
            DeskValues values = new(desk);
            Events.Tick(desk, values);
            _surveys.Tick(desk, values);
            StillPriceDirector.Tick(desk);
            PatienceDirector.Tick(desk);
        }
    }
}
