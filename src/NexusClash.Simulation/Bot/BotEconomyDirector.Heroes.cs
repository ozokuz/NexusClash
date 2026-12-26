using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot;

/// <summary>Builds the Bot's Hero building once its opening is done, and again when it loses it.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>True while the last decision saved up for the Hero building: with a full Reserve no more fighters are made meanwhile, which would eat what it saves.</summary>
    private bool _isSavingForHero;

    /// <summary>True when the Bot placed its Hero building or is saving up for it, so nothing else spends the Stockpile this decision.</summary>
    private bool TickHeroBuilding(BotWorld w)
    {
        if (w.Roster.HeroHome is not BuildingRecord home || !w.MayPlace(home.Id) || w.HasHeroBuilding())
        {
            return false;
        }

        if (_placement.TryPlaceNearHq(w, home.Id, w.Hq))
        {
            return true;
        }

        _isSavingForHero = CanSaveUpFor(w, home.Cost);
        return _isSavingForHero;
    }

    /// <summary>True when the Side can't pay <paramref name="cost"/> yet, and it still gathers every Raw resource it lacks for it.</summary>
    private static bool CanSaveUpFor(BotWorld w, GoodAmounts cost)
    {
        GoodAmounts stockpile = w.Stockpile;
        bool isShort = false;
        foreach (GoodAmount amount in cost)
        {
            if (stockpile[amount.Good] >= amount.Amount)
            {
                continue;
            }

            if (w.Roster.StationIndexOf(amount.Good) >= 0 && w.FindBestOperationalStationWithDeposits(amount.Good) == null)
            {
                return false;
            }

            isShort = true;
        }

        return isShort;
    }
}
