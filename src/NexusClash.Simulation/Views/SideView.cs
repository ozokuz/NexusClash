using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Views;

/// <summary>
/// One Side as a viewer knows it. Everyone knows a Side's Team, its Faction and whether it is Defeated; only the
/// Side itself (or a spectator) knows its Goods, Unit count and Hero.
/// </summary>
/// <param name="Faction">The Faction it plays.</param>
/// <param name="Goods">Its side-wide Goods; null when hidden.</param>
/// <param name="UnitCount">How many Units count against its Unit cap; null when hidden.</param>
/// <param name="UnitCap">Its Unit cap. With Housing this follows what the Side has built, so another Side sees its Faction's maximum instead.</param>
/// <param name="Hero">Its Hero, or the time until it gets one; null when hidden.</param>
/// <param name="HalfPlacesUsed">The room those Units take, in half places of its Unit cap; null when hidden.</param>
public sealed record SideView(
    SideId Side, TeamId Team, DefinitionId Faction, bool IsDefeated, GoodAmounts? Goods, int? UnitCount, int UnitCap, SideHeroView? Hero = null,
    int? HalfPlacesUsed = null);
