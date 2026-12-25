using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// A head start on news (<see cref="HearNewsEarly"/>), for anything that is announced to everybody at some tick. Whatever announces something does two things: it draws it
/// <see cref="LongestHeadStart"/> ticks before it is public, as somebody may hear of it by then, and it asks <see cref="HasHeardOf"/> before it tells a Side or lets it act on it, or
/// <see cref="SeatHasHeardOf"/> for a view. While nobody has a head start everything is drawn when it is announced, as in a match without such cards.
/// </summary>
public sealed partial class Match
{
    /// <summary>How many ticks earlier than everybody <paramref name="side"/> hears of things.</summary>
    private long HeadStartOf(SideId side) => TicksOf(HeadStartSecondsOf(side));

    /// <summary>The longest head start of its cards, in seconds.</summary>
    private int HeadStartSecondsOf(SideId side)
    {
        int longest = 0;
        foreach (HearNewsEarly early in EffectsFor<HearNewsEarly>(side))
        {
            longest = SimMath.Max(longest, early.Seconds);
        }

        return longest;
    }

    /// <summary>How many ticks before it is public the first Side hears of something; 0 while everybody hears it at once.</summary>
    private long LongestHeadStart()
    {
        long longest = 0;
        foreach (SideId side in _sides)
        {
            longest = SimMath.Max(longest, HeadStartOf(side));
        }

        return longest;
    }

    /// <summary>True when <paramref name="side"/> knows by now what everybody is told in tick <paramref name="publicAt"/>.</summary>
    internal bool HasHeardOf(SideId side, long publicAt) => _tick >= publicAt - HeadStartOf(side);

    /// <summary>The same for all the Sides that the Seat of <paramref name="seat"/> gives Orders for now; a Spectator, null, knows everything.</summary>
    internal bool SeatHasHeardOf(SideId? seat, long publicAt)
    {
        if (seat is not SideId player || _tick >= publicAt)
        {
            return true;
        }

        foreach (SideId side in _sides)
        {
            if (Control.MayOrder(player, side) && HasHeardOf(side, publicAt))
            {
                return true;
            }
        }

        return false;
    }
}
