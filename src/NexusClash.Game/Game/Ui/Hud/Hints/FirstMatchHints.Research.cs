using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Research;

namespace NexusClash.Ui.Hud.Hints;

/// <summary>The hints of research: the first study, the first Breakthrough, and the first fork as soon as the player could take one of its ways.</summary>
public sealed partial class FirstMatchHints
{
    public const string Study = "study";
    public const string Breakthrough = "breakthrough";
    public const string Fork = "fork";

    private void FollowResearch(MatchView view)
    {
        if (_match!.ControlledSeat is not SideId player || view.SideOf(player) is not { Research.Notes: ResearchNotesView notes } side || _match.TreeOf(player) is not ResearchTree tree)
        {
            return;
        }

        foreach (StudyView study in notes.Studies)
        {
            if (study.IsOpen)
            {
                string goods = GoodsOf(tree[study.Technology]);
                Explain(Study, "Your first study",
                    $"The crew of your {BuildingNameOf(view, study.Building)} learns {_match.Config.TechnologyNameOf(tree[study.Technology].Id)} bit by bit.{goods} Press {KeyText.Of(GameActions.ToggleResearch)} for the tree, where you also say what comes next. The notes lie in that building: if you lose it, you lose them.", HudPanelTable.Research);
            }
        }

        if (OpenFork(tree, notes, side.Progress.Tier) is (int one, int other))
        {
            Explain(Fork, "The first fork",
                $"You can study {_match.Config.TechnologyNameOf(tree[one].Id)} now, or {_match.Config.TechnologyNameOf(tree[other].Id)}, but never both. Whichever you begin with closes the other for the whole match, and all that needs it. Every rival hears which way you went. The tree {KeyText.Of(GameActions.ToggleResearch)} asks before it happens.", HudPanelTable.Research);
        }
    }

    private void HearResearch(TickEvent news)
    {
        if (news is BreakthroughMade made && _match!.ControlledSeat == made.Side && _match.Config.Research is ResearchDefinition rules)
        {
            Explain(Breakthrough, "The first Breakthrough",
                $"What just happened taught your people something: {_match.Config.TechnologyNameOf(made.Technology)} costs {rules.BreakthroughPerMille / 10f:0.#}% less of what is left to pay. Every technology has such a deed. It counts long before you study it, and some of the deeds are accidents. The tree {KeyText.Of(GameActions.ToggleResearch)} says what each one is.", HudPanelTable.Research);
        }
    }

    /// <summary>" At the end it uses up 2 Planks.", or nothing.</summary>
    private string GoodsOf(TechnologyRecord technology)
    {
        List<string> goods = [];
        foreach (GoodAmount each in technology.Goods)
        {
            goods.Add($"{each.Amount} {_match!.Config.Goods.GetDisplayName(each.Good)}");
        }

        return goods.Count == 0 ? string.Empty : $" At the end it uses up {string.Join(" and ", goods)}, which haulers bring.";
    }

    private string BuildingNameOf(MatchView view, EntityId id)
    {
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Id == id)
            {
                return _match!.Config.Buildings.GetDisplayName(building.Definition);
            }
        }

        return "hall";
    }

    /// <summary>The first fork at which a Side could go one way now, with both ways still there.</summary>
    private static (int One, int Other)? OpenFork(ResearchTree tree, ResearchNotesView notes, int tier)
    {
        foreach (int number in ResearchText.Numbers(notes.Shown))
        {
            if (tree.OtherWayOf(number) is int other && notes.Shown.Contains(other) && !notes.Known.Contains(other)
                && TechnologyStatus.Of(tree, notes, tier, number).State == TechnologyState.Open)
            {
                return (number, other);
            }
        }

        return null;
    }
}
