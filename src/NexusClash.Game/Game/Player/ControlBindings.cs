using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;

namespace NexusClash.Player;

/// <summary>What became of binding something to an action.</summary>
public enum BindOutcome
{
    /// <summary>It does that action from now on.</summary>
    Bound,

    /// <summary>It always does something else, such as Escape: no action can have it.</summary>
    Fixed,

    /// <summary>The action has to be held, and the wheel can't be.</summary>
    CantBeHeld,

    /// <summary>It does another action that can be active at the same time.</summary>
    Taken,
}

/// <summary>
/// What does each of the <see cref="GameActions"/> on this machine: the defaults and the player's own choices. All input asks here, and all text
/// that names a key gets its label here. Two actions that can be active at the same time never share a binding.
/// </summary>
public sealed class ControlBindings
{
    private static readonly ControlBindings _defaults = new();

    private readonly Dictionary<GameAction, Binding[]> _bindings = GameActions.All.ToDictionary(action => action, action => action.Defaults.ToArray());

    /// <summary>Raised after any binding changed, so that what shows a key shows the new one.</summary>
    public event Action? Changed;

    /// <summary>The player's, as <see cref="GameSettings"/> keeps them.</summary>
    public static ControlBindings Current => GameSettings.From(null)?.Bindings ?? _defaults;

    /// <summary>What does <paramref name="action"/>, the one to show first; none when the player took it away.</summary>
    public IReadOnlyList<Binding> Of(GameAction action) => _bindings[action];

    public bool IsDefault(GameAction action) => _bindings[action].SequenceEqual(action.Defaults);

    public bool Has(GameAction action, Binding binding) => Array.IndexOf(_bindings[action], binding) >= 0;

