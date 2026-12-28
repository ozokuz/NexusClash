using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the workshops of Long Combined for the parity screenshot set: a Smelter as it is, a Bigger and a Cleaner one side by side, heaps of
/// each kind of waste, a Charcoal clamp, and the panel of a Sawmill on a long shift with Tools or of one that rests.
/// </summary>
internal static class WorkshopStaging
{
    public const string ShotPrefix = "hud_long_workshop";
    public const string RestShot = "hud_long_workshop_rest";
    public const string OfferShot = "hud_long_workshop_offer";
    public const string WasteShot = "hud_long_workshop_waste";
    public const string MineralShot = "hud_long_workshop_mineral_planet";

    private static readonly DefinitionId _smelter = new("smelter");
    private static readonly DefinitionId _sawmill = new("sawmill");

    /// <summary>Has the next match scene play Long Combined where <paramref name="shotId"/> is.</summary>
    public static void ChooseMatch(string shotId)
    {
        LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: shotId == MineralShot) with { Factions = [ElaranStaging.Elarans, ElaranStaging.Elarans] });
    }

    /// <summary>Stands what <paramref name="shotId"/> is about beside the HQ of <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        MatchStaging.SetTier(match, SideId.Cyan, TierStaging.Last);
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.ClearInwardFromHq(arena);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));

        EntityId Add(DefinitionId building, float x, float z, int crew = 0)
        {
            EntityId added = MatchStaging.AddFinished(match, SideId.Cyan, building, At(x, z));
            if (match.Definitions!.RecipesOf(building) is { Count: > 0 } recipes)
            {
                MatchStaging.AddGoods(match, added, StoreRole.InTray, recipes[0].Inputs.Times(8));
            }

            for (int i = 0; i < crew; i++)
            {
                EntityId worker = MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(x + 3.5f, z + i));
                match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [worker], added));
            }

            return added;
        }

        void Heap(string waste, int amount, float x, float z) =>
            MatchStaging.AddGoods(match, Add(new DefinitionId("waste_heap"), x, z), StoreRole.Heap, [new GoodAmount(new DefinitionId(waste), amount)]);

        MatchStaging.AddGoods(match, arena.PlayerHq.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("stone"), 80), new GoodAmount(new DefinitionId("metal"), 40)]);
        EntityId depot = Add(new DefinitionId("depot"), 19f, 11f);

        // What a Bigger or Cleaner one costs there.
        DefinitionId wood = new(shotId == MineralShot ? "petrified_wood" : "wood");
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, [new GoodAmount(wood, 100), new GoodAmount(new DefinitionId("ore"), 45), new GoodAmount(new DefinitionId("stone"), 10)]);
        Add(new DefinitionId("pylon"), 19f, 5f);
        MatchStaging.AddGoods(match, Add(new DefinitionId("generator"), 25f, 6f), StoreRole.InTray, [new GoodAmount(new DefinitionId("wood"), 40)]);
        Add(_smelter, 10f, 2f, crew: 2);
        EntityId bigger = Add(_smelter, 16f, 2f, crew: 2);
        EntityId cleaner = Add(_smelter, 22f, 2f, crew: 2);
        Add(new DefinitionId("charcoal_clamp"), 25f, 10f);
        Heap("slag", 34, 16f, 7f);
        Heap("sawdust", 25, 17.5f, 7f);
        Heap("manure", 12, 19f, 7f);
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(16f + i, 8.5f));
        }

        match.RunTicks(4 * TickRate.TicksPerSecond);
        if (shotId is ShotPrefix or MineralShot or RestShot)
        {
            Give(match, MatchOrder.MakeBigger(SideId.Cyan, bigger));
            Give(match, MatchOrder.MakeCleaner(SideId.Cyan, cleaner));
            match.RunTicks(61 * TickRate.TicksPerSecond);
        }

        EntityId mill = Add(_sawmill, 10f, 9f, crew: 2);
        MatchStaging.AddGoods(match, mill, StoreRole.InTray, [new GoodAmount(new DefinitionId("tools"), 2)]);
        Give(match, MatchOrder.SetLongShift(SideId.Cyan, mill, true));
        Give(match, MatchOrder.SetTools(SideId.Cyan, mill, true));
        match.RunTicks(14 * TickRate.TicksPerSecond);
        EntityId chosen = mill;
        if (shotId == RestShot)
        {
            Give(match, MatchOrder.SetLongShift(SideId.Cyan, mill, false));
            match.RunTicks(2 * TickRate.TicksPerSecond);
        }
        else if (shotId == OfferShot)
        {
            chosen = cleaner;
        }
        else if (shotId == WasteShot)
        {
            chosen = arena.PlayerHq.Id;
            MatchStaging.AddGoods(match, chosen, StoreRole.Depot, [new GoodAmount(new DefinitionId("slag"), 60), new GoodAmount(new DefinitionId("sawdust"), 45)]);
            match.RunTicks(1);
        }

        arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == chosen));
        return At(17f, 4f);
    }

    /// <summary>The notices look only now and then, so the shot makes them look now.</summary>
    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud?.Notices.Refresh();

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}
