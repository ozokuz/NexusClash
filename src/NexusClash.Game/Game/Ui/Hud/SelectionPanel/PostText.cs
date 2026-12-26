using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for beds, watches, gates and the hurt.</summary>
public static class PostText
{
    /// <summary>"Beds 2/8", "On watch: sees 36 m", "Shut to enemies"; empty for a building without any such work.</summary>
    public static string Of(BuildingView building, BuildingRecord record)
    {
        if (building.Post is not PostView post)
        {
            // A home or an HQ with somebody hurt in it: what it is besides.
            return building.Detail?.Care is { Taken: > 0 } home ? Beds(home) : string.Empty;
        }

        return record.Gate != null ? post.IsShut ? "Shut to enemies" : building.Detail?.PostSwitch == true ? "Left open for everybody" : post.IsManned ? "Open" : "Nobody guards it, so it stands open"
            : record.Watch != null ? post.IsManned ? $"On watch: sees {post.WatchRange:0} m{(post.IsLampLit ? ", and everybody sees its lamp" : string.Empty)}" : "Nobody is on watch"
            : building.Detail?.Care is CareView care ? post.IsManned ? Beds(care) : $"{Beds(care)}\n{(building.Detail.Interior?.CrewSpeed == null ? "It stands still" : "Nobody works here")}: no sooner well than at home"
            : string.Empty;
    }

    /// <summary>What its player can change with a click, in words; null for nothing.</summary>
    public static (MatchOrder Order, string Label, TooltipContent Tooltip)? ChoiceOf(BuildingView building, BuildingRecord record, MatchGoods? goods)
    {
        if (building.Detail?.Care?.WorkersFirst is bool workersFirst && record.Care?.Remedy is { } remedy)
        {
            string name = (goods ?? MatchGoods.Shipped).GetDisplayName(remedy.Good);
            return (MatchOrder.TreatFirst(building.Side, building.Id, !workersFirst), $"{name}: {(workersFirst ? "Workers" : "Fighters")} first", new TooltipContent
            {
                Title = workersFirst ? $"{name} goes to Workers first" : $"{name} goes to Fighters first",
                Body = $"Whoever gets it is up at once; the others rest. Click to give it to {(workersFirst ? "Fighters" : "Workers")} first.",
            });
        }

        if (building.Detail?.PostSwitch is not bool isOn)
        {
            return null;
        }

        return record.Gate != null
            ? (MatchOrder.HoldGate(building.Side, building.Id, !isOn), isOn ? "Shut it to enemies" : "Leave it open", isOn
                ? new TooltipContent { Title = "Shut it to enemies", Body = "The beam comes down once nobody is under it. Your own and your allies still get through; Carts take a few seconds for it." }
                : new TooltipContent { Title = "Leave it open", Body = "The beam stays up. Your Carts don't slow down for it, and enemies walk through." })
            : (MatchOrder.LightLamp(building.Side, building.Id, !isOn), isOn ? "Put out the lamp" : "Light the lamp", isOn
                ? new TooltipContent { Title = "Put out the lamp", Body = "Rivals no longer see the tower from afar. What hides the land hides it from your watch too." }
                : new TooltipContent { Title = "Light the lamp", Body = "The watch sees through what hides the land, and everybody sees where the tower stands." });
    }

    /// <summary>"Release Worker (well in 24s)".</summary>
    public static string Release(string name, float hurtSeconds) => $"Release {name} (well in {Mathf.CeilToInt(hurtSeconds)}s)";

    /// <summary>"Worker waits for Medicine": nothing else gets a wounded one out of bed.</summary>
    public static string Waits(string name, string remedy) => $"{name} waits for {remedy}";

    private static string Beds(CareView care) => care.Beds > 0 ? $"Beds {care.Taken}/{care.Beds}" : $"{care.Taken} hurt in bed here";
}
