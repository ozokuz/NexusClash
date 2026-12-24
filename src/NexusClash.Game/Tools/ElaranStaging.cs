using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages matches where Cyan plays the Elarans, for the Field Guide's page about them and the
/// parity screenshot set (see <see cref="ParityShotStaging"/>).
/// </summary>
internal static class ElaranStaging
{
    public const string BaseShot = "hud_elaran_base";
    public const string BarracksShot = "hud_elaran_barracks";
    public const string CrewShot = "hud_elaran_crew";
    public const string FightShot = "hud_elaran_fight";

    public static readonly DefinitionId Elarans = new("elarans");
    private static readonly DefinitionId _house = new("house");
    private static readonly DefinitionId _barracks = new("barracks");
    private static readonly DefinitionId _smelter = new("smelter");
    private static readonly DefinitionId _manaWell = new("mana_well");
    private static readonly DefinitionId _arcaneTower = new("arcane_tower");
    private static readonly DefinitionId _worker = new("human_worker");
    private static readonly DefinitionId _guard = new("guard");
    private static readonly DefinitionId _mage = new("mage");

    /// <summary>True when <see cref="Stage"/> stages <paramref name="shotId"/>, in a match set up with <see cref="ChooseFactions"/>.</summary>
    public static bool IsElaranShot(string shotId) => shotId is BaseShot or BarracksShot or CrewShot or FightShot;

    /// <summary>Has the next match scene pit the Elarans, as Cyan, against the Clankers.</summary>
    public static void ChooseFactions() =>
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Factions = [Elarans, new DefinitionId("clankers")] });

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        SelectionManager selection = arena.PlayerInput.Selection;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        GoodAmounts plenty = StagedGoods.Of(300, 200, 40, 60, 0, mana: 40);
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
        Building? barracks = ParityUiStaging.PlaceCompleted(match, _barracks, hq + new Vector3(1.5f, 0f, 8.5f));
        ParityUiStaging.PlaceCompleted(match, _house, hq + new Vector3(7f, 0f, 0.5f));
        ParityUiStaging.PlaceCompleted(match, _manaWell, hq + new Vector3(8f, 0f, 6f));
        MatchStaging.SetGoods(match, SideId.Cyan, plenty);

        switch (shotId)
        {
            case BarracksShot when barracks != null:
                {
                    IReadOnlyList<Unit> workers = [.. match.GetUnits(SideId.Cyan).Take(3)];
                    arena.PlayerInput.IssueRetrainOrderForLocalPlayer([.. workers.Take(2)], barracks, _guard);
                    arena.PlayerInput.IssueRetrainOrderForLocalPlayer([workers[2]], barracks, _mage);
                    match.RunTicks(10 * TickRate.TicksPerSecond);
                    selection.SelectSingleBuilding(barracks);
                    return hq + new Vector3(2.5f, 0f, 4.5f);
                }

            case CrewShot:
                {
                    if (ParityUiStaging.PlaceCompleted(match, _smelter, hq + new Vector3(-3f, 0f, 8.5f)) is Building smelter)
                    {
                        MatchStaging.SetGoods(match, SideId.Cyan, plenty);
                        arena.PlayerInput.IssueCrewOrderForLocalPlayer([.. match.GetUnits(SideId.Cyan).Take(2)], smelter);
                        match.RunTicks(10 * TickRate.TicksPerSecond);
                        selection.SelectSingleBuilding(smelter);
                    }

                    return hq + new Vector3(2.5f, 0f, 4.5f);
                }

            case FightShot:
                {
                    Vector3 front = hq + new Vector3(9f, 0f, 11f);
                    ParityUiStaging.PlaceCompleted(match, _smelter, hq + new Vector3(14f, 0f, 3f));
                    ParityUiStaging.PlaceCompleted(match, _arcaneTower, front + new Vector3(-3f, 0f, 1f));
                    List<Unit> group = [];
                    for (int i = 0; i < 3; i++)
                    {
                        group.Add(match.SpawnUnit(SideId.Cyan, _guard, front + new Vector3(i * 1.3f, 0f, 2f)));
                        Unit mage = match.SpawnUnit(SideId.Cyan, _mage, front + new Vector3(i * 1.3f, 0f, 0f));
                        MatchStaging.SetAmmo(mage, mage.MagazineCapacity);
                        group.Add(mage);
                        Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, front + new Vector3(i * 1.6f, 0f, 9f));
                        MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
                    }

                    selection.AddUnits(group);
                    match.RunTicks(2 * TickRate.TicksPerSecond);
                    return front + new Vector3(1f, 0f, 3f);
                }

            default:
                match.SpawnUnit(SideId.Cyan, _worker, hq + new Vector3(-3.5f, 0f, 3.5f));
                match.SpawnUnit(SideId.Cyan, _guard, hq + new Vector3(4f, 0f, 4f));
                match.SpawnUnit(SideId.Cyan, _mage, hq + new Vector3(5.3f, 0f, 4f));
                selection.SelectSingleBuilding(arena.PlayerHq);
                return hq + new Vector3(3f, 0f, 4f);
        }
    }
}
