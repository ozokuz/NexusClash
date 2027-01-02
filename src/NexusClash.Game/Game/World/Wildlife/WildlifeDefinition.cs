using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Wildlife;

/// <summary>Editor-authored: one kind of animal of a world, as <see cref="WildlifeRecord"/> says.</summary>
[GlobalClass]
public sealed partial class WildlifeDefinition : Resource
{
    /// <summary>The id of the Unit one of them is.</summary>
    [Export] public string Unit { get; set; } = string.Empty;

    [Export] public AnimalHabitDefinition? Habit { get; set; }

    /// <summary>How many groups: for each Side where they defend their food, else on the whole Map.</summary>
    [Export] public int Groups { get; set; } = 1;
    [Export] public int Count { get; set; } = 1;

    /// <summary>What one leaves where it is killed, by Good id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Leaves { get; set; } = new();
    [Export] public float LeavesSeconds { get; set; }

    /// <summary>What Workers shear from one that lives, by Good id; empty when it has no coat.</summary>
    [ExportGroup("Coat")]
    [Export] public Godot.Collections.Dictionary<string, int> CoatGives { get; set; } = new();

    /// <summary>How long one Worker takes for a coat, in seconds.</summary>
    [Export] public float ShearSeconds { get; set; }

    /// <summary>How near they have to stand, in metres.</summary>
    [Export] public float ShearReach { get; set; }

    /// <summary>With how many left a group has young after a Storm; 0 when it never has any.</summary>
    [ExportGroup("Young")]
    [Export] public int BreedsFrom { get; set; }
    [Export] public int Young { get; set; }
    [Export] public int Most { get; set; }

    /// <summary>How long before the Omen they look for a safe place, in seconds; 0 when they know nothing.</summary>
    [ExportGroup("Sign")]
    [Export] public int SignSeconds { get; set; }

    /// <summary>How far away they look for it, in metres.</summary>
    [Export] public float SignWithin { get; set; }

    /// <summary>On for what lives in the water: it stays where it is when its ground closes.</summary>
    [Export] public bool LivesOnTimedGround { get; set; }

    /// <summary>The least way from where they live to an HQ, in metres.</summary>
    [ExportGroup("")]
    [Export] public float ClearOfHq { get; set; }

    public WildlifeRecord ToRecord() => new()
    {
        Unit = new DefinitionId(Unit),
        Habit = Habit?.ToRecord() ?? throw new System.InvalidOperationException($"Animal \"{Unit}\" has no habit."),
        Groups = Groups,
        Count = Count,
        Leaves = AuthoredGoods.ToAmounts(Leaves),
        LeavesSeconds = LeavesSeconds,
        Coat = CoatGives.Count > 0 ? new CoatRecord(AuthoredGoods.ToAmounts(CoatGives), ShearSeconds, ShearReach) : null,
        BreedsFrom = BreedsFrom,
        Young = Young,
        Most = Most,
        Sign = SignSeconds > 0 ? new AnimalSignRecord(SignSeconds, SignWithin) : null,
        ClearOfHq = ClearOfHq,
        LivesOnTimedGround = LivesOnTimedGround,
    };
}
