using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Glades;
using NexusClash.Glades.Relics;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Glades;

/// <summary>What was carried out of a Glade, on its <see cref="GladeCard"/>: where each thing is, and buttons to bring one home or to use one that lies there. Authored in glade_card.tscn.</summary>
public sealed partial class GladeBurdens : VBoxContainer
{
    [Export] private Label _lines = null!;
    [Export] private Container _buttons = null!;
    [Export] private PackedScene _buttonScene = null!;

    private readonly List<UiButton> _shown = [];
    private readonly List<Action> _does = [];

    public string Text => Visible ? _lines.Text : string.Empty;
    public IEnumerable<UiButton> Buttons => _shown.Where(button => button.Visible);

    public void Show(GladeView glade, GladeDefinition? inside, MatchController match, HumanPlayerInput? input)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(match);
        GladeBurdenView[] all = inside == null ? [] : [.. match.LastView!.Glades!.Burdens.Where(burden => burden.Glade == glade.Id)];
        SideId? side = match.ControlledSeat;
        string court = inside?.IsCourt == true && glade.Content is { IsOver: false } ? CourtText(match.LastView!.Glades!) : string.Empty;
        UiKit.SetActive(this, all.Length > 0 || court.Length > 0);
        _does.Clear();
        if (!Visible)
        {
            return;
        }

        UiKit.SetText(_lines, string.Join('\n', all.Select(burden => GladeText.Of(burden, NameOf(burden), side)).GroupBy(line => line).Select(lines => lines.Count() > 1 ? $"{lines.Count()} x {lines.Key}" : lines.Key).Append(court).Where(line => line.Length > 0)));
        if (side is SideId own && input != null)
        {
            if (court.Length > 0 && match.LastView!.Glades is { ChairSeconds: 0f, TruceSeconds: 0f })
            {
                AddButton("Forbid all attacks", null, () => HudOrders.Give(this, match, MatchOrder.CallTruce(own)));
            }

            foreach (IGrouping<DefinitionId, GladeBurdenView> kind in all.GroupBy(burden => burden.Kind))
            {
                BurdenDefinition? definition = match.Config.FindBurden(kind.Key);
                GladeBurdenView[] home = [.. kind.Where(burden => !burden.At.IsNone && burden.Side == own)];
                GladeBurdenView[] lying = [.. kind.Where(burden => burden.At.IsNone && burden.Carrier.IsNone && !burden.IsFetched)];
                if (home.Length > 0 && definition is { Gives.Count: > 0 })
                {
                    // The one that hatches last is missed least.
                    AddButton($"{definition.UseText} ({home.Length})", definition, () => HudOrders.Give(this, match, MatchOrder.UseBurden(own, home[^1].Id)));
                }

                if (definition?.Relic is RelicDefinition relic)
                {
                    AddRelicButtons(kind.First(), definition, relic, own, match, input);
                }

                if (lying.Length > 0)
                {
                    AddButton($"Carry home ({lying.Length})", definition, () => input.CarryHome(lying[0].Id));
                }
            }
        }

        for (int i = _does.Count; i < _shown.Count; i++)
        {
            UiKit.SetActive(_shown[i], false);
        }

        string NameOf(GladeBurdenView burden) => match.Config.FindBurden(burden.Kind)?.DisplayName ?? burden.Kind.Value;
    }

    /// <summary>What one can do about a Relic at a building: put its own up for sale, buy one, or have a selected Worker steal it.</summary>
    private void AddRelicButtons(GladeBurdenView burden, BurdenDefinition definition, RelicDefinition relic, SideId own, MatchController match, HumanPlayerInput input)
    {
        if (burden.At.IsNone)
        {
            return;
        }

        if (burden.Side == own && burden.IsAtWork && Array.Exists(relic.Powers, power => power is StopTimeDefinition or PlayOnGoodDefinition))
        {
            AddButton(burden.RestSeconds > 0f ? $"Use it again in {ShockText.Clock(burden.RestSeconds)}" : definition.UseText, definition, () => input.AimRelic(burden.Id));
        }

        bool isTraded = match.Config.GladesPlayed?.Survey != null;
        if (burden.Side == own && isTraded)
        {
            AddButton(burden.IsForSale ? "Keep it" : $"Offer for {relic.SalePrice} Credits", definition, () => HudOrders.Give(this, match, MatchOrder.OfferRelic(own, burden.Id, !burden.IsForSale)));
        }
        else if (burden.Side != own && burden.IsForSale)
        {
            AddButton($"Buy for {relic.SalePrice} Credits", definition, () => HudOrders.Give(this, match, MatchOrder.BuyRelic(own, burden.Id)));
        }
        else if (burden.Side != own && !isTraded && !match.AreAllies(own, burden.Side))
        {
            AddButton($"Steal it ({relic.StealSeconds} s)", definition, () => input.CarryHome(burden.Id));
        }

        if (relic.WrapSeconds > 0 && !isTraded && !burden.IsWrapped)
        {
            string price = relic.WrapPrice is GladePriceDefinition wrap ? $"{match.Config.Goods.Format([new GoodAmount(new DefinitionId(wrap.Good), wrap.Amount)])}, " : string.Empty;
            AddButton(match.AreAllies(own, burden.Side) ? "Look at it" : $"Wrap it up ({price}{relic.WrapSeconds} s)", definition, () => input.WrapRelic(burden.Id));
        }
    }

    private static string CourtText(GladesView glades)
    {
        string accused = string.Join(", ", glades.Cases.Select(found => SideNames.Of(found.By)));
        return string.Join('\n', new[]
        {
            glades.TruceSeconds > 0f ? $"All attacks are forbidden: {ShockText.Clock(glades.TruceSeconds)}" : string.Empty,
            accused.Length > 0 ? $"You can bring a case against {accused}" : string.Empty,
            glades.ChairSeconds is float rest and > 0f ? $"Your one in the chair may forbid attacks again in {ShockText.Clock(rest)}" : string.Empty,
            glades.ChairSeconds is 0f ? "One of yours sits in the chair" : string.Empty,
        }.Where(line => line.Length > 0));
    }

    private void AddButton(string text, BurdenDefinition? definition, Action does)
    {
        int number = _does.Count;
        _does.Add(does);
        if (number == _shown.Count)
        {
            UiButton made = _buttonScene.Instantiate<UiButton>();
            _buttons.AddChild(made);
            made.Pressed += () => OnPressed(number);
            _shown.Add(made);
        }

        UiButton button = _shown[number];
        button.Text = text;
        UiKit.SetActive(button, true);
        if (definition != null)
        {
            UiKit.AddTooltip(button, new TooltipContent { Title = definition.DisplayName, Body = definition.Describe() });
        }
    }

    private void OnPressed(int number)
    {
        if (number < _does.Count)
        {
            _does[number]();
        }
    }
}
