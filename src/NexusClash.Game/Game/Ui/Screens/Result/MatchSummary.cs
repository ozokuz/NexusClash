namespace NexusClash.Ui.Screens.Result;

/// <summary>The summary line under a result heading: match time and, when known, the local Unit count.</summary>
public static class MatchSummary
{
    public static string Format(float elapsedSeconds, int? units)
    {
        int totalSeconds = System.Math.Max(0, Godot.Mathf.RoundToInt(elapsedSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return units.HasValue
            ? $"Match time {minutes:00}:{seconds:00}  •  Units {units.Value}"
            : $"Match time {minutes:00}:{seconds:00}";
    }
}
