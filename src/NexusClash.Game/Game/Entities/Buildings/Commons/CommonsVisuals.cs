using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.Commons;

/// <summary>
/// The shelf of a Commons, authored in its scene: a part for each kind on it in the colour of its Good, bare boards for a row nobody put up, and nothing at all for
/// one that ran out. A cover hides it all while the door is locked.
/// </summary>
public sealed partial class CommonsVisuals : Node
{
    private const string BlankPart = "Blank";
    private const string AnyPart = "Crates";

    /// <summary>One for each row, with a child for each <see cref="ComfortDefinition.ShelfPart"/>.</summary>
    [Export] private Node3D[] _rows = [];
    [Export] private Node3D _cover = null!;

    private CommonsView? _shown;
    private GoodAmounts _held = [];

    /// <summary>The part that shows in row <paramref name="row"/>; empty for a row that ran out.</summary>
    public string PartIn(int row)
    {
        foreach (Node child in _rows[row].GetChildren())
        {
            if (child is Node3D { Visible: true } part)
            {
                return part.Name;
            }
        }

        return string.Empty;
    }

    public bool IsCovered => _cover.Visible;

    /// <summary>Shows <paramref name="commons"/> with what lies in <paramref name="stores"/>. It does nothing while they stay the same.</summary>
    public void Show(CommonsView? commons, ValueList<StoreView> stores, MoodDefinition? mood, MatchGoods goods)
    {
        GoodAmounts held = [];
        foreach (StoreView store in stores)
        {
            held = store.Role == StoreRole.InTray ? store.Held : held;
        }

        if (Equals(commons, _shown) && held.Equals(_held))
        {
            return;
        }

        (_shown, _held) = (commons, held);
        _cover.Visible = commons is { IsLocked: true };
        for (int i = 0; i < _rows.Length; i++)
        {
            DefinitionId? good = commons != null && i < commons.Rows.Count ? commons.Rows[i] : null;
            string part = good is not DefinitionId kind ? BlankPart
                : held[kind] == 0 ? string.Empty
                : mood?.ComfortOf(kind)?.ShelfPart is { Length: > 0 } authored ? authored
                : AnyPart;
            foreach (Node child in _rows[i].GetChildren())
            {
                if (child is Node3D model)
                {
                    model.Visible = model.Name == part;
                    if (model.Visible && good is DefinitionId shown)
                    {
                        Tint(model, goods.Find(shown)?.BarColor ?? Colors.White);
                    }
                }
            }
        }
    }

    private static void Tint(Node model, Color color)
    {
        if (model.FindChild("Goods", owned: false) is MeshInstance3D mesh && mesh.GetActiveMaterial(0) is StandardMaterial3D material)
        {
            var tinted = (StandardMaterial3D)material.Duplicate();
            tinted.AlbedoColor = color;
            mesh.MaterialOverride = tinted;
        }
    }
}
