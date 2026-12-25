using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The stakes in the ground and the buildings for sale, which every viewer sees through any fog.</summary>
/// <param name="Stakes">Every stake, in entity-id order.</param>
/// <param name="ForSale">Every building offered, in entity-id order.</param>
public sealed record LandView(ValueList<StakeView> Stakes, ValueList<OfferView> ForSale);

/// <summary>One stake.</summary>
/// <param name="Building">What it is meant for; null for a viewer of another Team.</param>
/// <param name="Position">The middle of the place, on the ground.</param>
/// <param name="Footprint">The ground it keeps, X by Z in metres.</param>
/// <param name="SecondsLeft">How long until anyone may pull it out; 0 once they may.</param>
public sealed record StakeView(EntityId Id, SideId Side, DefinitionId? Building, Vector3 Position, Vector2 Footprint, float SecondsLeft)
{
    public bool IsExpired => SecondsLeft <= 0f;

    /// <summary>True when a footprint of these half-extents round <paramref name="center"/> would take some of its ground.</summary>
    public bool Overlaps(Vector3 center, float halfX, float halfZ) => PlacementPreview.FootprintsOverlap(center, halfX, halfZ, Position, Footprint);
}

/// <summary>One building for sale, with what a buyer has to know who never saw it.</summary>
/// <param name="Price">What it costs, in whole Credits.</param>
/// <param name="IsBigger">True for one that was made Bigger, also while it is still closed for that.</param>
public sealed record OfferView(EntityId Building, SideId Side, DefinitionId Definition, Vector3 Position, int Price, bool IsBigger = false);

/// <summary>What one Side has of Claims and room, for itself and Spectators.</summary>
/// <param name="Claims">Its Claims, in use or not.</param>
/// <param name="ClaimsInUse">How many of them are under a stake or a building.</param>
/// <param name="Charters">How many Charters it has raised.</param>
/// <param name="StockpileRoom">How much of each Good on the Market its Stockpile holds.</param>
public sealed record SideLandView(int Claims, int ClaimsInUse, int Charters, int StockpileRoom);
