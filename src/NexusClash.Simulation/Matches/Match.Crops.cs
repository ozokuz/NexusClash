using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Fields of what grows in a Storm (<see cref="CropRecord"/>). What they bear lies in the Out-tray like whatever a building makes, so haulers, Orders to carry and robbers get at it as anywhere.
/// </summary>
public sealed partial class Match
{
    /// <summary>One tick of a field: it grows while the Storm gets to it, is ripe when that is over, and what lies there too long rots.</summary>
    private void TickCrop(BuildingState field, CropRecord crop)
    {
        KnowHowState now = field.KnowHow;
        if (IsStormOn)
        {
            now.IsRotten = false;
            if ((_tick + field.Id.Value) % TickRate.TicksPerSecond == 0 && field.IsOperational && !IsSafeFromStorm(field.Position, field.Side))
            {
                now.SecondsGrown++;
            }
        }
        else if (now.SecondsGrown > 0)
        {
            Ripen(field, crop);
        }

        if (now.TicksRipe > 0)
        {
            now.TicksRipe--;
        }
        else if (!IsStormOn && !now.IsRotten && _stores is LocalStores stores && stores.At(field.Id)?.OutTray is GoodsStore tray && tray.Held(stores.IndexOf(crop.Good)) > 0)
        {
            // What somebody is on the way for waits for them, and rots too if they never come.
            now.IsRotten = stores.Rot(field.Id, crop.Good) == 0;
        }
    }

    private void Ripen(BuildingState field, CropRecord crop)
    {
        KnowHowState now = field.KnowHow;
        int storm = Mode.Weather!.StormSeconds;
        int grown = SimMath.Min(crop.Yield, ((crop.Yield * now.SecondsGrown) + (storm / 2)) / storm);
        now.SecondsGrown = 0;
        if (grown > 0 && _stores is LocalStores stores)
        {
            stores.Bring(field.Side, new GoodsContext(field.Id, field.Position) { Reach = GoodsReach.InTray }, crop.Good, grown, GoodsFlow.Grown);
            now.TicksRipe = crop.KeepsSeconds * TickRate.TicksPerSecond;
        }
    }

    /// <summary>How the crop of <paramref name="field"/> stands; null for a building without one.</summary>
    internal CropView? CropOf(BuildingState field)
    {
        if (Definitions.GetBuilding(field.Definition).KnowHow?.Crop is not CropRecord crop)
        {
            return null;
        }

        KnowHowState now = field.KnowHow;
        bool bears = _stores is LocalStores stores && stores.At(field.Id)?.OutTray is GoodsStore tray && tray.Held(stores.IndexOf(crop.Good)) > 0;
        return now.SecondsGrown > 0 ? new CropView(CropStage.Growing, SimMath.Min(100, now.SecondsGrown * 100 / Mode.Weather!.StormSeconds), 0)
            : bears ? new CropView(CropStage.Ripe, 100, (int)SimMath.Ceiling(TickRate.SecondsOf(now.TicksRipe)))
            : new CropView(now.IsRotten ? CropStage.Rotten : CropStage.Sown, 0, 0);
    }
}
