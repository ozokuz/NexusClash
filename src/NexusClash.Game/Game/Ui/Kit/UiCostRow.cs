using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The one way the UI writes amounts of goods, authored in ui_cost_row.tscn: an icon and a
/// number (ui_cost_entry.tscn) for each Good of the match, in display order. Amounts the Stockpile can't cover read as short
/// (red). As a recipe it ends in an arrow and the output.
/// </summary>
public sealed partial class UiCostRow : HBoxContainer
{
    public const int DefaultFontSize = 12;
    public const float DefaultIconSize = 13f;

    [Export] private PackedScene _entryScene = null!;
    [Export] private TextureRect _arrow = null!;
    [Export] private UiCostEntry _output = null!;
    [Export] private float _iconSize = DefaultIconSize;
    [Export] private int _fontSize = DefaultFontSize;

    private readonly Dictionary<DefinitionId, UiCostEntry> _entries = new();
    private readonly HashSet<DefinitionId> _shortGoods = new();
    private MatchGoods? _goods;
    private UiCostAmountState _textState = UiCostAmountState.Normal;

    public bool ShowZeros { get; set; }

    public bool HasOutput => _output.Visible;
    public DefinitionId OutputGood => _output.Good;
    public string OutputAmountText => _output.Amount.Text;

    public bool IsShown(DefinitionId good) => Entries.TryGetValue(good, out UiCostEntry? entry) && entry.Visible;
    public bool IsShort(DefinitionId good) => IsShown(good) && _shortGoods.Contains(good);
    public string AmountText(DefinitionId good) => Entries.TryGetValue(good, out UiCostEntry? entry) ? entry.Amount.Text : string.Empty;
    public Color AmountColor(DefinitionId good) => Entries.TryGetValue(good, out UiCostEntry? entry) ? entry.AmountColor : Colors.Transparent;
    public TextureRect? IconOf(DefinitionId good) => Entries.TryGetValue(good, out UiCostEntry? entry) ? entry.Icon : null;

    /// <summary>The Goods the row has entries for: the shipped ones until a match's are given.</summary>
    private MatchGoods Goods => _goods ??= MatchGoods.Shipped;

    private Dictionary<DefinitionId, UiCostEntry> Entries
    {
        get
        {
            if (_entries.Count == 0)
            {
                foreach (DefinitionId good in Goods.All)
                {
                    UiCostEntry entry = _entryScene.Instantiate<UiCostEntry>();
                    entry.Name = $"Cost_{good.Value.ToPascalCase()}";
                    entry.ShowGood(good, Goods.GetIcon(good));
                    AddChild(entry);
                    MoveChild(entry, _entries.Count);
                    _entries.Add(good, entry);
                }
            }

            return _entries;
        }
    }

    /// <summary>Applies the authored icon and font sizes.</summary>
    public override void _Ready()
    {
        Configure(_iconSize, _fontSize);
    }

    /// <summary>Sizes the icons and picks the amount font size (12, 13 or 14).</summary>
    public void Configure(float amountIconSize, int amountFontSize)
    {
        _iconSize = amountIconSize;
        _fontSize = amountFontSize;
        AddThemeConstantOverride("separation", Mathf.RoundToInt(_iconSize * 0.55f));
        foreach (UiCostEntry entry in Entries.Values)
        {
            entry.SetIconSize(_iconSize);
        }

        _arrow.CustomMinimumSize = new Vector2(_iconSize, _iconSize);
        _output.SetIconSize(_iconSize);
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
        foreach ((DefinitionId good, UiCostEntry entry) in Entries)
        {
            int amount = cost[good];
            bool shown = amount > 0 || ShowZeros;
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
    }

    public void SetRecipe(GoodAmounts input, DefinitionId outGood, int outputAmount, GoodAmounts? available = null, MatchGoods? goods = null)
    {
        SetCost(input, available, goods);
        _output.ShowGood(outGood, Goods.GetIcon(outGood));
        UiKit.SetText(_output.Amount, outputAmount.ToString());
        UiKit.SetActive(_arrow, true);
        UiKit.SetActive(_output, true);
    }

    /// <summary>Makes the entries anew for the Goods of another match.</summary>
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
        foreach (UiCostEntry entry in Entries.Values)
        {
            entry.SetIconSize(_iconSize);
        }
    }

    private void ApplyStates()
    {
        foreach (KeyValuePair<DefinitionId, UiCostEntry> pair in Entries)
        {
            UiCostAmountState state = _shortGoods.Contains(pair.Key) ? UiCostAmountState.Short : _textState;
            pair.Value.SetAmountVariation(UiStyles.CostAmount(_fontSize, state));
        }

        _output.SetAmountVariation(UiStyles.CostAmount(_fontSize, _textState));
    }
}
