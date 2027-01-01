using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.World;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    private UpgradeVisuals? _upgradeVisuals;
    private (System.Numerics.Vector3 Position, float Yaw)? _shownAt;

    /// <summary>What lies on it, for a heap; null for any other.</summary>
    [Export] private WasteHeap.WasteHeapVisuals? _wasteHeap;

    /// <summary>The food in it, for a Granary; null for any other.</summary>
    [Export] private Granary.GranaryVisuals? _granary;

    /// <summary>What an Air Post has left to make air of; null for any other.</summary>
    [Export] private AirPost.AirPostVisuals? _airPost;

    /// <summary>The shelf of a Commons; null for every other building.</summary>
    [Export] private Commons.CommonsVisuals? _commons;

    /// <summary>The flags, the counter and the lamp of a Market Post; null for every other building.</summary>
    [Export] private MarketPost.MarketPostVisuals? _marketPost;

    /// <summary>What lies on the shelves of a Waystation; null for every other building.</summary>
    [Export] private Waystation.WaystationVisuals? _waystation;

    /// <summary>What it was made as a home; null for one that shows no such upgrade.</summary>
    [Export] private House.HomeVisuals? _home;

    /// <summary>The smoke everyone sees while it burns; null for one without any of its own.</summary>
    [Export] private GpuParticles3D? _smoke;

    /// <summary>What shows that it was made Bigger or Cleaner or is folded; null on one that wasn't.</summary>
    public UpgradeVisuals? UpgradeVisuals => _upgradeVisuals;

    /// <summary>What shows an upper floor or a stove; null for any building but a home that has them.</summary>
    public House.HomeVisuals? HomeVisuals => _home;

    /// <summary>The Goods that lie here; null where Goods lie in a Stockpile.</summary>
    public GoodsPallets? GoodsPallets { get; private set; }

    /// <summary>The signs before it; null while it never had any.</summary>
    public WorkSigns? WorkSigns { get; private set; }

    /// <summary>The snow on it; null in a world without any.</summary>
    public RoofSnow? Snow { get; private set; }

    /// <summary>The hatch of the cellar under it; null while it never had one.</summary>
    public StormCellar.CellarVisuals? Cellar { get; private set; }

    /// <summary>Its lamps, its smoke and its shade; null where it has no part in a network.</summary>
    public BuildingPowerVisuals? PowerVisuals { get; private set; }

    /// <summary>Where wires reach it.</summary>
    public Vector3 WirePoint => PowerVisuals?.WirePoint ?? GlobalPosition;

    /// <summary>Applies the owning side's material to all authored side material slots and the construction core.</summary>
    public void ApplySideMaterials(SideId ownerSide)
    {
        StandardMaterial3D? mat = (_sidePalette ?? SidePaletteResource.Default).Of(ownerSide).BuildingMaterial;
        if (mat == null)
        {
            return;
        }

        for (int i = 0; i < _sideMaterialSlots.Length; i++)
        {
            MeshInstance3D? mesh = _sideMaterialSlots[i];
            if (mesh != null && GodotObject.IsInstanceValid(mesh))
            {
                mesh.MaterialOverride = mat;
            }
        }

        _constructionVisuals?.ApplySideMaterial(mat);
    }

    /// <summary>Shows what stands around the building at <paramref name="level"/> of its Side's Rule state; nothing at 0.</summary>
    public void ShowLevel(int level)
    {
        for (int i = 0; i < _levelVisuals.Length; i++)
        {
            _levelVisuals[i].Visible = i < level;
        }
    }

    /// <summary>Puts what lies in the building on pallets in front of it; a Match mode with a Stockpile never has any.</summary>
    private void ShowGoods(BuildingView view)
    {
        ValueList<StoreView> stores = view.Stores;
        if (_commons != null && view.IsUnderConstruction != true)
        {
            MatchConfig? config = MatchController.FindFor(this)?.Config;
            _commons.Show(view.Commons, stores, config?.MoodOf(view.Side), config?.Goods ?? MatchGoods.Shipped);
            GoodsPallets?.Show([], _footprintSize, MatchGoods.Shipped);
            return;
        }

        if (_wasteHeap != null)
        {
            _wasteHeap.Show(stores, Definition?.HeapRoom ?? 0, MatchController.FindFor(this)?.Config?.Goods ?? MatchGoods.Shipped);
            return;
        }

        if (_airPost != null && view.IsUnderConstruction != true)
        {
            _airPost.Show(view.Conditions, stores);
            return;
        }

        if (_waystation != null && view.IsUnderConstruction != true)
        {
            _waystation.Show(stores, MatchController.FindFor(this)?.Config?.Goods ?? MatchGoods.Shipped);
            GoodsPallets?.Show([], _footprintSize, MatchGoods.Shipped);
            return;
        }

        if (_granary != null)
        {
            _granary.Show(stores, Definition?.FoodRoom ?? 0);
            return;
        }

        if (_marketPost != null && view.IsUnderConstruction != true)
        {
            _marketPost.Show(view.Guests, stores, MatchController.FindFor(this)?.Config?.Goods ?? MatchGoods.Shipped);
            stores = [.. stores.Where(store => store.Role is not (StoreRole.Counter or StoreRole.Guests))];
        }

        if (stores.Count > 0 || GoodsPallets != null)
        {
            if (GoodsPallets == null)
            {
                GoodsPallets = GoodsPallets.Create(this);
                // Before the front of a crane there is only air.
                GoodsPallets.RotationDegrees = Definition?.KnowHow?.Link is { Foot.Length: > 0 } ? new Vector3(0f, 180f, 0f) : Vector3.Zero;
            }

            if (!GoodsPallets.IsShowing(stores))
            {
                GoodsPallets.Show(stores, _footprintSize, MatchController.FindFor(this)?.Config?.Goods ?? MatchGoods.Shipped);
            }
        }
    }

    /// <summary>Stands the building where <paramref name="view"/> has it, once that is somewhere else than before: it was folded and opened there.</summary>
    private void ShowPlace(BuildingView view)
    {
        if (_shownAt is { } before && before != (view.Position, view.Yaw))
        {
            Position = view.Position.ToGodot();
            Rotation = new Vector3(0f, view.Yaw, 0f);
        }

        _shownAt = (view.Position, view.Yaw);
    }

    private void ShowSigns(KnowHowView? shown)
    {
        if (WorkSigns != null || shown is { IsTied: true } or { RushSeconds: not null } or { HasSign: true } or { MasterPercent: not null } || (shown is { IsCopy: true } && _isUnderConstruction))
        {
            WorkSigns ??= WorkSigns.Create(this, _footprintSize);
            WorkSigns.Show(shown, shown?.Promised == null ? null : MatchController.FindFor(this)?.Config.Goods, _isUnderConstruction, (_sidePalette ?? SidePaletteResource.Default).Of(Side).BuildingMaterial);
        }

        if (Cellar != null || shown is { CellarPlaces: > 0 })
        {
            Cellar ??= StormCellar.CellarVisuals.Create(this, _footprintSize);
            Cellar.Show(shown);
        }
    }

    /// <summary>Shows lamps, fire and jars once it has a part in a network; a Match mode without power never makes any.</summary>
    private void ShowPower(BuildingPowerView? power)
    {
        if (power == null || _operationalVisuals == null)
        {
            // While it is made anew after a Replay went back, its meshes are hidden and the lamps with them.
            return;
        }

        PowerVisuals ??= BuildingPowerVisuals.Create(_operationalVisuals, _footprintSize, _powerLamp, _wirePoint, _smokePoint);
        BuildingPowerDefinition? own = Definition?.Power;
        if (own?.Drive != null)
        {
            // It is part of no network: neither a wire nor its shade says anything about it.
            PowerVisuals.Show(power, stores: false, standsStill: false, isWired: false);
            return;
        }

        bool standsStill = own != null || power.Detail?.NeedsPower == true || (power.Detail == null && Config?.FactionOf(Side).Power?.StandsStillWithout == true);
        PowerVisuals.Show(power, own is { Stores: > 0 }, standsStill, isWired: standsStill || power.Look != PowerLook.Dark || power.Detail?.Island != null);
    }

    private void ShowSnow(BuildingConditionFlags conditions)
    {
        if (Snow == null && _operationalVisuals != null && Config?.PlayedEnvironment.Look is { RoofSnow: not null } look)
        {
            Snow = new RoofSnow(this, _operationalVisuals, _sideMaterialSlots, look, isBare: IsResourceStation);
        }

        Snow?.Show(conditions, _footprintSize);
    }

    private void ShowUpgrade(UpgradeView? upgrade, bool isFolded)
    {
        _home?.Show(upgrade is { IsClosed: false } ? upgrade.Kind : UpgradeKind.None);
        if (upgrade != null || isFolded)
        {
            _upgradeVisuals ??= UpgradeVisuals.Create(this, _footprintSize);
            if (Definition?.Shelter != null || Definition?.GreatStudy != null)
            {
                // It has a model of its own for when it is Bigger.
                _upgradeVisuals.ShowScaffold(isFolded || upgrade is { IsClosed: true });
                return;
            }

            _upgradeVisuals.Show(upgrade, isFolded, _operationalVisuals, stretches: Config is { Mode: DefinitionId mode } && MatchConfig.FindMode(mode)?.Economy != null);
        }
        else if (_upgradeVisuals != null)
        {
            // It was folded and has opened, or a Replay went back to before it was upgraded.
            _upgradeVisuals.QueueFree();
            _upgradeVisuals = null;
            if (_operationalVisuals != null)
            {
                _operationalVisuals.Scale = Vector3.One;
            }
        }
    }

    /// <summary>Shows only the operational meshes for <paramref name="ownerSide"/> (used by build-bar preview rendering).</summary>
    public void ShowOperationalPreview(SideId ownerSide)
    {
        ApplySideMaterials(ownerSide);
        if (_operationalVisuals != null && GodotObject.IsInstanceValid(_operationalVisuals))
        {
            _operationalVisuals.Visible = true;
        }

        Node3D? conVis = ConstructionVisuals;
        if (conVis != null && GodotObject.IsInstanceValid(conVis))
        {
            conVis.Visible = false;
        }

        if (_selectionOutline != null && GodotObject.IsInstanceValid(_selectionOutline))
        {
            _selectionOutline.Visible = false;
        }
    }

    private void ApplyVisualState()
    {
        Node3D? opVis = OperationalVisuals;
        if (opVis != null && GodotObject.IsInstanceValid(opVis))
        {
            opVis.Visible = !_isUnderConstruction;
        }

        Node3D? conVis = ConstructionVisuals;
        if (conVis != null && GodotObject.IsInstanceValid(conVis))
        {
            conVis.Visible = _isUnderConstruction;
        }

        ReapplyPlayerVisibility();
    }

    private void ApplyFootprintGeometry(Vector2 footprint)
    {
        if (footprint.X <= 0.01f || footprint.Y <= 0.01f)
        {
            return;
        }

        CollisionShape3D? shapeNode = _hitShape;
        if (shapeNode == null && _hitBody != null && GodotObject.IsInstanceValid(_hitBody))
        {
            int childCount = _hitBody.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (_hitBody.GetChild(i) is CollisionShape3D childShape)
                {
                    shapeNode = childShape;
                    break;
                }
            }
        }

        if (shapeNode != null && GodotObject.IsInstanceValid(shapeNode) && shapeNode.Shape is BoxShape3D existingBox
            && (!Mathf.IsEqualApprox(existingBox.Size.X, footprint.X) || !Mathf.IsEqualApprox(existingBox.Size.Z, footprint.Y)))
        {
            shapeNode.Shape = new BoxShape3D { Size = new Vector3(footprint.X, existingBox.Size.Y, footprint.Y) };
        }
    }

    private void UpdateConstructionVisualProgress()
    {
        if (_constructionVisuals != null && GodotObject.IsInstanceValid(_constructionVisuals))
        {
            _constructionVisuals.SetProgress(ConstructionProgress);
        }
    }
}
