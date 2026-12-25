using System;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Shared;

/// <summary>Short Economy with Shares that cost next to nothing and Final Calls of a few seconds, for as long as this lives.</summary>
internal sealed class BuyoutRules : IDisposable
{
    public const int FinalCallSeconds = 3;

    public static readonly DefinitionId Mode = new("short_economy");

    private readonly ShareDefinition _shares;
    private readonly BuyoutDefinition _buyouts;
    private readonly (int Worth, int Least, int Wait, int Call, int TwoTeamCall) _shipped;

    public BuyoutRules()
    {
        EconomyDefinition economy = MatchConfig.AvailableModes.Single(mode => mode.Id == Mode.Value).Economy!;
        (_shares, _buyouts) = (economy.Shares!, economy.Buyouts!);
        _shipped = (_shares.WorthPerMille, _shares.LeastPrice, _shares.WaitSeconds, _buyouts.FinalCallSeconds, _buyouts.TwoTeamFinalCallSeconds);
        (_shares.WorthPerMille, _shares.LeastPrice, _shares.WaitSeconds, _buyouts.FinalCallSeconds, _buyouts.TwoTeamFinalCallSeconds) = (1, 1, 0, FinalCallSeconds, FinalCallSeconds);
    }

    public static MatchSettings FreeForAll(params SeatOccupant[] seats) =>
        PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Format = MatchFormat.FreeForAllThree, Seats = MatchSeats.Of(seats) }, Mode);

    /// <summary>Cyan and its partner, in the hands of <paramref name="partner"/>, against two Bots.</summary>
    public static MatchSettings TwoVsTwo(SeatOccupant partner) => PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with
    {
        MapSeed = 4242,
        Format = MatchFormat.TwoVsTwo,
        Seats = MatchSeats.Of([.. MatchFormats.Sides(MatchFormat.TwoVsTwo).Select(side => side == SideId.Cyan ? SeatOccupant.Host : side == Partner ? partner : SeatOccupant.Bot)]),
    }, Mode);

    /// <summary>The partner of Cyan in 2v2.</summary>
    public static SideId Partner { get; } = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).Single(side => side != SideId.Cyan);

    /// <summary>A rival of Cyan in 2v2.</summary>
    public static SideId Rival { get; } = MatchFormats.EnemiesOf(MatchFormat.TwoVsTwo, SideId.Cyan)[0];

    /// <summary>Has <paramref name="buyer"/> buy the six open Shares of <paramref name="side"/>, which starts the Final Call on it.</summary>
    public static void StartFinalCall(MatchController match, SideId buyer, SideId side)
    {
        for (int i = 0; i < 6; i++)
        {
            match.Submit(buyer, MatchOrder.BuyShare(buyer, side, null, Credits.Of(100)));
        }

        match.RunTicks(1);
    }

    /// <summary>Has <paramref name="buyer"/> buy <paramref name="side"/> out, which nobody stops.</summary>
    public static void BuyOut(MatchController match, SideId buyer, SideId side)
    {
        StartFinalCall(match, buyer, side);
        match.RunTicks(FinalCallSeconds * TickRate.TicksPerSecond);
    }

    public void Dispose() => (_shares.WorthPerMille, _shares.LeastPrice, _shares.WaitSeconds, _buyouts.FinalCallSeconds, _buyouts.TwoTeamFinalCallSeconds) = _shipped;
}
