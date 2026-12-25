namespace NexusClash.Simulation.Goods;

/// <summary>How much a building keeps in its trays, as its Side chooses. Sent with Orders and saved in Replays: append only.</summary>
public enum TraySize
{
    Normal = 0,
    Lean = 1,
    Hoard = 2,
}
