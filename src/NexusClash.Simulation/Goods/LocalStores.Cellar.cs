using System.Collections.Generic;

namespace NexusClash.Simulation.Goods;

/// <summary>What buildings beside a Ruin share without anybody carrying it. Goods only change their place: none come into the match or leave it but those the cellar keeps.</summary>
public sealed partial class LocalStores
{
    /// <summary>Fills what each of <paramref name="circle"/> lacks from the others, those in front first, and puts what lies ready in Out-trays into <paramref name="cellar"/>.</summary>
    internal void ShareAmong(IReadOnlyList<BuildingStores> circle, BuildingStores cellar)
    {
        foreach (BuildingStores taker in circle)
        {
            if (taker.IsShut || (taker.InTray ?? taker.Site) is not GoodsStore wants)
            {
                continue;
            }

            for (int good = 0; good < _goods.Length; good++)
            {
                foreach (BuildingStores giver in wants.RoomFor(good) > 0 ? circle : [])
                {
                    Shift(giver, giver.OutTray ?? giver.Depot, taker, wants, good);
                }
            }
        }

        foreach (BuildingStores giver in circle)
        {
            for (int good = 0; giver.OutTray != null && good < _goods.Length; good++)
            {
                Shift(giver, giver.OutTray, cellar, cellar.Depot!, good);
            }
        }
    }

    /// <summary>Takes <paramref name="perMille"/> thousandths of each Good out of the Depot of <paramref name="cellar"/>, at least one of what there is ten of, and nobody has them.</summary>
    internal void Lose(BuildingStores cellar, int perMille)
    {
        for (int good = 0; good < _goods.Length; good++)
        {
            int gone = (int)((long)cellar.Depot!.Usable(good) * perMille / 1000);
            Change(cellar, cellar.Depot, good, held: -gone);
            Ledger.Note(GoodsFlow.Used, good, gone);
        }
    }

    private void Shift(BuildingStores from, GoodsStore? source, BuildingStores to, GoodsStore target, int good)
    {
        if (source == null || source == target || from.IsShut || SimMath.Min(source.Usable(good), target.RoomFor(good)) is not (> 0 and int moved))
        {
            return;
        }

        Change(from, source, good, held: -moved);
        Change(to, target, good, held: moved);
    }
}
