using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>One page of a <see cref="BuildMenu"/>: what its tab says, and its buildings in the order of their keys.</summary>
public sealed record BuildPage(string Title, IReadOnlyList<DefinitionId> Buildings);

/// <summary>
/// The buildings a Side can place and the keys that pick them. As long as every building has a key of its own there is one page, and in building
/// mode that key picks it. With more of them there are the pages of the Match mode, and the page's key comes first.
/// The build bar and the keyboard both read it, so a building's keys never depend on what the bar shows.
/// </summary>
public sealed class BuildMenu
{
    private BuildMenu(IReadOnlyList<BuildPage> pages) => Pages = pages;

    public IReadOnlyList<BuildPage> Pages { get; }

    public bool HasPages => Pages.Count > 1;

    /// <summary>
    /// The menu of <paramref name="buildable"/>: a page for each of <paramref name="titles"/> with a building on it, which
    /// <paramref name="pageOf"/> tells by its place there; what has none there goes on the first. A page with more buildings than keys goes on in one of its own.
    /// </summary>
    public static BuildMenu Of(IReadOnlyList<DefinitionId> buildable, IReadOnlyList<string> titles, Func<DefinitionId, int> pageOf)
    {
        if (buildable.Count <= GameActions.PickBuilding.Count || titles.Count == 0)
        {
            return OnOnePage(buildable);
        }

        List<BuildPage> pages = [];
        foreach (IGrouping<int, DefinitionId> group in buildable.GroupBy(id => Math.Max(0, pageOf(id))).OrderBy(group => group.Key))
        {
            string title = titles[group.Key];
            int part = 0;
            foreach (DefinitionId[] buildings in group.Chunk(GameActions.PickBuilding.Count))
            {
                part++;
                pages.Add(new BuildPage(part == 1 ? title : $"{title} {part}", buildings));
            }
        }

        return new BuildMenu(pages);
    }

    /// <summary>All of <paramref name="buildable"/> together; those past the last key have none.</summary>
    public static BuildMenu OnOnePage(IReadOnlyList<DefinitionId> buildable) => new([new BuildPage(string.Empty, buildable)]);

    /// <summary>The place in <see cref="Pages"/> of the one with <paramref name="type"/>, or -1.</summary>
    public int PageOf(DefinitionId type)
    {
        for (int i = 0; i < Pages.Count; i++)
        {
            if (Pages[i].Buildings.Contains(type))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The last action that picks <paramref name="type"/>; none when it has none.</summary>
    public GameAction? ActionOf(DefinitionId type) => PageOf(type) is int page and >= 0 ? GameActions.For(type, Pages[page].Buildings, GameActions.PickBuilding) : null;

    /// <summary>The action that opens page <paramref name="page"/>, from 0, in building mode; none past the last.</summary>
    public static GameAction? PageAction(int page) => page >= 0 && page < GameActions.PickBuilding.Count ? GameActions.PickBuilding[page] : null;

    /// <summary>
    /// All the keys that pick <paramref name="type"/> from where the player is in <paramref name="keys"/>, such as "Tab 1" in combat mode, "3 1" in building mode
    /// and "1" with its page open; empty when one of them is missing.
    /// </summary>
    public string LabelOf(DefinitionId type, BuildKeys keys = default)
    {
        int page = PageOf(type);
        List<string> labels = [];
        if (!keys.IsBuilding)
        {
            labels.Add(ControlBindings.Current.Label(GameActions.BuildingMode));
        }

        if (HasPages && keys.OpenPage != page)
        {
            if (keys.OpenPage != null)
            {
                // Out of building mode and back, which closes the page.
                labels.Add(ControlBindings.Current.Label(GameActions.BuildingMode));
                labels.Add(ControlBindings.Current.Label(GameActions.BuildingMode));
            }

            labels.Add(ControlBindings.Current.Label(PageAction(page)));
        }

        labels.Add(ControlBindings.Current.Label(ActionOf(type)));
        return labels.Contains(string.Empty) ? string.Empty : string.Join(' ', labels);
    }
}

/// <summary>What the keys of <see cref="GameActions.PickBuilding"/> do now: nothing in combat mode, open a page, or pick from the one that is open.</summary>
/// <param name="IsBuilding">The player is in building mode.</param>
/// <param name="OpenPage">The page they pick from; null while they pick the page itself, or where there are none.</param>
public readonly record struct BuildKeys(bool IsBuilding, int? OpenPage);
