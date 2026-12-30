using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The one way the UI writes amounts of goods, authored in ui_cost_row.tscn: an icon and a
/// number (ui_cost_entry.tscn) for each Good it has an amount of, in display order. Amounts the Stockpile can't cover read as short
/// (red). As a recipe it ends in an arrow and the outputs.
/// </summary>
public sealed partial class UiCostRow : HBoxContainer
{
    public const int DefaultFontSize = 12;
    public const float DefaultIconSize = 13f;
    private const float DefaultGap = 0.55f;

    [Export] private PackedScene _entryScene = null!;
    [Export] private TextureRect _arrow = null!;
    [Export] private UiCostEntry _output = null!;
    [Export] private float _iconSize = DefaultIconSize;
    [Export] private int _fontSize = DefaultFontSize;

    /// <summary>The entries made so far, each when an amount of its Good was first shown.</summary>
    private readonly Dictionary<DefinitionId, UiCostEntry> _entries = new();
    /// <summary>Entries for the outputs of a recipe after its first, made when one first needs them.</summary>
    private readonly List<UiCostEntry> _byProducts = [];
    private readonly HashSet<DefinitionId> _shortGoods = new();
    private MatchGoods? _goods;
    private UiCostAmountState _textState = UiCostAmountState.Normal;

    /// <summary>The Goods that show even when there are none of them.</summary>
    public IReadOnlyCollection<DefinitionId> ShownAtZero { get; set; } = [];

    public bool HasOutput => _output.Visible;
    public DefinitionId OutputGood => _output.Good;
    public string OutputAmountText => _output.Amount.Text;

    /// <summary>What is shown after the first output, by Good and amount.</summary>
    public IEnumerable<(DefinitionId Good, string Amount)> ByProducts => _byProducts.Where(entry => entry.Visible).Select(entry => (entry.Good, entry.Amount.Text));

    public bool IsShown(DefinitionId good) => _entries.TryGetValue(good, out UiCostEntry? entry) && entry.Visible;
    public bool IsShort(DefinitionId good) => IsShown(good) && _shortGoods.Contains(good);
    public string AmountText(DefinitionId good) => _entries.TryGetValue(good, out UiCostEntry? entry) ? entry.Amount.Text : string.Empty;
    public Color AmountColor(DefinitionId good) => _entries.TryGetValue(good, out UiCostEntry? entry) ? entry.AmountColor : Colors.Transparent;
    public TextureRect? IconOf(DefinitionId good) => _entries.TryGetValue(good, out UiCostEntry? entry) ? entry.Icon : null;

    /// <summary>The Goods the row can show: the shipped ones until a match's are given.</summary>
    private MatchGoods Goods => _goods ??= MatchGoods.Shipped;

    /// <summary>Applies the authored icon and font sizes.</summary>
    public override void _Ready()
    {
        Configure(_iconSize, _fontSize);
    }

    /// <summary>Sizes the icons, picks the amount font size (10, 12 or 14), and keeps the amounts <paramref name="gap"/> of an icon apart.</summary>
    public void Configure(float amountIconSize, int amountFontSize, float gap = DefaultGap)
    {
        _iconSize = amountIconSize;
        _fontSize = amountFontSize;
        AddThemeConstantOverride("separation", Mathf.RoundToInt(_iconSize * gap));
        foreach (UiCostEntry entry in _entries.Values)
        {
            entry.SetIconSize(_iconSize);
        }

        _arrow.CustomMinimumSize = new Vector2(_iconSize, _iconSize);
        _output.SetIconSize(_iconSize);
        foreach (UiCostEntry entry in _byProducts)
        {
            entry.SetIconSize(_iconSize);
        }

        ApplyStates();
    }

    /// <summary>Normal or muted amounts (an unaffordable build card reads muted); short amounts stay red.</summary>
    public void SetTextState(UiCostAmountState state)
    {
        _textState = state;
        ApplyStates();
    }

