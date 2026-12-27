using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.App;

/// <summary>Where the panels of the HUD stand and which are open, for each layout: a Match mode has one for playing and one for watching. Only what differs from the start is kept.</summary>
public sealed partial class GameSettings
{
    private const string PanelsSectionName = "panels";

    private readonly SortedDictionary<string, PanelState> _panels = new(StringComparer.Ordinal);

    /// <summary>Raised by <see cref="ResetPanels"/>, so that an open match follows.</summary>
    public event Action? PanelsReset;

    /// <summary>Whether the player changed anything about any panel.</summary>
    public bool HasPanelLayout
    {
        get { EnsureLoaded(); return _panels.Count > 0; }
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

    /// <summary>Puts every panel of every layout back as it was at first.</summary>
    public void ResetPanels()
    {
        EnsureLoaded();
        _panels.Clear();
        Save();
        PanelsReset?.Invoke();
        Changed?.Invoke();
    }

    private static string PanelKey(string layout, string panel) => $"{layout}.{panel}";

    private void ReadPanels(ConfigFile cfg)
    {
        _panels.Clear();
        foreach (string key in cfg.HasSection(PanelsSectionName) ? cfg.GetSectionKeys(PanelsSectionName) : [])
        {
            if (cfg.GetValue(PanelsSectionName, key) is { VariantType: Variant.Type.String } text && PanelState.TryParse(text.AsString(), out PanelState state))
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
    }
}
