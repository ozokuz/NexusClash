using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>The strip of paper with the Market's news, authored in ticker.tscn: the newest on the left, and as many as fit whole, but always that one. A click on news that somebody may have made up looks into it.</summary>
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

    /// <summary>Whether the strip shows at all in a match with a Market.</summary>
    public bool IsWanted { get; set; } = true;

    /// <summary>Raised with the news the player wants to look into, which a card may have made up.</summary>
    public event Action<TickerEntry>? LookAsked;

    /// <summary>What the strip has room for, newest first.</summary>
    public IReadOnlyList<Label> Entries => _entries;

    public override void _Ready()
    {
        Add(_entry);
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
        UiKit.SetActive(_panel, market != null && IsWanted);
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
            Add(more);
        }

        for (int i = 0; i < _entries.Count; i++)
        {
            string text = i < _shown.Count
                ? TickerText.Format(_shown[_shown.Count - 1 - i], match.Config.Goods, match.IsSpectating ? null : match.LocalSide)
                : i == 0 ? NoNews : string.Empty;
            UiKit.SetText(_entries[i], text);
            // Everything else on the strip lets a click through to the Map.
            bool canLook = !match.IsSpectating && NewsAt(i) is { Subject: not null };
            _entries[i].MouseFilter = canLook ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
            _entries[i].MouseDefaultCursorShape = canLook ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow;
        }

        HideWhatDoesNotFit();
    }

    /// <summary>Asks to look into entry number <paramref name="index"/>, the newest being 0; nothing for news that can only be true.</summary>
    public void LookInto(int index)
    {
        if (_match is { IsSpectating: false } && NewsAt(index) is { Subject: not null } news)
        {
            LookAsked?.Invoke(news);
        }
    }

    private TickerEntry? NewsAt(int index) => _shown is { } news && index < news.Count ? news[news.Count - 1 - index] : null;

    private void Add(Label entry)
    {
        int index = _entries.Count;
        _entries.Add(entry);
        entry.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                LookInto(index);
            }
        };
        UiKit.AddTooltip(entry, () => new TooltipContent { Title = "News", Body = "Click to find out whether somebody made this up. Only a Side in trouble can find out who wrote that about it." });
    }

    private void HideWhatDoesNotFit()
    {
        float gap = _row.GetThemeConstant("separation");
        float end = 0f;
        foreach (Label entry in _entries)
        {
            end += entry.GetMinimumSize().X;
            UiKit.SetActive(entry, entry.Text.Length > 0 && (end <= _strip.Size.X || entry == _entry));
            end += gap;
        }
    }
}
