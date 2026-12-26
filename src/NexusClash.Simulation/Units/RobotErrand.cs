using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>What a Unit was told to do for another that can't help itself.</summary>
internal enum RobotErrandKind
{
    /// <summary>Gives it a little of its own charge.</summary>
    Give = 0,

    /// <summary>Pushes a flat one off the road.</summary>
    Push = 1,

    /// <summary>Carries a flat one of an enemy home, together with another.</summary>
    Carry = 2,

    /// <summary>Carries a wounded one of its own Side to a bed, alone (<see cref="HurtState.IsWounded"/>).</summary>
    Fetch = 3,
}

/// <summary>A Unit on its way to another for its battery or its wounds, or at it. <paramref name="Home"/> is the building it carries it to, none before it is lifted.</summary>
internal readonly record struct RobotErrand(EntityId Unit, RobotErrandKind Kind, EntityId Robot, EntityId Home)
{
    internal static RobotErrand Walk(IStateWalker walker, RobotErrand errand)
    {
        int unit = errand.Unit.Value;
        int kind = (int)errand.Kind;
        int robot = errand.Robot.Value;
        int home = errand.Home.Value;
        walker.Walk(ref unit);
        walker.Walk(ref kind);
        walker.Walk(ref robot);
        walker.Walk(ref home);
        return new RobotErrand(new EntityId(unit), (RobotErrandKind)kind, new EntityId(robot), new EntityId(home));
    }
}
