using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NexusClash.Player;

/// <summary>
/// Keys in authored text. "{key:select_hero}" stands for what does the <see cref="GameAction"/> with that id, and "{keys:camera_drag}" for everything that
/// does it, as in "MMB or D". A text keeps these until it is shown: a UiKeyedText shows them as key caps and follows the player's changes,
/// and <see cref="Fill"/> is for all other text. Only the <see cref="FixedInputs"/> are written out.
/// </summary>
public static partial class KeyText
{
    /// <summary>Stands for the key of an action that has none, so write sentences in which it can: "Press (no key) to select your Hero".</summary>
    public const string NoKey = "(no key)";

    /// <summary>The place in a text for what does <paramref name="action"/>.</summary>
    public static string Of(GameAction action) => $"{{key:{action.Id}}}";

    /// <summary>The <paramref name="text"/> with the keys that <paramref name="bindings"/>, or else the player's, have now. An id that no action has stays as written.</summary>
    /// <param name="text">The authored text.</param>
    /// <param name="bindings">Whose keys; null for the player's.</param>
    /// <param name="cap">Makes a key cap of a label; null for the label alone.</param>
    public static string Fill(string text, ControlBindings? bindings = null, Func<string, string>? cap = null) => Place().Replace(text, match =>
    {
        if (GameActions.Find(match.Groups["id"].Value) is not GameAction action)
        {
            return match.Value;
        }

        IEnumerable<string> labels = (bindings ?? ControlBindings.Current).Of(action).Take(match.Groups["all"].Success ? int.MaxValue : 1).Select(binding => cap?.Invoke(binding.Label) ?? binding.Label);
        return string.Join(" or ", labels) is { Length: > 0 } keys ? keys : NoKey;
    });

    /// <summary>The ids of the actions that <paramref name="text"/> has places for, also of those that don't exist.</summary>
    public static IEnumerable<string> IdsIn(string text) => Place().Matches(text).Select(match => match.Groups["id"].Value);

    [GeneratedRegex(@"\{key(?<all>s)?:(?<id>\w+)\}")]
    private static partial Regex Place();
}
