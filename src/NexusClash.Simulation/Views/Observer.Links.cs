using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Hoists, balloons and pipes as a viewer knows them (<see cref="LinkView"/>).</summary>
public static partial class Observer
{
    /// <summary>How far apart the places are at which a rival's trench is looked for, in metres.</summary>
    private const float TrenchStep = 2f;

    private static ValueList<LinkView> LinksFor(Match match, SideId? viewer)
    {
        if (match.Links.Count == 0)
        {
            return [];
        }

        List<LinkView> links = [];
        foreach (GoodsLink link in match.Links)
        {
            bool isTeam = IsTeam(match, viewer, link.Side);
            LinkTrouble? trouble = match.WhyIdle(link);
            Vector3 from = match.GetBuilding(link.A).Position;
            Vector3 to = match.GetBuilding(link.B).Position;
            if (!isTeam && viewer is SideId eyes)
            {
                if (link.Kind == LinkKind.Pipe)
                {
                    if (trouble != LinkTrouble.BeingDug || TrenchSeen(match, eyes, from, to) is not var (first, last))
                    {
                        continue;
                    }

                    (from, to) = (first, last);
                }
                else if (!Sees(match, eyes, link))
                {
                    continue;
                }
            }

            bool flies = link is { Kind: LinkKind.Balloon, IsMoving: true };
            Vector3? inAir = flies ? match.PlaceOf(link) : null;
            // Of a rival's balloon only the heading shows, not where it comes from.
            var heading = Vector3.Normalize(link.IsAtB ? from - to : to - from);
            (Vector3 From, Vector3 To) ends = isTeam || !flies ? (from, to) : (inAir!.Value - heading, inAir.Value + heading);
            LinkRecord rule = match.LinkRuleOf(link);
            links.Add(new LinkView(link.Id, link.Side, link.Kind, ends.From, ends.To, isTeam || !flies ? match.ShareOf(link) : 0.5f, link.Load, Shown(trouble, isTeam), SecondsLeft(match, link, trouble))
            {
                InAir = inAir,
                Hp = link.Hp,
                MaxHp = rule.MaxHp,
                Detail = isTeam ? DetailOf(match, link, rule) : null,
            });
        }

        return [.. links];
    }

    private static LinkDetail DetailOf(Match match, GoodsLink link, LinkRecord rule)
    {
        (int A, int B) brought = link.LastDelivered is (0, 0) ? link.Delivered : link.LastDelivered;
        return new LinkDetail(link.A, link.B, link.Kind == LinkKind.Pipe ? link.Good : null, brought.A, brought.B)
        {
            Choices = link is { Kind: LinkKind.Pipe, Good: null } ? [.. match.GoodsFor(link, rule)] : [],
            HostA = link.HostA,
            HostB = link.HostB,
        };
    }

    private static LinkTrouble? Shown(LinkTrouble? trouble, bool isTeam) => isTeam || trouble is LinkTrouble.BeingDug or LinkTrouble.ShotDown ? trouble : null;

    private static int SecondsLeft(Match match, GoodsLink link, LinkTrouble? trouble) => trouble switch
    {
        LinkTrouble.ShotDown => (int)SimMath.Ceiling(TickRate.SecondsOf(link.TicksDown)),
        LinkTrouble.BeingDug => (int)SimMath.Ceiling(TickRate.SecondsOf(match.DigTicksOf(link) - link.Dug)),
        _ => 0,
    };

    /// <summary>A balloon in the air is seen where it is, and what stands at an end where both ends are seen.</summary>
    private static bool Sees(Match match, SideId viewer, GoodsLink link) => link is { Kind: LinkKind.Balloon, IsMoving: true }
        ? match.Fog.IsVisibleTo(viewer, link.Id)
        : match.Fog.IsVisibleTo(viewer, link.A) && match.Fog.IsVisibleTo(viewer, link.B);

    /// <summary>The part of an open trench from the first to the last place that <paramref name="viewer"/> sees of it, so that nobody learns where it leads; null when it sees none.</summary>
    private static (Vector3 First, Vector3 Last)? TrenchSeen(Match match, SideId viewer, Vector3 from, Vector3 to)
    {
        (Vector3 First, Vector3 Last)? seen = null;
        foreach (Vector3 place in PipeCourse.Places(from, to, TrenchStep))
        {
            if (match.Fog.IsVisible(viewer, place))
            {
                seen = (seen?.First ?? place, place);
            }
        }

        return seen;
    }
}
