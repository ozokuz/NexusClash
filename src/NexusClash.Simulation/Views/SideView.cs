using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Views;

/// <summary>
/// One Side as a viewer knows it. Everyone knows a Side's Team, its Faction and whether it is Defeated; only the
/// Side itself (or a spectator) knows its Goods and Robot count.
/// </summary>
/// <param name="Faction">The Faction it plays.</param>
/// <param name="Goods">Its side-wide Goods; null when hidden.</param>
/// <param name="RobotCount">What counts against its Robot cap; null when hidden.</param>
/// <param name="RobotCap">Its Faction's Robot cap.</param>
public sealed record SideView(SideId Side, TeamId Team, DefinitionId Faction, bool IsDefeated, GoodAmounts? Goods, int? RobotCount, int RobotCap);
