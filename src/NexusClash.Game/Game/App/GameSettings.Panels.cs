using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.App;

/// <summary>Where the panels of the HUD stand and which are open, for each layout: a Match mode has one for playing and one for watching. Only what differs from the start is kept.</summary>
public sealed partial class GameSettings
{
    private const string PanelsSectionName = "panels";

    private readonly SortedDictionary<string, PanelState> _panels = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, HudPartState> _hudParts = new(StringComparer.Ordinal);

    /// <summary>Raised by <see cref="ResetPanels"/>, so that an open match follows.</summary>
    public event Action? PanelsReset;

    /// <summary>Whether the player changed anything about any panel or part of the HUD.</summary>
    public bool HasPanelLayout
    {
        get { EnsureLoaded(); return _panels.Count + _hudParts.Count > 0; }
    }

    /// <summary>What is remembered of <paramref name="panel"/> in <paramref name="layout"/>; null when it is as at the start.</summary>
    public PanelState? PanelIn(string layout, string panel)
    {
        EnsureLoaded();
        return _panels.TryGetValue(PanelKey(layout, panel), out PanelState state) ? state : null;
    }

    /// <summary>Remembers <paramref name="state"/>, or with null that <paramref name="panel"/> is as at the start.</summary>
    public void SetPanelIn(string layout, string panel, PanelState? state)
    {
        EnsureLoaded();
        string key = PanelKey(layout, panel);
        if (state is PanelState changed)
        {
            _panels[key] = changed;
        }
        else
        {
            _panels.Remove(key);
        }

        Save();
    }

    /// <summary>What is remembered of a <see cref="HudPart"/> in <paramref name="layout"/>.</summary>
    public HudPartState HudPartIn(string layout, string part)
    {
        EnsureLoaded();
        return _hudParts.GetValueOrDefault(PanelKey(layout, part));
    }

    public void SetHudPartIn(string layout, string part, HudPartState state)
    {
        EnsureLoaded();
        string key = PanelKey(layout, part);
        if (state == HudPartState.Usual)
        {
            _hudParts.Remove(key);
        }
        else
        {
            _hudParts[key] = state;
        }

        Save();
    }

    /// <summary>Puts every panel of every layout back as it was at first.</summary>
    public void ResetPanels()
    {
        EnsureLoaded();
        _panels.Clear();
        _hudParts.Clear();
        Save();
        PanelsReset?.Invoke();
        Changed?.Invoke();
    }

    private static string PanelKey(string layout, string panel) => $"{layout}.{panel}";

    private void ReadPanels(ConfigFile cfg)
    {
        _panels.Clear();
        _hudParts.Clear();
        foreach (string key in cfg.HasSection(PanelsSectionName) ? cfg.GetSectionKeys(PanelsSectionName) : [])
        {
            if (cfg.GetValue(PanelsSectionName, key) is not { VariantType: Variant.Type.String } text)
            {
                continue;
            }

            if (HudPart.All.Any(part => key.EndsWith(PanelKey(string.Empty, part), StringComparison.Ordinal)))
            {
                if (HudPart.Read(text.AsString()) is var part and not HudPartState.Usual)
                {
                    _hudParts[key] = part;
                }
            }
            else if (PanelState.TryParse(text.AsString(), out PanelState state))
            {
                _panels[key] = state;
            }
        }
    }

    private void WritePanels(ConfigFile cfg)
    {
        foreach ((string key, PanelState state) in _panels)
        {
            cfg.SetValue(PanelsSectionName, key, state.ToText());
        }

        foreach ((string key, HudPartState state) in _hudParts)
        {
            cfg.SetValue(PanelsSectionName, key, HudPart.ToText(state));
        }
    }
}
