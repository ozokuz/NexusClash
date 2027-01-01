using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Views;

/// <summary>What keeps the empty place of a piece of a fill free, or that nothing does.</summary>
public enum StumpKeeper
{
    None,
    Road,
    Stake,
    Building,
}

/// <summary>What a viewer can tell of an empty place where a piece of a fill comes back.</summary>
/// <param name="KeptBy">Why nothing comes back there.</param>
/// <param name="SecondsAtMost">When nothing keeps it: how long until the piece is back at the latest, unless somebody passes. 0 once it may stand there, unseen.</param>
/// <param name="WaitsForStorm">True for a piece that only a Storm brings back, while none is on: <paramref name="SecondsAtMost"/> then starts with the Storm.</param>
public readonly record struct StumpOutlook(StumpKeeper KeptBy, float SecondsAtMost, bool WaitsForStorm = false);

/// <summary>
/// How long the stumps a viewer knows still take, worked out from its <see cref="MatchView"/>s alone. The match never tells: its own time starts again when somebody passes in the Fog of war, and
/// a viewer who read that off would know of them. So this counts from what the viewer saw last, the piece standing or somebody passing, and is only ever too long, never too short,
/// as long as nobody else has passed.
/// </summary>
public sealed class StumpForecast
{
    private const int LookTicks = 5;
    private const float Square = 4f;

    /// <summary>How much later than its time a shoot may show or a piece come back: the match looks at each stump once a second, and some wait for a turn.</summary>
    private const int LateTicks = 3 * TickRate.TicksPerSecond;

    private readonly DepositGrowthRecord _growth;
    private readonly BuildGrid _grid;
    private readonly float _clearance;
    private readonly ValueList<FillRecord> _fills;
    private readonly Dictionary<EntityId, Known> _known = [];
    private readonly Dictionary<(int X, int Z), List<Known>> _near = [];
    private int _epoch;
    private Viewer? _viewer;
    private long _tick = long.MinValue;
    private bool _isStormOn;

    private StumpForecast(DepositGrowthRecord growth, BuildGrid grid, float clearance, ValueList<FillRecord> fills)
    {
        _growth = growth;
        _grid = grid;
        _clearance = clearance;
        _fills = fills;
    }

    /// <summary>For a match that starts from <paramref name="settings"/>; null when no fill comes back in it.</summary>
    public static StumpForecast? For(MatchDefinitions definitions, MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        MatchModeRecord mode = definitions.ModeOrDefault(settings.Mode);
        ValueList<FillRecord> fills = definitions.EnvironmentOrDefault(settings.Environment).PlayedIn(mode.Id).Fills;
        return mode.DepositGrowth is DepositGrowthRecord growth && fills.Any(fill => fill.Returns != FillReturn.Never)
            ? new StumpForecast(growth, BuildGrid.For(settings), definitions.Rules.PlacementDepositClearancePadding, fills)
            : null;
    }

    /// <summary>Takes in what <paramref name="view"/> shows. Each view of the match should come by here, in order.</summary>
    public void Update(MatchView view)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        if (view.Epoch != _epoch || view.Viewer != _viewer || view.Tick < _tick)
        {
            _known.Clear();
            _near.Clear();
            (_epoch, _viewer, _tick) = (view.Epoch, view.Viewer, long.MinValue);
        }

        if (_tick != long.MinValue && view.Tick - _tick < LookTicks)
        {
            return;
        }

