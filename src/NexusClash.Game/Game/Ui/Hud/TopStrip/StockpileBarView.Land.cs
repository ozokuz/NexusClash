using Godot;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>The Side's Claims on the Stockpile bar, in use and owned, in a match with Claims.</summary>
public sealed partial class StockpileBarView
{
    [Export] private Label _claims = null!;

    public string ClaimsText => _claims.Visible ? _claims.Text : string.Empty;

    private void RefreshLand()
    {
        SideLandView? land = _side != null && _match != null && GodotObject.IsInstanceValid(_match) && _match.LastView is { Land: not null } view
            ? view.SideOf(_side.Side)?.Land
            : null;
        UiKit.SetActive(_claims, land != null);
        UiKit.SetSteadyText(_claims, land == null ? string.Empty : $"Claims {land.ClaimsInUse}/{land.Claims}");
    }
}