    /// <summary>The place of the one of <paramref name="actions"/> that <paramref name="binding"/> does, or -1.</summary>
    public int IndexIn(IReadOnlyList<GameAction> actions, Binding binding)
    {
        for (int i = 0; i < actions.Count; i++)
        {
            if (Has(actions[i], binding))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Whether <paramref name="input"/> presses <paramref name="action"/>; a key that repeats while it is down counts only <paramref name="orRepeats"/>.</summary>
    public bool IsPress(GameAction action, InputEvent input, bool orRepeats = false) =>
        input.IsPressed() && (orRepeats || !input.IsEcho()) && Has(action, Binding.Of(input));

    /// <summary>Whether <paramref name="action"/> is held down: at <paramref name="input"/> when there is one, or else now.</summary>
    public bool IsHeld(GameAction action, InputEvent? input = null)
    {
        foreach (Binding binding in _bindings[action])
        {
            if (binding.IsDown(input))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>-1, 0 or 1 for which of two opposite actions is held.</summary>
    public float Axis(GameAction negative, GameAction positive) => (IsHeld(positive) ? 1f : 0f) - (IsHeld(negative) ? 1f : 0f);

    /// <summary>What is printed on what does <paramref name="action"/>, on the first when there are several; empty for none.</summary>
    public string Label(GameAction? action) => action != null && _bindings[action] is [Binding first, ..] ? first.Label : string.Empty;

    /// <summary>The other actions that <paramref name="binding"/> does and that can be active together with <paramref name="action"/>.</summary>
    public IReadOnlyList<GameAction> Collisions(GameAction action, Binding binding) =>
        [.. GameActions.All.Where(other => other != action && Has(other, binding) && InputContexts.CanCoincide(action.Context, other.Context))];

    /// <summary>What <see cref="Set"/> would answer to <paramref name="binding"/> for <paramref name="action"/>.</summary>
    public BindOutcome Check(GameAction action, Binding binding) =>
        IsFixed(action, binding) ? BindOutcome.Fixed
        : action.IsHeld && binding.IsWheel ? BindOutcome.CantBeHeld
        : Collisions(action, binding).Count > 0 ? BindOutcome.Taken
        : BindOutcome.Bound;

    /// <summary>
    /// Makes <paramref name="bindings"/>, or nothing at all when it is empty, do <paramref name="action"/>. One that does another action too changes nothing and gives
    /// <see cref="BindOutcome.Taken"/>, unless this <paramref name="takesFromOthers"/>: then those lose it.
    /// </summary>
    public BindOutcome Set(GameAction action, IReadOnlyList<Binding> bindings, bool takesFromOthers = false)
    {
        BindOutcome[] outcomes = [.. bindings.Select(binding => Check(action, binding))];
        foreach (BindOutcome refusal in outcomes)
        {
            if (refusal is not BindOutcome.Bound && !(refusal == BindOutcome.Taken && takesFromOthers))
            {
                return refusal;
            }
        }

        foreach (Binding binding in bindings)
        {
            foreach (GameAction other in Collisions(action, binding))
            {
                _bindings[other] = [.. _bindings[other].Where(its => its != binding)];
            }
        }

        _bindings[action] = [.. bindings.Distinct()];
        Changed?.Invoke();
        return BindOutcome.Bound;
    }

    /// <summary>Gives <paramref name="action"/> its defaults back, under the rules of <see cref="Set"/>.</summary>
    public BindOutcome Reset(GameAction action, bool takesFromOthers = false) => Set(action, action.Defaults, takesFromOthers);

    public void ResetAll()
    {
        foreach (GameAction action in GameActions.All)
        {
            _bindings[action] = [.. action.Defaults];
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Reads the player's choices from <paramref name="section"/>. Where a file written by hand or by another version makes two actions clash, the
    /// player's choice stands and the default steps back; of two choices, that of the first action in the table. What can't be read or bound is left out.
    /// </summary>
    public void ReadFrom(ConfigFile file, string section)
    {
        Dictionary<GameAction, Binding[]> before = new(_bindings);
        Dictionary<GameAction, Binding[]> chosen = [];
        foreach (GameAction action in GameActions.All)
        {
            _bindings[action] = [];
            if (ReadChoice(file, section, action) is Binding[] choice)
            {
                chosen[action] = choice;
            }
        }

        foreach ((GameAction action, Binding[] choice) in GameActions.All.Where(chosen.ContainsKey).Select(action => (action, chosen[action])))
        {
            _bindings[action] = [.. choice.Where(binding => Check(action, binding) == BindOutcome.Bound)];
        }

        foreach (GameAction action in GameActions.All.Where(action => !chosen.ContainsKey(action)))
        {
            _bindings[action] = [.. action.Defaults.Where(binding => Check(action, binding) == BindOutcome.Bound)];
        }

        if (GameActions.All.Any(action => !_bindings[action].SequenceEqual(before[action])))
        {
            Changed?.Invoke();
        }
    }

    /// <summary>Writes what differs from the defaults to <paramref name="section"/>.</summary>
    public void WriteTo(ConfigFile file, string section)
    {
        foreach (GameAction action in GameActions.All.Where(action => !IsDefault(action)))
        {
            file.SetValue(section, action.Id, _bindings[action].Select(binding => binding.ToText()).ToArray());
        }
    }

    /// <summary>The bindings the player chose for <paramref name="action"/>, none at all included; null when the file has nothing readable.</summary>
    private static Binding[]? ReadChoice(ConfigFile file, string section, GameAction action)
    {
        if (!file.HasSectionKey(section, action.Id))
        {
            return null;
        }

        Variant value = file.GetValue(section, action.Id);
        if (value.VariantType is not (Variant.Type.PackedStringArray or Variant.Type.Array))
        {
            return null;
        }

        string[] texts = value.AsStringArray();
        List<Binding> read = [];
        foreach (string text in texts)
        {
            if (Binding.TryParse(text, out Binding binding) && !read.Contains(binding))
            {
                read.Add(binding);
            }
        }

        return read.Count == 0 && texts.Length > 0 ? null : [.. read];
    }

    private static bool IsFixed(GameAction action, Binding binding) =>
        binding.IsNone || binding.Key == Key.Escape || binding.Button is MouseButton.Left or MouseButton.Right
        || (InputContexts.HasFixedArrows(action.Context) && binding.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.KpEnter);
}
