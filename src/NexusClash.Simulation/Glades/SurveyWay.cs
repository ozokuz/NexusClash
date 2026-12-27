using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>A way of <paramref name="Side"/> on which Survey parties go <paramref name="PerMille"/> thousandths as fast. Its Team goes for nothing; others only where there is a <paramref name="Toll"/>, in Credits for each party.</summary>
internal readonly record struct SurveyWay(SideId Side, int PerMille, int Toll)
{
    public static SurveyWay Walk(IStateWalker walker, SurveyWay way)
    {
        int side = (int)way.Side;
        int perMille = way.PerMille;
        int toll = way.Toll;
        walker.Walk(ref side);
        walker.Walk(ref perMille);
        walker.Walk(ref toll);
        return new SurveyWay((SideId)side, perMille, toll);
    }
}
