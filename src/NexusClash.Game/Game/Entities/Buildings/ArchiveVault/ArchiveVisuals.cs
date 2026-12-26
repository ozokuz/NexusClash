using System.Linq;
using Godot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.ArchiveVault;

/// <summary>An Archive Vault stands open once a paper lies in it, and its shelves fill with them. Everyone who sees it sees that there is something to take.</summary>
public sealed partial class ArchiveVisuals : KnowHowVisuals
{
    [Export] private Node3D _door = null!;

    /// <summary>The boards of papers, the lowest first.</summary>
    [Export] private Node3D[] _boards = [];

    /// <summary>How many papers fill a board.</summary>
    [Export] private int _papersOnBoard = 3;

    /// <summary>How far the door stands open, in degrees.</summary>
    [Export] private float _openDegrees = 165f;

    private float _open;

    public bool IsOpen { get; private set; }
    public int ShownBoards => _boards.Count(board => board.Visible);

    public override void _Process(double delta)
    {
        float wanted = IsOpen ? 1f : 0f;
        if (!Mathf.IsEqualApprox(_open, wanted))
        {
            _open = Mathf.MoveToward(_open, wanted, (float)delta);
            _door.RotationDegrees = _door.RotationDegrees with { Y = _openDegrees * _open };
        }
    }

    protected override void Show(BuildingView building)
    {
        int papers = 0;
        foreach (StoreView store in building.Stores)
        {
            foreach (GoodAmount held in store.Held)
            {
                papers += MatchDefinitions.TechnologyOn(held.Good) == null ? 0 : held.Amount;
            }
        }

        IsOpen = papers > 0;
        for (int i = 0; i < _boards.Length; i++)
        {
            _boards[i].Visible = papers > i * _papersOnBoard;
        }
    }
}
