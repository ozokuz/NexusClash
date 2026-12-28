using System;
using System.Collections.Generic;
using System.Globalization;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>What the game remembers of a panel from one match to the next.</summary>
/// <param name="Place">Where the player dragged it; null while it is at home.</param>
public readonly record struct PanelState(bool IsOpen, bool IsMinimised, bool IsPinned, PanelPlace? Place)
{
    private const string OpenWord = "open";
    private const string ClosedWord = "closed";
    private const string MinimisedWord = "minimised";
    private const string PinnedWord = "pinned";
    private const string LeftWord = "left";
    private const string RightWord = "right";
    private const string TopWord = "top";
    private const string BottomWord = "bottom";

    /// <summary>As settings.cfg has it, such as "open pinned right 14 top 64".</summary>
    public string ToText()
    {
        List<string> words = [IsOpen ? OpenWord : ClosedWord];
        if (IsMinimised)
        {
            words.Add(MinimisedWord);
        }

        if (IsPinned)
        {
            words.Add(PinnedWord);
        }

        if (Place is PanelPlace place)
        {
            words.Add(string.Create(CultureInfo.InvariantCulture, $"{(place.IsRight ? RightWord : LeftWord)} {place.X:0.#} {(place.IsLow ? BottomWord : TopWord)} {place.Y:0.#}"));
        }

        return string.Join(' ', words);
    }

    /// <summary>Reads what <see cref="ToText"/> wrote; false for anything else, as somebody may have changed it by hand.</summary>
    public static bool TryParse(string text, out PanelState state)
    {
        ArgumentNullException.ThrowIfNull(text);
        state = default;
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            switch (words[i])
            {
                case OpenWord or ClosedWord:
                    state = state with { IsOpen = words[i] == OpenWord };
                    break;
                case MinimisedWord:
                    state = state with { IsMinimised = true };
                    break;
                case PinnedWord:
                    state = state with { IsPinned = true };
                    break;
                case LeftWord or RightWord when i + 3 < words.Length && words[i + 2] is TopWord or BottomWord
                    && IsDistance(words[i + 1], out float x) && IsDistance(words[i + 3], out float y):
                    state = state with { Place = new PanelPlace(words[i] == RightWord, x, words[i + 2] == BottomWord, y) };
                    i += 3;
                    break;
                default:
                    return false;
            }
        }

        return words.Length > 0;
    }

    private static bool IsDistance(string word, out float pixels) => float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out pixels) && float.IsFinite(pixels);
}
