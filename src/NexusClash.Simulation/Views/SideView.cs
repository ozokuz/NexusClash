using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Views;

/// <summary>
/// One Side as a viewer knows it. Everyone knows a Side's Team and whether it is Defeated; only the
/// Side itself (or a spectator) knows its Goods and Robot count.
/// </summary>
/// <param name="Goods">Its side-wide Goods; null when hidden.</param>
/// <param name="RobotCount">What counts against its Robot cap; null when hidden.</param>
/// <param name="RobotCap">The match's Robot cap per Side.</param>
public sealed record SideView(SideId Side, TeamId Team, bool IsDefeated, GoodAmounts? Goods, int? RobotCount, int RobotCap);
