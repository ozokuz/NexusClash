using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Research;

/// <summary>
/// The tree itself, authored in technology_board.tscn: a row for each branch of research and a column for each Tier, two cards high. A Tier is as wide as its fullest branch needs, and all
/// cards are equally wide, so that the whole tree fits without scrolling. Of a rival it shows how many technologies it knows in each place, and those everybody has heard of.
/// </summary>
public sealed partial class TechnologyBoard : Control
{
    private const int CardsHigh = 2;
    private const float HeadWidth = 92f;
    private const float HeadHeight = 20f;
    private const float Gap = 4f;
    private const float TierGap = 12f;
    private const float BranchGap = 8f;
    private const float WidestCard = 210f;
    private const float HighestCard = 48f;

    [Export] private PackedScene _cardScene = null!;

    /// <summary>What the names of the branches and Tiers and the totals of rivals are copies of.</summary>
    [Export] private Label _textTemplate = null!;

    private readonly List<TechnologyCard> _cards = [];
    private readonly List<Label> _texts = [];
    private int _shownTexts;

    /// <summary>Raised with the number of the technology whose card was clicked.</summary>
    public event Action<int>? Picked;

    public IReadOnlyList<TechnologyCard> Cards => [.. _cards.Where(card => card.Visible)];
    public IEnumerable<string> Texts => _texts.Where(text => text.Visible).Select(text => text.Text);

    private static ResearchBranch[] Branches { get; } = Enum.GetValues<ResearchBranch>();

    /// <summary>Shows what the viewer knows of the research of <paramref name="side"/>, with technology <paramref name="picked"/> picked.</summary>
    public void ShowTree(MatchConfig config, ResearchTree tree, SideView side, int tiers, int? picked)
    {
        ResearchView research = side.Research!;
        ResearchNotesView? notes = research.Notes;
        TechnologySet shown = notes?.Shown ?? research.Heard;
        TechnologySet needed = picked is int number && notes != null ? tree.NeedsOf(number, shown) : default;
        List<int>[,] places = new List<int>[Branches.Length, tiers];
        int[] widths = new int[tiers];
        for (int branch = 0; branch < Branches.Length; branch++)
        {
            for (int tier = 0; tier < tiers; tier++)
            {
                places[branch, tier] = [.. ResearchText.Numbers(shown).Where(each => tree[each].Branch == Branches[branch] && tree[each].Tier == tier)];
                int slots = places[branch, tier].Count + (notes == null ? 1 : 0);
                widths[tier] = Mathf.Max(Mathf.Max(widths[tier], 1), (slots + CardsHigh - 1) / CardsHigh);
            }
        }

        int columns = widths.Sum();
        float cardWidth = Mathf.Min(WidestCard, Mathf.Floor((Size.X - HeadWidth - (TierGap * (tiers - 1)) - (Gap * (columns - tiers))) / columns));
        float cardHeight = Mathf.Min(HighestCard, Mathf.Floor(((Size.Y - HeadHeight - (BranchGap * (Branches.Length - 1))) / Branches.Length - Gap) / CardsHigh));
        float rowHeight = (cardHeight * CardsHigh) + Gap;
        _shownTexts = 0;
        int cards = 0;
        for (int branch = 0; branch < Branches.Length; branch++)
        {
            float top = HeadHeight + (branch * (rowHeight + BranchGap));
            Write(Branches[branch].ToString(), new Rect2(0f, top, HeadWidth, 20f), UiTextStyle.SmallBold);
            int known = Enumerable.Range(0, tiers).Sum(tier => research.TotalOf(Branches[branch], tier));
            int all = Enumerable.Range(0, tiers).Sum(tier => places[branch, tier].Count);
            Write(notes == null ? $"{known} known" : all == 0 ? "–" : $"{known} of {all}", new Rect2(0f, top + 20f, HeadWidth, 20f), UiTextStyle.SmallMuted);
        }

        float left = HeadWidth;
        int firstColumn = 0;
        for (int tier = 0; tier < tiers; tier++)
        {
            float width = (widths[tier] * (cardWidth + Gap)) - Gap;
            Write(config.TierNameOf(side.Side, tier), new Rect2(left, 0f, width, HeadHeight), side.Progress.Tier >= tier ? UiTextStyle.SmallBold : UiTextStyle.SmallMuted);
            for (int branch = 0; branch < Branches.Length; branch++)
            {
                float top = HeadHeight + (branch * (rowHeight + BranchGap));
                int slot = 0;
                if (notes == null)
                {
                    int total = research.TotalOf(Branches[branch], tier);
                    Write(total == 0 ? "–" : $"{total} known", new Rect2(left, top, cardWidth, cardHeight), total == 0 ? UiTextStyle.SmallDim : UiTextStyle.SmallBoldAmber);
                    slot++;
                }

                foreach (int each in places[branch, tier])
                {
                    Vector2I spot = new(slot / CardsHigh, slot % CardsHigh);
                    TechnologyCard card = CardAt(cards++);
                    card.Number = each;
                    card.Spot = new Vector2I(firstColumn + spot.X, (branch * CardsHigh) + spot.Y);
                    card.Position = new Vector2(left + (spot.X * (cardWidth + Gap)), top + (spot.Y * (cardHeight + Gap)));
                    card.Size = new Vector2(cardWidth, cardHeight);
                    DefinitionId id = tree[each].Id;
                    TechnologyStatus? status = notes == null ? null : TechnologyStatus.Of(tree, notes, side.Progress.Tier, each);
                    card.ShowTechnology(config.TechnologyOf(id), config.TechnologyNameOf(id), status, each == picked, needed.Contains(each));
                    slot++;
                }
            }

            left += width + TierGap;
            firstColumn += widths[tier];
        }

        for (int i = 0; i < _cards.Count; i++)
        {
            UiKit.SetActive(_cards[i], i < cards);
        }

        for (int i = _shownTexts; i < _texts.Count; i++)
        {
            UiKit.SetActive(_texts[i], false);
        }
    }

