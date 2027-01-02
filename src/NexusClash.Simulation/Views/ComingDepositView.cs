using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>A Deposit that is about to come down, as everybody is told of it. What is inside nobody knows before it was taken apart.</summary>
/// <param name="Fill">The fill it is a piece of, which is the shape in its ring.</param>
/// <param name="Place">The middle of the ring.</param>
/// <param name="Footprint">The ground it will cover, X by Z in metres. Nothing comes down outside of that.</param>
/// <param name="SecondsLeft">Until it comes; null while it isn't sold yet.</param>
/// <param name="Owner">Who bought it and alone may take from it; null for everybody.</param>
/// <param name="IsForSale">True for the one under the hammer, or next to come under it.</param>
public sealed record ComingDepositView(EntityId Id, DefinitionId Fill, Vector3 Place, Vector2 Footprint, float? SecondsLeft, SideId? Owner = null, bool IsForSale = false);

/// <summary>Only <paramref name="Owner"/> and its allies may take from <paramref name="Deposit"/>.</summary>
public sealed record BoughtDepositView(EntityId Deposit, SideId Owner);
