using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Statecraft;

/// <summary>What the owner of a building has an ear in it say. Orders and Replays hold the numbers: append only.</summary>
public enum EarStoryKind : byte
{
    /// <summary>What is true.</summary>
    Truth = 0,

    /// <summary>That nothing lies there and nobody does anything.</summary>
    Nothing = 1,

    /// <summary>That so many of one Good lie there, and what the building does with it.</summary>
    Good = 2,

    /// <summary>That one technology is studied there.</summary>
    Study = 3,
}

/// <summary>What an ear says.</summary>
/// <param name="What">The Good or the technology; null for the kinds without one.</param>
/// <param name="Amount">How many of the Good.</param>
public sealed record EarStory(EarStoryKind Kind, DefinitionId? What = null, int Amount = 0)
{
    /// <summary>More than this of one Good lies nowhere, so nobody would believe it.</summary>
    public const int MostGoods = 500;

    public static EarStory Truth { get; } = new(EarStoryKind.Truth);
}

/// <summary>An ear that <see cref="Owner"/> pays for in a building of a rival (<see cref="BuyEars"/>).</summary>
internal sealed class EarState
{
    private int _owner;
    private EntityId _building;
    private long _paidUntil;
    private bool _isFound;
    private int _story;
    private DefinitionId? _what;
    private int _amount;

    public SideId Owner { get => (SideId)_owner; init => _owner = (int)value; }

    public EntityId Building { get => _building; init => _building = value; }

    /// <summary>The tick at which it wants its next pay.</summary>
    public long PaidUntil { get => _paidUntil; set => _paidUntil = value; }

    /// <summary>True once the building's owner has found it. Its own is never told.</summary>
    public bool IsFound { get => _isFound; set => _isFound = value; }

    /// <summary>What it says; the truth until somebody who found it wants something else.</summary>
    public EarStory Story
    {
        get => new((EarStoryKind)_story, _what, _amount);
        set => (_story, _what, _amount) = ((int)value.Kind, value.What, value.Amount);
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _owner);
        int building = _building.Value;
        walker.Walk(ref building);
        _building = new EntityId(building);
        walker.Walk(ref _paidUntil);
        walker.Walk(ref _isFound);
        walker.Walk(ref _story);
        walker.Walk(ref _what);
        walker.Walk(ref _amount);
    }
}
