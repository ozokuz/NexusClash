using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Statecraft;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What the ways of working that research opens have in common: what each building keeps for them (<see cref="KnowHowState"/>). Each has its rules in a file of its own.</summary>
public sealed partial class Match
{
    private bool? _hasKnowHow;

    /// <summary>True where some building may work in such a way: research opens one, or a Faction has one without it.</summary>
    private bool HasKnowHow => _hasKnowHow ??= Mode.Research != null || Definitions.Buildings.Any(building => building.KnowHow != null || building.Power?.Drive != null || building.Shelf != null || building.Sharing != null);

    /// <summary>One tick of what <paramref name="building"/> does in such a way. Its record is looked up once for all of them, as every building comes by here in every tick.</summary>
    private void TickKnowHow(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        if (building.KnowHow.IsMasters)
        {
            TickMaster(building);
        }

        if (record.KnowHow?.Pit is PitRecord pit)
        {
            TickUpkeep(building, pit.Props, pit.FallsInAfterSeconds);
        }

        if (record.KnowHow?.Furnace is FurnaceRecord furnace)
        {
            TickUpkeep(building, KeptBy(building), furnace.CracksAfterSeconds);
        }

        if (record.Power?.Drive is DriveRecord drive && building.IsAlive)
        {
            TickRunaway(building, drive);
            TickPressure(building, drive);
        }

        if (record.Shelf is ShelfRecord shelf)
        {
            TickPost(building, shelf);
        }

        if (record.KnowHow?.Link is LinkRecord link)
        {
            TickLinkEnd(building, link);
        }

        if (record.KnowHow?.RockCharge is RockChargeRecord charge && building.IsStanding)
        {
            BlowUpRock(building, charge);
        }

        if (record.KnowHow?.Catcher is CatcherRecord catcher)
        {
            TickCatcher(building, catcher);
        }

        if (record.KnowHow?.Sounder is SounderRecord sounder)
        {
            TickSounder(building, sounder);
        }

        if (record.KnowHow?.Crop is CropRecord crop)
        {
            TickCrop(building, crop);
        }

        TickCellar(building);
    }

    private void WalkKnowHow(IStateWalker walker)
    {
        if (!HasKnowHow)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.KnowHow.Walk(walker);
        }

        foreach (UnitState unit in EveryUnit())
        {
            unit.WalkPost(walker);
        }

        WalkCustoms(walker);
        WalkEars(walker);
        WalkPorts(walker);
        WalkAssembly(walker);
        WalkColonies(walker);
        WalkList(walker, _takenCarts, taken => TakenCart.Walked(walker, taken));
        SideWeather.WalkIds(walker, _sentOut);
        WalkList(walker, _dugOpen, cell =>
        {
            walker.Walk(ref cell);
            return cell;
        });

        WalkGoneRocks(walker);
        WalkLinks(walker);
        foreach (RushState rush in Rushes)
        {
            rush.Walk(walker);
        }
    }

    /// <summary>Ends what <paramref name="building"/> had to do with others of its Side, as it leaves that or the match.</summary>
    private void LeaveKnowHow(BuildingState building)
    {
        ClosePortAt(building);
        Untie(building);
        building.KnowHow.FaultAt = EntityId.None;
        DropMaster(building);
        DropLink(LinkAt(building.Id));
    }
}