    /// <summary>The number of the technology next to <paramref name="number"/> in the direction of <paramref name="step"/>, or its own at the edge. Left and right stay in the branch.</summary>
    public int NextTo(int number, Vector2I step)
    {
        TechnologyCard? from = _cards.Find(card => card.Visible && card.Number == number);
        if (from == null)
        {
            return number;
        }

        TechnologyCard? next = null;
        int nearest = int.MaxValue;
        foreach (TechnologyCard card in _cards)
        {
            Vector2I away = card.Spot - from.Spot;
            int ahead = (away.X * step.X) + (away.Y * step.Y);
            bool isOtherBranch = step.X != 0 && card.Spot.Y / CardsHigh != from.Spot.Y / CardsHigh;
            int aside = Mathf.Abs(step.X != 0 ? away.Y : away.X);
            int distance = step.X != 0 ? (ahead * CardsHigh) + aside : (ahead * TechnologySet.Most) + aside;
            if (card.Visible && ahead > 0 && !isOtherBranch && distance < nearest)
            {
                (next, nearest) = (card, distance);
            }
        }

        return next?.Number ?? number;
    }

    private void Write(string text, Rect2 at, UiTextStyle style)
    {
        while (_texts.Count <= _shownTexts)
        {
            var added = (Label)_textTemplate.Duplicate();
            AddChild(added);
            _texts.Add(added);
        }

        Label label = _texts[_shownTexts++];
        UiKit.SetActive(label, true);
        UiKit.SetText(label, text);
        label.ThemeTypeVariation = style.Variation;
        (label.Position, label.Size) = (at.Position, at.Size);
    }

    private TechnologyCard CardAt(int index)
    {
        while (_cards.Count <= index)
        {
            TechnologyCard added = _cardScene.Instantiate<TechnologyCard>();
            AddChild(added);
            added.Pressed += () => Picked?.Invoke(added.Number);
            _cards.Add(added);
        }

        return _cards[index];
    }
}
