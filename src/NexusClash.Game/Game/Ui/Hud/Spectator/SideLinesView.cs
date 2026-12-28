using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;
using NexusClash.Systems.FogOfWar;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>
/// What a Spectator always sees of the Sides, authored in side_lines.tscn at the left edge under the buttons: a <see cref="SideLine"/> each, and above them the choice of Fog of war.
/// Minimised, only colours and numbers stay. A click on a line opens <see cref="WatchedSideView"/>. Hidden unless the local player spectates.
/// </summary>
public sealed partial class SideLinesView : Node
{
    /// <summary>What is remembered of it with the layout.</summary>
    private const string Part = "side_lines";

    [Export] private PanelContainer _panel = null!;
    [Export] private OptionButton _fogSwitcher = null!;
    [Export] private Texture2D _fogIcon = null!;
    [Export] private Label _measure = null!;
    [Export] private UiButton _minimiseButton = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _lineScene = null!;
    [Export] private float _width = 196f;
    [Export] private float _shortWidth = 80f;

    private readonly List<SideLine> _lines = [];
    private readonly List<FogView> _fogChoices = [];
    private IReadOnlyList<SideStanding> _standings = [];
    private FogOfWarSystem? _fog;
    private HudPanels? _panels;
    private MatchController? _match;
    private MatchView? _shown;

    /// <summary>Raised by a click on the line of a Side.</summary>
    public event Action<SideId>? Picked;

    /// <summary>The panels, which remember whether it is minimised.</summary>
    public HudPanels Panels
    {
        set
        {
            _panels = value;
            _panels.LayoutChanged += Redraw;
        }
    }

    public PanelContainer Panel => _panel;
    public bool IsShown => _panel.IsVisibleInTree();
    public IReadOnlyList<SideLine> Lines => _lines;
    public OptionButton FogSwitcher => _fogSwitcher;
    public UiButton MinimiseButton => _minimiseButton;
    public IReadOnlyList<string> FogChoiceNames => [.. _fogChoices.Select(view => view.Name)];

    private bool IsMinimised => _panels?.IsPartMinimised(Part) == true;

    public override void _Ready()
    {
        _minimiseButton.Pressed += () =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _panels?.SetPartMinimised(Part, !IsMinimised);
        };
        UiKit.AddTooltip(_minimiseButton, () => new TooltipContent { Title = IsMinimised ? "Show the names" : "Minimise", Body = "Only colours and numbers stay." });
        UiKit.AddTooltip(_fogSwitcher, () => new TooltipContent { Title = "Fog of war", Body = $"Whose sight you share: {(_fog?.SpectatorView ?? FogView.FullReveal).Name}." });
    }

    /// <summary>Shows the Sides of <paramref name="match"/> while it is spectated; hides them otherwise.</summary>
    public void Bind(MatchController match)
    {
        Unbind();
        _panel.Visible = match.IsSpectating;
        if (!match.IsSpectating)
        {
            return;
        }

        _match = match;
        BindFog(match.FogOfWar);
        Refresh();
    }

    public override void _ExitTree()
    {
        if (_panels != null)
        {
            _panels.LayoutChanged -= Redraw;
        }

        Unbind();
    }

    public override void _Process(double delta)
    {
        if (_match != null && IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }
    }

    /// <summary>Redraws the lines from the newest view now.</summary>
    public void Refresh()
    {
        _shown = _match != null && IsInstanceValid(_match) ? _match.LastView : null;
        if (_shown is MatchView view)
        {
            Show(SideStanding.MeasureOf(view), [.. view.Sides.Select(side => SideStanding.Of(view, side))]);
        }
    }

    /// <summary>Shows a line for each of <paramref name="standings"/>, however many there are.</summary>
    /// <param name="measure">What their numbers count.</param>
    public void Show(string measure, IReadOnlyList<SideStanding> standings)
    {
        UiKit.SetText(_measure, measure);
        _standings = standings;
        while (_lines.Count > standings.Count)
        {
            SideLine last = _lines[^1];
            _lines.RemoveAt(_lines.Count - 1);
            _list.RemoveChild(last);
            last.QueueFree();
        }

        while (_lines.Count < standings.Count)
        {
            SideLine line = _lineScene.Instantiate<SideLine>();
            _list.AddChild(line);
            line.Picked += side => Picked?.Invoke(side);
            UiKit.AddTooltip(line, () => new TooltipContent { Title = line.SideName, Body = $"{_measure.Text}: {line.NumberText}. Click for more about this Side, and again to close it." });
            _lines.Add(line);
        }

        Redraw();
    }

    /// <summary>The Side whose details are open; null while they are closed.</summary>
    public SideId? OpenSide
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Redraw();
            }
        }
    }

    /// <summary>Connected to the fog switcher's item_selected in side_lines.tscn.</summary>
    public void SelectFogChoice(long index)
    {
        if (_fog != null && index >= 0 && index < _fogChoices.Count)
        {
            _fog.ShowSpectatorView(_fogChoices[(int)index]);
        }

        DressFogSwitcher();
    }

    private void Redraw()
    {
        bool isShort = IsMinimised;
        _panel.CustomMinimumSize = new Vector2(isShort ? _shortWidth : _width, 0f);
        _minimiseButton.Text = isShort ? "+" : "–";
        UiKit.SetActive(_measure, !isShort);
        for (int i = 0; i < _lines.Count; i++)
        {
            _lines[i].Show(_standings[i], _standings[i].Side == OpenSide, isShort);
        }

        DressFogSwitcher();
    }

    private void BindFog(FogOfWarSystem? fog)
    {
        _fog = fog;
        _fogSwitcher.Clear();
        if (fog == null)
        {
            return;
        }

        foreach (FogView view in fog.SpectatorViewChoices)
        {
            _fogChoices.Add(view);
            _fogSwitcher.AddItem(view.Name);
        }

        fog.SpectatorViewChanged += ShowSelectedView;
        if (fog.SpectatorView != null)
        {
            ShowSelectedView(fog.SpectatorView);
        }
    }

    private void ShowSelectedView(FogView view)
    {
        int index = _fogChoices.IndexOf(view);
        if (index >= 0 && _fogSwitcher.Selected != index)
        {
            _fogSwitcher.Select(index);
        }

        DressFogSwitcher();
    }

    /// <summary>Godot gives the button the text and the picture of its item whenever one is chosen.</summary>
    private void DressFogSwitcher()
    {
        _fogSwitcher.Icon = _fogIcon;
        int chosen = _fogSwitcher.Selected;
        string text = IsMinimised || chosen < 0 || chosen >= _fogChoices.Count ? string.Empty : _fogChoices[chosen].Name;
        if (_fogSwitcher.Text != text)
        {
            _fogSwitcher.Text = text;
        }
    }

    private void Unbind()
    {
        if (_fog != null)
        {
            _fog.SpectatorViewChanged -= ShowSelectedView;
        }

        _fog = null;
        _match = null;
        _shown = null;
        _fogChoices.Clear();
    }
}
