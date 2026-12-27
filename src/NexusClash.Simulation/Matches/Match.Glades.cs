using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Glades of a mode that has them (<see cref="GladesRecord"/>). Where they are and what grows round them comes from the Map, what is inside from the Event seed. The Cover is in Match.GladeCovers.cs, what Workers do at its edge in
/// Match.GladeWork.cs, answers from a Camp in Match.Camps.cs and by Survey parties in Match.Surveys.cs, and who knows what in Match.GladeKnowledge.cs. A mode without Glades holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private readonly List<GladeState> _glades = [];

    /// <summary>The Workers at the edge of a Glade or on their way there, in Unit id order.</summary>
    private readonly List<GladeErrand> _gladeErrands = [];

    /// <summary>The Survey parties, in Seat order.</summary>
    private readonly List<SurveyParty> _surveys = [];

    /// <summary>What Sides will be told, in the order they earned it.</summary>
    private readonly List<GladeNews> _gladeNews = [];

    /// <summary>The people from Glades who live on somebody's steps, in the order they came.</summary>
    private readonly List<GladeGuest> _gladeGuests = [];

    /// <summary>What every Side can make on this Map as it was at first; null without a Map, where everything counts as makeable.</summary>
    private HashSet<DefinitionId>? _makeable;

    private GladesRecord? GladeRules => Mode.Glades;

    /// <summary>Every Glade, in entity-id order.</summary>
    internal IReadOnlyList<GladeState> Glades => _glades;

    internal GladeState? FindGlade(EntityId id) => _glades.Find(glade => glade.Id == id);

    /// <summary>Puts a closed Glade with <paramref name="content"/> on the cells nearest <paramref name="position"/>, for a match without a Map.</summary>
    /// <param name="cells">How many cells it is wide, with its Cover.</param>
    public EntityId AddGlade(Vector3 position, DefinitionId content, DefinitionId cover, int cells = 14, int ring = 2, GladeDanger? danger = null)
    {
        Vector3 spot = BuildGrid.SnapFootprint(position, new Vector2(cells * BuildGrid.CellSize));
        GladeState glade = PlantGlade(new CoverScreen(spot, cells, ring), cover, danger ?? GladeRules!.Get(content).Danger, [.. _sides], content);
        PlanGladeCalls();
        Pathfinder.ApplyChanges();
        return glade.Id;
    }

    /// <summary>The Glades that are as dangerous as <paramref name="danger"/>, whether anybody knows it or not: only for the Host, tools and tests.</summary>
    public IReadOnlyList<EntityId> GladesWith(GladeDanger danger) => [.. _glades.Where(glade => glade.Danger == danger).Select(glade => glade.Id)];

    /// <summary>Puts <paramref name="content"/> into a Glade nobody has opened, with <paramref name="parts"/> that need not go together, whatever was drawn for it, for a test or a screenshot.</summary>
    public void StageGlade(EntityId glade, DefinitionId content, GladeParts parts = default)
    {
        GladeState closed = FindGlade(glade) is GladeState { IsOpen: false } found ? found : throw new System.InvalidOperationException($"No closed Glade {glade}.");
        closed.Stage(GladeRules!.Get(content).Id, parts);
    }

    /// <summary>Makes two closed Glades one, for a test or a screenshot.</summary>
    public void StageTwins(EntityId one, EntityId other)
    {
        (GladeState first, GladeState second) = (FindGlade(one)!, FindGlade(other)!);
        (first.Twin, second.Twin) = (second.Id, first.Id);
    }

    /// <summary>Opens a closed Glade with <paramref name="content"/> in it from all sides, for a profiler that wants it awake.</summary>
    public void StageOpenGlade(EntityId glade, DefinitionId content)
    {
        StageGlade(glade, content);
        GladeState closed = FindGlade(glade)!;
        for (int cell = 0; cell < closed.Screen.Count; cell++)
        {
            if (closed.Screen[cell])
            {
                ((IGladeHost)this).Clear(closed, cell);
            }
        }

        PushCover(_glades.IndexOf(closed));
        OpenGlade(closed, SideId.Neutral);
    }

    private GladeState PlantGlade(CoverScreen screen, DefinitionId cover, GladeDanger danger, ValueList<SideId> isFor, DefinitionId content, int? set = null)
    {
        GladeState glade = new(AllocateId(), screen, cover, danger, isFor, content, SideIds.All.Count) { Set = set, Gate = GateIn(cover, screen) };
        _glades.Add(glade);
        _screens.Add(screen);
        PushCover(_glades.Count - 1);
        return glade;
    }

    /// <summary>The cards that what is inside a Glade can play, with a Map or without one.</summary>
    private void HoldGladeCards()
    {
        foreach (CardRecord card in GladeRules?.EveryEffect.SelectMany(effect => effect.Cards).Distinct() ?? [])
        {
            _eventCards.Add(card.Id, card);
        }
    }

    /// <summary>Plants the Glades where the Map has room for them. Sides whose Glades are matched get the same hand, each in an order of its own.</summary>
    private void OpenGlades(GeneratedMap map)
    {
        if (GladeRules is not GladesRecord rules)
        {
            return;
        }

        List<HashSet<DefinitionId>> made = MakeableBySide();
        _makeable = [.. made[0].Where(good => made.TrueForAll(side => side.Contains(good)))];
        GladeGenerator generator = new(rules, new GladeFit(rules, GladeSettingOf(_makeable)), [.. Factions.Select(faction => faction.Id)], Settings.UsedCentres, Settings.EventSeed);
        var looks = MatchRandom.ForGladeLooks(Settings.MapSeed);
        GladeCoverRecord[] covers = [.. rules.Covers.Where(cover => cover.Environments.Count == 0 || cover.Environments.Contains(Environment.Id))];
        foreach (GladeSetRecord kind in rules.Sets)
        {
            ReservedPlace[][] sets = [.. map.Reserved.Where(place => place.Use == kind.Places.Use).GroupBy(place => place.Set).Select(set => set.ToArray())];

            // What people walk over at once gives nobody beside it time to come.
            GladeCoverRecord[] fitting = [.. covers.Where(cover => kind.LeastOpenSeconds == 0 || !cover.CarriesPeople)];
            if (fitting.Length > 0 && sets.Length > 0)
            {
                PlantSets(kind, sets, [.. sets.Select(_ => looks.Pick(fitting))], generator);
            }
        }
    }

    /// <summary>Plants the Glades of <paramref name="sets"/>, all of one <paramref name="kind"/>, behind one of <paramref name="covers"/> each. A set for which no Centre is left stays a clearing.</summary>
    private void PlantSets(GladeSetRecord kind, ReservedPlace[][] sets, GladeCoverRecord[] covers, GladeGenerator generator)
    {
        bool isPerSide = kind.Places.Sharing == PlaceSharing.OnePerSide;

        // Each Side has its hand in an order of its own, so every one of it has to go behind any of these Covers.
        DrawnGlade?[] hand = [.. sets.Select((_, i) => generator.Draw(kind, isPerSide ? covers : [covers[i]]))];
        Dictionary<SideId, int[]> orders = [];
        foreach (SideId side in isPerSide ? _sides : [])
        {
            orders.Add(side, generator.Shuffled(Enumerable.Range(0, sets.Length)));
        }

        Dictionary<int, Dictionary<SideId, GladeState>> twins = [];
        for (int i = 0; i < sets.Length; i++)
        {
            foreach (ReservedPlace place in sets[i])
            {
                int number = isPerSide ? orders[place.For[0]][i] : i;
                if (hand[number] is not DrawnGlade drawn)
                {
                    continue;
                }

                int cells = (int)SimMath.Round(place.Size.X / BuildGrid.CellSize);
                GladeState glade = PlantGlade(new CoverScreen(place.Position, cells, kind.Ring), covers[i].Id, kind.Danger, place.For, drawn.Content, place.Set);
                glade.Stage(drawn.Content, drawn.Parts);
                if (WholeOf(glade).Twist?.IsTwin == true)
                {
                    if (!twins.TryGetValue(number, out Dictionary<SideId, GladeState>? ofSide))
                    {
                        twins.Add(number, ofSide = []);
                    }

                    ofSide.Add(place.For[0], glade);
                }
            }
        }

        foreach (Dictionary<SideId, GladeState> ofSide in twins.Values)
        {
            TieTwins(ofSide);
        }
    }

    /// <summary>One tick of all Glades, once everybody's turn is over: what opens by itself or by hand, bars, turns, clocks and news.</summary>
    private void TickGlades()
    {
        if (_glades.Count == 0)
        {
            return;
        }

        DropGladeErrandsOfDead();
        TickBurdens();
        TickRelics();
        TickLent();
        _stalled.RemoveAll(held => held.Until <= _tick);
        for (int i = 0; i < _glades.Count; i++)
        {
            GladeState glade = _glades[i];
            TickLanes(glade);
            TickSurveyOf(glade);
            TickParts(glade);
            TickPeril(glade);
            if (glade.IsOpen && !glade.IsOver)
            {
                TickCamps(glade);
            }

            if (!glade.IsOver || glade.IsRoused)
            {
                // The clock of one that was woken runs before anybody opens it.
                TickGladeClock(glade);
            }

            if ((_tick + i) % TickRate.TicksPerSecond == 0)
            {
                OpenByWalkingIn(glade);
                LookIntoGlade(glade);
            }
        }

        TellGladeNews();
        TickQuietGlades();
        TickGuardians();
    }

    /// <summary>Starts the clock of <paramref name="glade"/>, which only ever runs once: of one that was woken it runs already when somebody opens it.</summary>
    private void StartGladeClock(GladeState glade)
    {
        if (GladeRules!.Survey == null && glade is { IsOver: false, ClockEndsAt: null, HasClockRun: false } && ContentOf(glade).Clock is GladeClockRecord clock)
        {
            glade.ClockEndsAt = _tick + TicksOf(clock.Seconds) + (clock.WeatherCycles * (Mode.Weather == null ? 0 : CycleTicks));
        }
    }

    /// <summary>When the clock of <paramref name="glade"/> runs out as far as anybody can tell: one that waits for a Storm goes by the Weather as it is now. Null without one.</summary>
    internal long? ClockEndOf(GladeState glade) =>
        glade.ClockEndsAt is long end && _weather != null && ContentOf(glade).Clock is { AtStorm: true } ? IsStormOn && _tick >= end ? _tick : NextStormAfter(end) : glade.ClockEndsAt;

    /// <summary>The first tick of the first Storm that begins at or after <paramref name="tick"/>.</summary>
    private long NextStormAfter(long tick)
    {
        long storm = _tick + _weather!.TicksLeft + (_weather.Phase switch
        {
            WeatherPhase.Calm => TicksOf(WeatherPhase.Omen),
            WeatherPhase.Omen => 0,
            _ => TicksOf(WeatherPhase.Calm) + TicksOf(WeatherPhase.Omen),
        });
        return storm >= tick ? storm : storm + ((tick - storm + CycleTicks - 1) / CycleTicks * CycleTicks);
    }

    private void TickGladeClock(GladeState glade)
    {
        if (glade.ClockEndsAt is not long end || _tick < end)
        {
            return;
        }

        GladeRecord content = ContentOf(glade);
        if (content.Clock!.AtStorm && _weather != null && !IsStormOn)
        {
            return;
        }

        glade.ClockEndsAt = null;
        glade.HasClockRun = true;
        if (!glade.Twin.IsNone && FindGlade(glade.Twin) is { IsOpen: true, IsOver: false, HasClockRun: false } twin)
        {
            twin.ClockEndsAt = _tick;
        }

        if (!glade.IsOver && AnswerHeldToClock(glade))
        {
            return;
        }

        ApplyInGlade(glade, AtEndOf(glade).ToArray(), winner: null);

        if (!glade.IsOver && !content.Choices.Any(choice => CanStillChoose(glade, choice.Id)))
        {
            EndGlade(glade);
        }

        DropGoneChoices(glade);
    }

    /// <summary>True while <paramref name="side"/>, or anybody when that is null, can give <paramref name="choice"/> in <paramref name="glade"/> after what was answered, and its clock left it.</summary>
    internal bool CanStillChoose(GladeState glade, DefinitionId choice, SideId? side = null) =>
        !glade.IsOver && !(IsRidOfTenant(glade) && WholeOf(glade).IsTenants(choice)) && IsLeftToChoose(glade, choice, side) && (!glade.HasClockRun || ContentOf(glade).Clock?.Leaves.Contains(choice) == true);

    /// <summary><paramref name="side"/> gets what <paramref name="choice"/> gives, half of it when it shares that with <paramref name="partner"/>, and nobody can choose it any more.</summary>
    /// <param name="way">In which other way than the plain one; null for that.</param>
    /// <param name="isTwins">True when it was given in the Glade that is one with this one, which it paid for.</param>
    /// <param name="together">Everybody who paid for a Choice of which each gets all (<see cref="GladeChoiceRecord.LeastShare"/>); null for any other.</param>
    private void AnswerGlade(GladeState glade, GladeChoiceRecord choice, SideId side, SideId? partner, AddGladeWay? way = null, ValueList<SideId>? together = null, bool isTwins = false)
    {
        List<ContestStanding> standings = together is ValueList<SideId> payers ? [.. payers.Select(payer => new ContestStanding(payer, 1, 1))] : [new(side, 1, 1)];
        if (together == null && partner is SideId other)
        {
            standings.Add(new ContestStanding(other, 1, 1));
        }

        bool wasRid = IsRidOfTenant(glade);
        glade.Answers.Add(new GladeAnswer(choice.Id, side, partner, way != null));
        if (!wasRid && IsRidOfTenant(glade))
        {
            KeepBarsAsFull(glade);
        }

        int perMille = glade.KeepsPerMille / (together == null ? standings.Count : 1);
        EventEffect[] effects = [.. EffectsNow(glade, choice)];
        foreach (EventEffect effect in way is { RewardPercent: < 100 } ? effects.Where(effect => !effect.IsLostByForce).Select(effect => effect.Broken(way.RewardPercent)).OfType<EventEffect>() : effects)
        {
            effect.Apply(this, new ContestResult(standings) { Glade = glade, PerMille = perMille });
        }

        if (way is { Wakes: true })
        {
            Rouse(glade, way, side);
        }

        _tickEvents.Add(new GladeAnswered(_tick, side, glade.Position, glade.Id, choice.Id, IsLoud: GladeRules!.Survey != null));
        if ((GladeRules.Survey != null && glade.Answers.Count >= MostAnswersOf(glade)) || !ContentOf(glade).Choices.Any(each => CanStillChoose(glade, each.Id)))
        {
            EndGlade(glade);
        }

        GoodAmounts paid = isTwins || way is { IsFree: true } ? [] : [.. PriceFor(glade, choice, side)];
        foreach (ContestStanding standing in standings)
        {
            NoteGladeAnswered(glade, choice, standing.Side, paid);
        }
    }

    private int MostAnswersOf(GladeState glade) => ContentOf(glade).MostAnswers is > 0 and int own ? own : GladeRules!.Survey!.MostAnswers;

    private void EndGlade(GladeState glade)
    {
        glade.IsOver = true;
        glade.ClockEndsAt = glade.IsRoused ? glade.ClockEndsAt : null;
        glade.Forces.Clear();
        CloseCamps(glade);
        EndSurveyOf(glade);
        ReturnPayments(glade);
    }

    /// <summary>What each price of <paramref name="choice"/> is on this Map: the certain second Good where not everybody can make the first, and <paramref name="scarce"/> where it is about what a Side is short of.</summary>
    internal ValueList<GoodAmount> PriceOf(GladeChoiceRecord choice, DefinitionId? scarce = null) => [.. choice.Price.Select(price =>
        price.Scarcest.Count > 0 && scarce is DefinitionId good ? new GoodAmount(good, price.Amount)
        : price.Otherwise is GoodAmount certain && _makeable is HashSet<DefinitionId> all && !all.Contains(price.Good) ? certain : new GoodAmount(price.Good, price.Amount))];

    /// <summary>The same for <paramref name="side"/>: once its Camp works for it, what that was told to bring.</summary>
    internal ValueList<GoodAmount> PriceFor(GladeState glade, GladeChoiceRecord choice, SideId? side) =>
        PriceOf(choice, side is not SideId payer ? null : CampOf(glade, payer) is GladeCamp camp && camp.Choice == choice.Id ? camp.Scarce : ScarceTo(payer, choice));

    /// <summary>What <paramref name="side"/> has least of, of the Goods that <paramref name="choice"/> may ask for so; null when it asks everybody for the same.</summary>
    private DefinitionId? ScarceTo(SideId side, GladeChoiceRecord choice)
    {
        DefinitionId[] wanted = [.. choice.Price.SelectMany(price => price.Scarcest).Where(good => Definitions.HasGood(good) && _makeable?.Contains(good) != false)];
        return wanted.Length == 0 ? null : wanted.MinBy(good => Goods.Available(side, GoodsContext.SideWide, good));
    }

    /// <summary>The Glades, then who is on the way to one, then what Sides will be told and who lives on their steps. Nothing at all in a mode without Glades.</summary>
    private void WalkGlades(IStateWalker walker)
    {
        if (GladeRules == null)
        {
            return;
        }

        if (Settings.Map == null)
        {
            // Those of a Map follow from it; here they were put down one by one.
            WalkList<GladeState>(walker, _glades, glade => WalkPlanted(walker, glade));
            if (walker.IsReading)
            {
                _screens.Clear();
                _screens.AddRange(_glades.Select(glade => glade.Screen));
                PlanGladeCalls();
            }
        }

        foreach (GladeState glade in _glades)
        {
            glade.Walk(walker);
        }

        // What was worked out from the Cover before may not be so any more.
        _coverVersion += walker.IsReading ? 1 : 0;
        WalkList<GladeErrand>(walker, _gladeErrands, errand => GladeErrand.Walk(walker, errand));
        WalkList<SurveyParty>(walker, _surveys, party => SurveyParty.Walk(walker, party));
        WalkList<GladeNews>(walker, _gladeNews, news => GladeNews.Walk(walker, news));
        WalkList<GladeGuest>(walker, _gladeGuests, guest => GladeGuest.Walk(walker, guest));
        WalkList<GladeGrudge>(walker, _gladeGrudges, grudge => GladeGrudge.Walk(walker, grudge));
        WalkQuietGlades(walker);
        WalkPerils(walker);
        WalkForbidden(walker);
        WalkGladeParts(walker);
    }

    private GladeState WalkPlanted(IStateWalker walker, GladeState? glade)
    {
        Vector3 position = glade?.Position ?? default;
        int cells = glade?.Screen.Cells ?? 0;
        int ring = glade?.Screen.Ring ?? 0;
        DefinitionId cover = glade?.Cover ?? default;
        int danger = (int)(glade?.Danger ?? default);
        walker.Walk(ref position);
        walker.Walk(ref cells);
        walker.Walk(ref ring);
        walker.Walk(ref cover);
        walker.Walk(ref danger);
        return walker.IsReading ? new GladeState(EntityId.None, new CoverScreen(position, cells, ring), cover, (GladeDanger)danger, [.. _sides], default, SideIds.All.Count) { Gate = GateIn(cover, new CoverScreen(position, cells, ring)) } : glade!;
    }
}
