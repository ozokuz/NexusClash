using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>The Claims one Side has. How many are in use follows from its stakes and buildings, so it isn't counted here.</summary>
public sealed class SideLand
{
    private int _claims;
    private int _charters;

    internal SideLand(SideId side, int claims)
    {
        Side = side;
        _claims = claims;
    }

    public SideId Side { get; }

    /// <summary>Its Claims, in use or not.</summary>
    public int Claims => _claims;

    /// <summary>How many Charters it has raised.</summary>
    public int Charters => _charters;

    internal void RaiseCharter(int claims)
    {
        _charters++;
        AddClaims(claims);
    }

    /// <summary>Gives it <paramref name="claims"/> more; fewer when below zero.</summary>
    internal void AddClaims(int claims) => _claims += claims;

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _claims);
        walker.Walk(ref _charters);
    }
}
