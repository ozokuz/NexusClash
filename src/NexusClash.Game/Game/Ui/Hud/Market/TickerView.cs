using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>The strip of paper with the Market's news, authored in ticker.tscn: the newest on the left, and as many as fit whole.</summary>
public sealed partial class TickerView : Node
{
    private const string NoNews = "Large trades show up here, without a name.";

    [Export] private Control _panel = null!;
    [Export] private Control _strip = null!;
    [Export] private Container _row = null!;
    [Export] private Label _entry = null!;

    private readonly List<Label> _entries = [];
    private MatchController? _match;
    private ValueList<TickerEntry>? _shown;

    public Control Panel => _panel;

    /// <summary>What the strip has room for, newest first.</summary>
    public IReadOnlyList<Label> Entries => _entries;

    public override void _Ready()
    {
        _entries.Add(_entry);
        _strip.Resized += HideWhatDoesNotFit;
    }

    /// <summary>Shows the news of <paramref name="match"/>'s Market from now on; hidden in a match without one.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        _shown = null;
        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        MarketView? market = match?.LastView?.Market;
        UiKit.SetActive(_panel, market != null);
        if (match == null || market == null || market.Ticker.Equals(_shown))
        {
            return;
        }

        _shown = market.Ticker;
        int count = Mathf.Max(_shown.Count, 1);
        while (_entries.Count < count)
        {
            var more = (Label)_entry.Duplicate();
            _row.AddChild(more);
            _entries.Add(more);
        }

        for (int i = 0; i < _entries.Count; i++)
        {
            string text = i < _shown.Count
                ? TickerText.Format(_shown[_shown.Count - 1 - i], match.Config.Goods, match.IsSpectating ? null : match.LocalSide)
                : i == 0 ? NoNews : string.Empty;
            UiKit.SetText(_entries[i], text);
        }

        HideWhatDoesNotFit();
    }

    private void HideWhatDoesNotFit()
    {
        float gap = _row.GetThemeConstant("separation");
        float end = 0f;
        foreach (Label entry in _entries)
        {
            end += entry.GetMinimumSize().X;
            UiKit.SetActive(entry, entry.Text.Length > 0 && end <= _strip.Size.X);
            end += gap;
        }
    }
}
