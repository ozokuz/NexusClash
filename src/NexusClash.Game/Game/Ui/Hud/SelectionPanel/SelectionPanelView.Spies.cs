using System.Linq;
using NexusClash.Data;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>What a Hero's informants tell its player of other Sides' Stockpiles, on the Hero and on those Sides' buildings, and whether what it sent out can go elsewhere.</summary>
public sealed partial class SelectionPanelView
{
    private bool CanSendOn(UnitView hero, AbilityDefinition ability) =>
        _match is { LastView: { } view, Definitions: { } definitions } && view.CanSendOn(hero.Side, definitions.GetAbility(new DefinitionId(ability.Id)));

    /// <summary>"Stockpile: 34 Wood, 12 Ore" for another Side's when the player knows it; empty else. The top strip shows the player's own, and a Spectator all.</summary>
    private string StockpileText(MatchView view, SideId side) =>
        _side != null && _match?.Controls(side) == false && view.SideOf(side)?.Goods is { } goods ? $"Stockpile: {ListOf(goods)}" : string.Empty;

    /// <summary>One line for each other Side whose Stockpile the player's Hero knows: "Orange has 34 Wood, 12 Ore"; empty for any other Unit.</summary>
    private string InformantsText(UnitView unit)
    {
        if (_side == null || unit.Side != _match?.ControlledSide || unit.Detail?.Hero is not { } hero || _match.LastView is not { } view
            || Units.Find(hero.Hero)?.Abilities.Any(ability => ability.Effect is KnownStockpilesDefinition) != true)
        {
            return string.Empty;
        }

        string[] known = [.. view.Sides.Where(side => !_match.Controls(side.Side) && side.Goods != null).Select(side => $"{SideNames.Of(side.Side)} has {ListOf(side.Goods!.Value)}")];
        return known.Length > 0 ? string.Join("\n", known) : "No building of another side in sight to hear from";
    }

    private UnitCatalog Units => _match?.Config?.Units ?? UnitCatalog.Default;

    private string ListOf(GoodAmounts goods) => goods.IsEmpty ? "nothing" : string.Join(", ", goods.Select(each => $"{each.Amount} {Goods.GetDisplayName(each.Good)}"));
}