    /// <param name="cost">The amounts to show.</param>
    /// <param name="available">What there is to pay with; null leaves every amount unmarked.</param>
    /// <param name="goods">The Goods of the match the cost is from; null keeps those the row has.</param>
    public void SetCost(GoodAmounts cost, GoodAmounts? available = null, MatchGoods? goods = null)
    {
        UseGoods(goods);
        _shortGoods.Clear();
        int before = 0;
        foreach (DefinitionId good in Goods.ButPapers.Concat(MatchGoods.PapersIn(cost)))
        {
            int amount = cost[good];
            bool shown = amount > 0 || ShownAtZero.Contains(good);
            if (!_entries.TryGetValue(good, out UiCostEntry? entry))
            {
                if (!shown)
                {
                    continue;
                }

                entry = AddEntry(good, before);
            }

            before++;
            UiKit.SetActive(entry, shown);
            UiKit.SetText(entry.Amount, amount.ToString());
            if (shown && available.HasValue && available.Value[good] < amount)
            {
                _shortGoods.Add(good);
            }
        }

        ApplyStates();
        UiKit.SetActive(_arrow, false);
        UiKit.SetActive(_output, false);
        foreach (UiCostEntry entry in _byProducts)
        {
            UiKit.SetActive(entry, false);
        }
    }

    /// <summary>Shows <paramref name="inputs"/>, an arrow and <paramref name="outputs"/> in their own order; a fire has no outputs and gets no arrow. See <see cref="SetCost"/> for the rest.</summary>
    public void SetRecipe(GoodAmounts inputs, GoodAmounts outputs, GoodAmounts? available = null, MatchGoods? goods = null)
    {
        SetCost(inputs, available, goods);
        UiKit.SetActive(_arrow, !outputs.IsEmpty);
        for (int i = 0; i < outputs.Count; i++)
        {
            if (i > _byProducts.Count)
            {
                UiCostEntry added = _entryScene.Instantiate<UiCostEntry>();
                added.Name = $"ByProduct{i}";
                AddChild(added);
                added.SetIconSize(_iconSize);
                added.SetAmountVariation(UiStyles.CostAmount(_fontSize, _textState));
                _byProducts.Add(added);
            }

            UiCostEntry entry = i == 0 ? _output : _byProducts[i - 1];
            entry.ShowGood(outputs[i].Good, Goods.GetIcon(outputs[i].Good));
            UiKit.SetText(entry.Amount, outputs[i].Amount.ToString());
            UiKit.SetActive(entry, true);
        }
    }

    /// <summary>Makes the entry of <paramref name="good"/>, behind the <paramref name="before"/> entries of the Goods before it.</summary>
    private UiCostEntry AddEntry(DefinitionId good, int before)
    {
        UiCostEntry entry = _entryScene.Instantiate<UiCostEntry>();
        entry.Name = $"Cost_{good.Value.ToPascalCase()}";
        entry.ShowGood(good, Goods.GetIcon(good));
        AddChild(entry);
        MoveChild(entry, before);
        entry.SetIconSize(_iconSize);
        _entries.Add(good, entry);
        return entry;
    }

    /// <summary>Drops the entries of another match's Goods.</summary>
    private void UseGoods(MatchGoods? goods)
    {
        if (goods == null || ReferenceEquals(goods, _goods))
        {
            return;
        }

        foreach (UiCostEntry entry in _entries.Values)
        {
            RemoveChild(entry);
            entry.QueueFree();
        }

        _entries.Clear();
        _goods = goods;
    }

    private void ApplyStates()
    {
        foreach (KeyValuePair<DefinitionId, UiCostEntry> pair in _entries)
        {
            UiCostAmountState state = _shortGoods.Contains(pair.Key) ? UiCostAmountState.Short : _textState;
            pair.Value.SetAmountVariation(UiStyles.CostAmount(_fontSize, state));
        }

        _output.SetAmountVariation(UiStyles.CostAmount(_fontSize, _textState));
        foreach (UiCostEntry entry in _byProducts)
        {
            entry.SetAmountVariation(UiStyles.CostAmount(_fontSize, _textState));
        }
    }
}