        _tick = view.Tick;
        _isStormOn = view.Weather is { Phase: WeatherPhase.Storm };
        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit.Fill != null && deposit.Kind == DepositKind.Renewable)
            {
                Look(deposit);
            }
        }

        if (_known.Count == 0)
        {
            return;
        }

        foreach (UnitView unit in view.Units)
        {
            if (!unit.Conditions.HasFlag(UnitConditionFlags.Aloft))
            {
                Pass(unit.Position);
            }
        }
    }

    /// <summary>What becomes of <paramref name="deposit"/>, as <paramref name="view"/> shows it; null for one that is no stump.</summary>
    public StumpOutlook? Of(DepositView deposit, MatchView view)
    {
        System.ArgumentNullException.ThrowIfNull(deposit);
        System.ArgumentNullException.ThrowIfNull(view);
        if (!_known.TryGetValue(deposit.Id, out Known? stump) || !deposit.WillReturn || deposit.Youth == DepositYouth.FallenIn)
        {
            return null;
        }

        StumpKeeper keeper = KeeperOf(deposit, view);
        return new StumpOutlook(keeper, keeper == StumpKeeper.None ? SimMath.Max(0L, stump.BackAt - view.Tick) * TickRate.TickSeconds : 0f, keeper == StumpKeeper.None && IsWaiting(stump));
    }

    private void Look(DepositView deposit)
    {
        if (!deposit.IsDepleted)
        {
            if (_known.Remove(deposit.Id, out Known? gone))
            {
                _near[SquareAt(gone.Place)].Remove(gone);
            }

            return;
        }

        if (!_known.TryGetValue(deposit.Id, out Known? stump))
        {
            FillRecord? fill = _fills.FirstOrDefault(fill => fill.Id == deposit.Fill);
            _known[deposit.Id] = stump = new Known(deposit.Position, deposit.Footprint)
            {
                ReturnTicks = TicksOf(fill?.ReturnSecondsIn(_growth) ?? _growth.ReturnSeconds),
                ShootTicks = TicksOf(SimMath.Min(_growth.ShootSeconds, fill?.ReturnSecondsIn(_growth) ?? _growth.ReturnSeconds)),
                NeedsStorm = fill?.Returns == FillReturn.AfterStorm,
            };
            stump.BackAt = _tick + stump.ReturnTicks;
            (int X, int Z) square = SquareAt(stump.Place);
            if (!_near.TryGetValue(square, out List<Known>? here))
            {
                _near[square] = here = [];
            }

            here.Add(stump);
        }

        if (IsWaiting(stump))
        {
            stump.BackAt = _tick + stump.ReturnTicks;
        }

        if (!deposit.IsVisible)
        {
            return;
        }

        bool hasShoot = deposit.Youth == DepositYouth.Shoot;
        if (hasShoot && !stump.HasShoot)
        {
            stump.BackAt = SimMath.Min(stump.BackAt, _tick + stump.ShootTicks);
        }
        else if (!hasShoot && (stump.HasShoot || stump.BackAt - _tick < stump.ShootTicks - LateTicks))
        {
            // The shoot is gone, or it should be up by now: somebody passed whom the viewer didn't see. When, it can't tell.
            stump.BackAt = _tick + stump.ReturnTicks;
        }

        stump.HasShoot = hasShoot;
    }

    private void Pass(Vector3 place)
    {
        (int x, int z) = SquareAt(place);
        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                foreach (Known stump in _near.GetValueOrDefault((x + dx, z + dz)) ?? [])
                {
                    if (DepositField.IsPassedAt(stump.Place, stump.Footprint, place, _growth.PathMargin))
                    {
                        stump.BackAt = _tick + stump.ReturnTicks;
                        stump.HasShoot = false;
                    }
                }
            }
        }
    }

    private bool IsWaiting(Known stump) => stump.NeedsStorm && !_isStormOn && !stump.HasShoot;

    private static int TicksOf(float seconds) => (int)SimMath.Ceiling(seconds * TickRate.TicksPerSecond);

    private StumpKeeper KeeperOf(DepositView deposit, MatchView view)
    {
        NavFootprint place = new(deposit.Position, deposit.Footprint);
        if (view.Roads is RoadsView roads && RoadGround.CellsUnder(_grid, place).Any(cell => new RoadCell(roads.Codes[cell]).Kind != RoadKind.None || roads.Plans.Any(plan => plan.Cell == cell)))
        {
            return StumpKeeper.Road;
        }

        Vector2 half = (deposit.Footprint * 0.5f) + new Vector2(_clearance);
        return view.Land?.Stakes.Any(stake => stake.Overlaps(deposit.Position, half.X, half.Y)) == true ? StumpKeeper.Stake
            : view.Buildings.Any(building => PlacementPreview.FootprintsOverlap(deposit.Position, half.X, half.Y, building.Position, building.Footprint)) ? StumpKeeper.Building
            : StumpKeeper.None;
    }

    private static (int X, int Z) SquareAt(Vector3 place) => ((int)SimMath.Floor(place.X / Square), (int)SimMath.Floor(place.Z / Square));

    /// <summary>One stump the viewer knows.</summary>
    private sealed class Known(Vector3 place, Vector2 footprint)
    {
        public Vector3 Place { get; } = place;

        public Vector2 Footprint { get; } = footprint;

        /// <summary>The tick its piece is back at the latest, if nobody passes.</summary>
        public long BackAt { get; set; }

        public bool HasShoot { get; set; }

        public int ReturnTicks { get; init; }

        public int ShootTicks { get; init; }

        public bool NeedsStorm { get; init; }
    }
}
