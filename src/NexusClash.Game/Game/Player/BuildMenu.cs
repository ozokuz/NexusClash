using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>One page of a <see cref="BuildMenu"/>: what its tab says, and its buildings in the order of their keys.</summary>
public sealed record BuildPage(string Title, IReadOnlyList<DefinitionId> Buildings);

/// <summary>
/// The buildings a Side can place and the keys that pick them. As long as every building has a key of its own there is one page and the key of the
/// build menu, then that one, picks it. With more of them there are the pages of the Match mode, and that key, the page's and the building's key pick it.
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

    /// <summary>The action that opens page <paramref name="page"/>, from 0, after that of the build menu; none past the last.</summary>
    public static GameAction? PageAction(int page) => page >= 0 && page < GameActions.PickBuilding.Count ? GameActions.PickBuilding[page] : null;

    /// <summary>All the keys that pick <paramref name="type"/>, such as "B 1" or "B 3 1"; empty when one of them is missing.</summary>
    public string LabelOf(DefinitionId type)
    {
        GameAction?[] actions = [GameActions.BuildMenu, .. HasPages ? [PageAction(PageOf(type))] : Array.Empty<GameAction?>(), ActionOf(type)];
        string[] labels = [.. actions.Select(ControlBindings.Current.Label)];
        return labels.Contains(string.Empty) ? string.Empty : string.Join(' ', labels);
    }
}
