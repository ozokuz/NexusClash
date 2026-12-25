using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages buyouts in Short Economy for the parity screenshot set (see <see cref="ParityShotStaging"/>), with Shares at a fraction of what they cost: the player owns a Branch
/// and somebody is buying the player, and the result once every rival is bought. And in 2v2 what the player can send its partner.
/// </summary>
internal static class BuyoutStaging
{
    public const string FinalCallShot = "hud_buyout";
    public const string HintShot = "hud_first_match_hint";
    public const string ResultShot = "screen_bought_out";
    public const string PartnersShot = "hud_partners";

    public static readonly string[] Shots = [FinalCallShot, HintShot, ResultShot, PartnersShot];

    public static NavSceneRoot BuildMatch(Node parent, string shotId)
    {
        DefinitionId mode = new("short_economy");
        ShareDefinition shares = MatchConfig.AvailableModes.Single(each => each.Id == mode.Value).Economy!.Shares!;
        (int worth, int wait) = (shares.WorthPerMille, shares.WaitSeconds);
        (shares.WorthPerMille, shares.WaitSeconds) = (1, 0);
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with
        {
            Format = shotId == PartnersShot ? MatchFormat.TwoVsTwo : MatchFormat.FreeForAllFour,
            Seats = MatchSeats.Of(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
        }, mode));
        NavSceneRoot nav = ParityUiStaging.BuildMatch(parent);
        (shares.WorthPerMille, shares.WaitSeconds) = (worth, wait);
        return nav;
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (shotId == PartnersShot)
        {
            match.RunTicks(1);
            return arena.PlayerHq.GlobalPosition + new Vector3(0f, 0f, 3f);
        }

        BuyShares(match, SideId.Cyan, SideId.Orange);
        Wait(match);
        BuyShares(match, shotId == ResultShot ? SideId.Cyan : SideId.Magenta, SideId.Lime);
        Wait(match);
        if (shotId == HintShot)
        {
            // The capture starts with every hint seen.
            GameSettings.From(match)?.ForgetHints();
        }

        BuyShares(match, shotId == ResultShot ? SideId.Cyan : SideId.Magenta, shotId == ResultShot ? SideId.Magenta : SideId.Cyan);
        if (shotId == ResultShot)
        {
            Wait(match);
        }

        return arena.PlayerHq.GlobalPosition + new Vector3(0f, 0f, 3f);
    }

    /// <summary>Opens the Market, where a player sends its partner Goods.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == PartnersShot)
        {
            MarketStaging.Settle(nav, shotId);
        }
    }

    /// <summary>Waits out a Final Call.</summary>
    private static void Wait(MatchController match) => match.RunTicks(60 * TickRate.TicksPerSecond);

    private static void BuyShares(MatchController match, SideId buyer, SideId side)
    {
        for (int i = 0; i < 6; i++)
        {
            match.Submit(buyer, MatchOrder.BuyShare(buyer, side, null, Credits.Of(100_000)));
        }

        match.RunTicks(1);
    }
}
