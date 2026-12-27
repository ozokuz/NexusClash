using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples;

/// <summary>Why a people likes a Side more or less than before. Sent and saved in Keyframes: append only.</summary>
public enum LikingReason
{
    /// <summary>The Side did all they wanted in a cycle.</summary>
    WishesMet = 0,

    /// <summary>It did not, and they forget.</summary>
    WishesUnmet = 1,

    /// <summary>It did what they can't stand.</summary>
    Insult = 2,

    /// <summary>It attacked them.</summary>
    AttackedThem = 3,

    /// <summary>It attacked another people, and they heard of it.</summary>
    AttackedOthers = 4,

    /// <summary>They got over a grudge.</summary>
    Forgave = 5,

    /// <summary>Its fighters were the first to cross the border of another Side.</summary>
    CrossedBorder = 6,

    /// <summary>It took what others live on, and they heard of it.</summary>
    TookStore = 7,

    /// <summary>It was gentle in a Glade next to them.</summary>
    WasGentle = 8,

    /// <summary>It was rude there.</summary>
    WasRude = 9,
}

/// <summary>One change of the liking of a people for a Side, which everybody can read.</summary>
/// <param name="Cycle">In which Weather cycle that was.</param>
/// <param name="Liking">What it is since then.</param>
/// <param name="Wish">Which of its wishes an <see cref="LikingReason.Insult"/> was about, by its number; -1 for none.</param>
public readonly record struct PeopleNote(int Cycle, LikingReason Reason, int Liking, int Wish = -1);
