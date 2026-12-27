using NexusClash.Player;

namespace NexusClash.App;

/// <summary>How the player casts abilities, with what single Heroes and abilities do otherwise in a section of its own.</summary>
public sealed partial class GameSettings
{
    private const string QuickCastSectionName = "quick_cast";

    private readonly QuickCastSettings _quickCasts = new();

    /// <summary>How the keys of abilities cast. A change is saved at once and raises <see cref="Changed"/>.</summary>
    public QuickCastSettings QuickCasts
    {
        get
        {
            EnsureLoaded();
            return _quickCasts;
        }
    }

    private void AddQuickCast()
    {
        Add(_quickCasts.General);
        _quickCasts.Changed += () =>
        {
            Save();
            Changed?.Invoke();
        };
    }
}
