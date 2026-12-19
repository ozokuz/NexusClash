using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The one way the UI writes amounts of goods, authored in ui_cost_row.tscn: an icon and a
/// number per good, in GoodCatalog.All order. Amounts the Stockpile can't cover read as short
/// (red). As a recipe it ends in an arrow and the output.
/// </summary>
public sealed partial class UiCostRow : HBoxContainer
{
    public const int DefaultFontSize = 12;
    public const float DefaultIconSize = 13f;

    [Export] private TextureRect arrow = null!;
    [Export] private UiCostEntry output = null!;
    [Export] private float iconSize = DefaultIconSize;
    [Export] private int fontSize = DefaultFontSize;

    private readonly Dictionary<GoodType, UiCostEntry> entries = new();
    private readonly HashSet<GoodType> shortGoods = new();
    private UiCostAmountState textState = UiCostAmountState.Normal;
    private GoodType outputGood;

    public bool ShowZeros { get; set; }

    public bool HasOutput => output.Visible;
    public GoodType OutputGood => outputGood;
    public string OutputAmountText => output.Amount.Text;

    public bool IsShown(GoodType good) => Entries.TryGetValue(good, out UiCostEntry? entry) && entry.Visible;
    public bool IsShort(GoodType good) => IsShown(good) && shortGoods.Contains(good);
    public string AmountText(GoodType good) => Entries.TryGetValue(good, out UiCostEntry? entry) ? entry.Amount.Text : string.Empty;
    public Color AmountColor(GoodType good) => Entries.TryGetValue(good, out UiCostEntry? entry) ? entry.AmountColor : Colors.Transparent;
    public TextureRect? IconOf(GoodType good) => Entries.TryGetValue(good, out UiCostEntry? entry) ? entry.Icon : null;

    private Dictionary<GoodType, UiCostEntry> Entries
    {
        get
        {
            if (entries.Count == 0)
            {
                foreach (Node child in GetChildren())
                {
                    if (child is UiCostEntry entry && entry != output)
                    {
                        entries[entry.Good] = entry;
                    }
                }
            }

            return entries;
        }
    }

    /// <summary>Applies the authored icon and font sizes.</summary>
    public override void _Ready()
    {
        Configure(iconSize, fontSize);
    }

    /// <summary>Sizes the icons and picks the amount font size (12, 13 or 14).</summary>
    public void Configure(float amountIconSize, int amountFontSize)
    {
        iconSize = amountIconSize;
        fontSize = amountFontSize;
        AddThemeConstantOverride("separation", Mathf.RoundToInt(iconSize * 0.55f));
        foreach (UiCostEntry entry in Entries.Values)
        {
            entry.SetIconSize(iconSize);
        }

        arrow.CustomMinimumSize = new Vector2(iconSize, iconSize);
        output.SetIconSize(iconSize);
        ApplyStates();
    }

    /// <summary>Normal or muted amounts (an unaffordable build card reads muted); short amounts stay red.</summary>
    public void SetTextState(UiCostAmountState state)
    {
        textState = state;
        ApplyStates();
    }

    public void SetCost(GoodAmounts cost, GoodAmounts? available = null)
    {
        shortGoods.Clear();
        for (int i = 0; i < GoodCatalog.All.Length; i++)
        {
            GoodType good = GoodCatalog.All[i];
            UiCostEntry entry = Entries[good];
            int amount = cost.Get(good);
            bool shown = amount > 0 || ShowZeros;
            UiKit.SetActive(entry, shown);
            UiKit.SetText(entry.Amount, amount.ToString());
            if (shown && available.HasValue && available.Value.Get(good) < amount)
            {
                shortGoods.Add(good);
            }
        }

        ApplyStates();
        UiKit.SetActive(arrow, false);
        UiKit.SetActive(output, false);
    }

    public void SetRecipe(GoodAmounts input, GoodType outGood, int outputAmount, GoodAmounts? available = null)
    {
        SetCost(input, available);
        outputGood = outGood;
        output.Icon.Texture = UiIcons.Good(outGood);
        UiKit.SetText(output.Amount, outputAmount.ToString());
        UiKit.SetActive(arrow, true);
        UiKit.SetActive(output, true);
    }

    private void ApplyStates()
    {
        foreach (KeyValuePair<GoodType, UiCostEntry> pair in Entries)
        {
            UiCostAmountState state = shortGoods.Contains(pair.Key) ? UiCostAmountState.Short : textState;
            pair.Value.SetAmountVariation(UiStyles.CostAmount(fontSize, state));
        }

        output.SetAmountVariation(UiStyles.CostAmount(fontSize, textState));
    }
}
