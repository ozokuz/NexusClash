using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Hints;

/// <summary>The hints of a colony: the first Omen, the first who is hungry, the first Tier and the first who runs out of air. Who has no such need, or plays in a world without it, never sees its hint.</summary>
public sealed partial class FirstMatchHints
{
    public const string Omen = "omen";
    public const string Hunger = "hunger";
    public const string Tier = "tier";
    public const string LowAir = "low_air";

    private int? _tierBefore;

    private void FollowColony(MatchView view)
    {
        if (_match!.ControlledSeat is not SideId player || view.SideOf(player) is not SideView side || _match.Definitions?.ModeOrDefault(_match.Config.Mode) is not MatchModeRecord mode)
        {
            return;
        }

        if (view.Weather is { Phase: WeatherPhase.Omen } weather && side.Shelter is SideShelterView shelter)
        {
            StormDefinition? storm = _match.Config.PlayedEnvironment.Storm;
            string wet = _match.Config.NeedOf(player, NeedKind.DryPlace) != null && storm?.HazardsOf(weather.KnownNumber).Any(hazard => hazard.WetHarmPerMinute > 0) == true ? $" It is worst for {_match.Config.PeopleOf(player)}." : string.Empty;
            string breaks = $"{storm?.NameOf(weather.KnownNumber) ?? "A Storm"} breaks in {ShockText.Clock(weather.SecondsLeft)}";
            Explain(Omen, "The first Omen", storm?.SparesOutside(weather.KnownNumber) == true
                ? $"{breaks}. Nobody needs to go inside: it harms only who and what is on the ground it takes. The Weather panel {KeyText.Of(GameActions.ToggleWeather)} says which ground that is."
                : $"{breaks} and harms everyone outside.{wet} Ring the bell in the Weather panel {KeyText.Of(GameActions.ToggleWeather)}, and they all go in. You have {shelter.Places} places for them. A Shelter has more, and whoever works inside a building is safe there.", HudPanelTable.Weather);
        }

        if (side.Food is { Hungry: > 0 } && mode.People is PeopleRecord people && _match.Definitions.GetFaction(_match.Config.FactionOf(player).Id).NeedFor(NeedKind.Food) is NeedRecord food)
        {
            Explain(Hunger, "The first who is hungry",
                $"The hungry work {Mathf.RoundToInt((1f - people.HungrySpeed) * 100f)}% slower, and nobody new comes, but nobody dies of it. Everybody eats one meal every {people.MealSeconds / 60f:0.#} minutes, at the HQ, a Depot or a Granary. Here a meal is {OneOf(food.Choices.Select(choice => _match.Config.Goods.GetDisplayName(choice.Good)))}.");
        }

        if (side.Tier is SideTierView tier)
        {
            if (_tierBefore is int before && tier.Tier > before)
            {
                Explain(Tier, $"Your first {_match.Config.TierNameOf(player, tier.Tier)}",
                    $"You can have {side.UnitCap} Units now, and the build bar has more to build. Your {_match.Config.PeopleOf(player)} also expect more: their mood {KeyText.Of(GameActions.ToggleMood)} tells what. Select your HQ to see what the next Tier costs. If you lose it, you fall back one Tier.", HudPanelTable.Mood);
            }

            _tierBefore = tier.Tier;
        }
    }

    /// <summary>One of the player's own won't get back to air in time, or has none left.</summary>
    private void HearAir(TickEvent news)
    {
        if (news is not (AirLow or OutOfAir) || _match!.ControlledSeat != news.Side || _match.Config.PlayedEnvironmentRecord.Air is not AirRecord air)
        {
            return;
        }

        string trouble = news is AirLow low ? AirText.Why(low.Trouble) : "One has no air left and loses HP";
        string post = air.OpeningPost is DefinitionId id && _match.Config.Buildings.Find(id) is { AirSupply: { } supply } building
            ? $" Further out build {building.DisplayName}s, which give air while they have {_match.Config.Goods.GetDisplayName(new DefinitionId(supply.Good))}."
            : string.Empty;
        Explain(LowAir, "The first who is out of air",
            $"{trouble}. This world has no air: everyone carries enough for {ShockText.Clock(air.TankSeconds)} and breathes again at your HQ, Depots and homes. They turn back by themselves, unless the way is too long.{post}");
    }

    /// <summary>"Bread, Rations or Berries".</summary>
    private static string OneOf(IEnumerable<string> names) => string.Join(" or ", new[] { string.Join(", ", names.SkipLast(1)), names.Last() }.Where(part => part.Length > 0));
}
