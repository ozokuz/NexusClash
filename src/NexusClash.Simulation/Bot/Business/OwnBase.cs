using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>One base a Bot in business gives Orders for: its buildings, Workers and Stockpile, in one decision.</summary>
internal sealed class OwnBase
{
    private readonly BusinessWorld _world;
    private readonly int[] _keep;

    public OwnBase(BusinessWorld world, SideId side)
    {
        _world = world;
        Side = side;
        Faction = world.Match.FactionOf(side);
        Room = world.Match.RoomOf(side);
        EmptyDepositSpeed = world.Match.EmptyDepositSpeedOf(side);
        _keep = new int[world.Outlook.Count];
        foreach (BuildingState building in world.Match.Buildings)
        {
            if (building.Side == side && building.IsAlive)
            {
                Buildings.Add(building);
                Hq ??= RecordOf(building).IsHq && !building.IsUnderConstruction ? building : null;
            }
        }

        AddWorkers(world.Match.Units);
        AddWorkers(world.Match.UnitsInside);
    }

    public SideId Side { get; }

    public FactionRecord Faction { get; }

    /// <summary>How much of each Good its Stockpile holds.</summary>
    public int Room { get; }

    /// <summary>Its live buildings and sites, in entity-id order.</summary>
    public List<BuildingState> Buildings { get; } = [];

    /// <summary>Its live Units that gather and build, those in a crew last.</summary>
    public List<UnitState> Workers { get; } = [];

    /// <summary>Its first finished HQ; null without one.</summary>
    public BuildingState? Hq { get; }

    public BuildingRecord RecordOf(BuildingState building) => _world.Match.Definitions.GetBuilding(building.Definition);

    public int StockOf(DefinitionId good) => _world.Match.Goods.Available(Side, GoodsContext.SideWide, good);

    /// <summary>How much it has of the Good at <paramref name="index"/> on the Market.</summary>
    public int StockOf(int index) => StockOf(_world.Outlook.Market.Goods[index].Id);

    /// <summary>How much of the Good at <paramref name="index"/> it needs itself: nothing below that is for sale.</summary>
    public int KeepOf(int index) => _keep[index];

    /// <summary>Has it keep <paramref name="amount"/> more of the Good at <paramref name="index"/>, up to what it has room for.</summary>
    public void Keep(int index, int amount) => _keep[index] = SimMath.Min(Room, _keep[index] + SimMath.Max(0, amount));

    /// <summary>Has it keep <paramref name="goods"/> besides what it keeps already.</summary>
    public void Keep(GoodAmounts goods)
    {
        foreach (GoodAmount amount in goods)
        {
            int index = _world.Outlook.IndexOf(amount.Good);
            if (index >= 0)
            {
                Keep(index, amount.Amount);
            }
        }
    }

    /// <summary>Ground-path metres from the HQ to <paramref name="deposit"/>; infinite when there is no HQ or no way.</summary>
    public float FromHq(DepositState deposit)
    {
        ArgumentNullException.ThrowIfNull(deposit);
        return FromHq(deposit.Position, deposit.Footprint);
    }

    /// <summary>As <see cref="FromHq(DepositState)"/>, to <paramref name="point"/> with something on it as large as a Deposit of a Cluster.</summary>
    public float FromHq(Vector3 point) => FromHq(point, _world.Match.Settings.ClusterDepositFootprint);

    private float FromHq(Vector3 point, Vector2 size) => Hq == null ? float.PositiveInfinity : _world.Paths.ApproachFromHq(_world.Match, Hq, point, size, WorkerReach);

    /// <summary>The ground round its HQ as its Side knows it, where a fill covers the land; null in every other match, and without an HQ.</summary>
    public BotFillGround? Fill => Hq == null ? null : _world.Paths.FillRound(_world.Match, Hq);

    /// <summary>How near its Workers stand to what they use.</summary>
    public float WorkerReach => Workers.Count > 0 ? RecordOf(Workers[0]).InteractionReach : 1f;

    /// <summary>How fast its Workers walk, in metres a second.</summary>
    public float WorkerSpeed => Workers.Count > 0 ? SimMath.Max(0.5f, RecordOf(Workers[0]).Speed) : 3f;

    public UnitRecord RecordOf(UnitState unit) => _world.Match.Definitions.GetUnit(unit.Definition);

    /// <summary>True when its Team knows of <paramref name="deposit"/> with something in it.</summary>
    public bool Knows(DepositState deposit)
    {
        ArgumentNullException.ThrowIfNull(deposit);
        return !_world.Match.Fog.Enabled || (_world.Match.Fog.TeamOf(Side).TryGetLastSeenYield(deposit.Id, out int yield) && (yield > 0 || EmptyDepositSpeed > 0d));
    }

    /// <summary>How fast its Workers go on at a Deposit that is empty, as a share of their speed; 0 when they don't.</summary>
    public double EmptyDepositSpeed { get; }

    private void AddWorkers(IReadOnlyList<UnitState> units)
    {
        foreach (UnitState unit in units)
        {
            if (unit.Side == Side && unit is { IsAlive: true, Gathering: not null, Builder: not null, Hero: null })
            {
                Workers.Add(unit);
            }
        }
    }
}
