using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>One page of a <see cref="BuildMenu"/>: what its tab says, and its buildings in the order of their keys.</summary>
public sealed record BuildPage(string Title, IReadOnlyList<DefinitionId> Buildings);

/// <summary>
/// The buildings a Side can place and the keys that pick them. As long as every building has a key of its own there is one page and B, then
/// that key, picks it. With more of them there are the pages of the Match mode, and B, the page's number and the building's key pick it.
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
        if (buildable.Count <= ControlBindings.PickBuilding.Length || titles.Count == 0)
        {
            return OnOnePage(buildable);
        }

        List<BuildPage> pages = [];
        foreach (IGrouping<int, DefinitionId> group in buildable.GroupBy(id => Math.Max(0, pageOf(id))).OrderBy(group => group.Key))
        {
            string title = titles[group.Key];
            int part = 0;
            foreach (DefinitionId[] buildings in group.Chunk(ControlBindings.PickBuilding.Length))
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

    /// <summary>The last key that picks <paramref name="type"/>; none when it has no key.</summary>
    public Key KeyOf(DefinitionId type) => PageOf(type) is int page and >= 0 ? ControlBindings.PickBuildingKey(type, Pages[page].Buildings) : Key.None;

    /// <summary>All the keys that pick <paramref name="type"/>, such as "B 1" or "B 3 1"; empty when it has none.</summary>
    public string LabelOf(DefinitionId type)
    {
        int page = PageOf(type);
        return page < 0 ? string.Empty : ControlBindings.PickBuildingLabel(type, Pages[page].Buildings, HasPages ? page : null);
    }
}
