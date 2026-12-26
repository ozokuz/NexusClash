using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>Hoists, balloons and pipes as a viewer knows them (<see cref="LinkView"/>).</summary>
public static partial class Observer
{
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
            if (!isTeam && viewer is SideId eyes && !Sees(match, eyes, link, trouble))
            {
                continue;
            }

            Vector3 from = match.GetBuilding(link.A).Position;
            Vector3 to = match.GetBuilding(link.B).Position;
            bool flies = link is { Kind: LinkKind.Balloon, IsMoving: true };
            Vector3? inAir = flies ? match.PlaceOf(link) : null;
            // Of a rival's balloon only the heading shows, not where it comes from.
            Vector3 heading = Vector3.Normalize(link.IsAtB ? from - to : to - from);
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

    /// <summary>A balloon in the air is seen where it is, what stands at an end where that is seen, and a trench along all of it while it is open.</summary>
    private static bool Sees(Match match, SideId viewer, GoodsLink link, LinkTrouble? trouble)
    {
        if (link is { Kind: LinkKind.Balloon, IsMoving: true })
        {
            return match.Fog.IsVisibleTo(viewer, link.Id);
        }

        if (link.Kind != LinkKind.Pipe)
        {
            return match.Fog.IsVisibleTo(viewer, link.A) && match.Fog.IsVisibleTo(viewer, link.B);
        }

        if (trouble != LinkTrouble.BeingDug)
        {
            return false;
        }

        foreach (Vector3 corner in PipeCourse.Corners(match.GetBuilding(link.A).Position, match.GetBuilding(link.B).Position))
        {
            if (match.Fog.IsVisible(viewer, corner))
            {
                return true;
            }
        }

        return false;
    }
}
