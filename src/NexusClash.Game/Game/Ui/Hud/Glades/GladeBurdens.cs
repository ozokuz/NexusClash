using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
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
        UiKit.SetActive(this, all.Length > 0);
        _does.Clear();
        if (all.Length == 0)
        {
            return;
        }

        SideId? side = match.ControlledSeat;
        UiKit.SetText(_lines, string.Join('\n', all.Select(burden => GladeText.Of(burden, NameOf(burden), side)).GroupBy(line => line).Select(lines => lines.Count() > 1 ? $"{lines.Count()} x {lines.Key}" : lines.Key)));
        if (side is SideId own && input != null)
        {
            foreach (IGrouping<DefinitionId, GladeBurdenView> kind in all.GroupBy(burden => burden.Kind))
            {
                BurdenDefinition? definition = match.Config.FindBurden(kind.Key);
                GladeBurdenView[] home = [.. kind.Where(burden => !burden.At.IsNone && burden.Side == own)];
                GladeBurdenView[] lying = [.. kind.Where(burden => burden.At.IsNone && burden.Carrier.IsNone)];
                if (home.Length > 0 && definition is { Gives.Count: > 0 })
                {
                    // The one that hatches last is missed least.
                    AddButton($"{definition.UseText} ({home.Length})", definition, () => HudOrders.Give(this, match, MatchOrder.UseBurden(own, home[^1].Id)));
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
