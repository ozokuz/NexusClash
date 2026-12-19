using System;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>
/// What a tooltip shows. Every part is optional; empty parts are hidden.
/// Layout: [Title ............ Hotkey badge] / Body / cost row / red Warning.
/// Ported 1:1 from Unity's TooltipContent.
/// </summary>
public sealed class TooltipContent : IEquatable<TooltipContent>
{
    public string? Title;
    public string? Hotkey;
    public string? Body;
    public GoodAmounts? Cost;
    public GoodAmounts? Available;
    public string? Warning;

    public bool IsEmpty =>
        string.IsNullOrEmpty(Title)
        && string.IsNullOrEmpty(Hotkey)
        && string.IsNullOrEmpty(Body)
        && !HasCost
        && string.IsNullOrEmpty(Warning);

    public bool HasCost =>
        Cost.HasValue
        && (Cost.Value.Wood > 0 || Cost.Value.Ore > 0 || Cost.Value.Crystal > 0 || Cost.Value.Metal > 0 || Cost.Value.Ammo > 0);

    public bool Equals(TooltipContent? other)
    {
        if (other == null)
        {
            return false;
        }

        return Title == other.Title
            && Hotkey == other.Hotkey
            && Body == other.Body
            && Nullable.Equals(Cost, other.Cost)
            && Nullable.Equals(Available, other.Available)
            && Warning == other.Warning;
    }

    public override bool Equals(object? obj) => Equals(obj as TooltipContent);

    public override int GetHashCode() => (Title, Hotkey, Body, Warning).GetHashCode();
}
