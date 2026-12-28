using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.World;

namespace NexusClash.Entities;

/// <summary>Base class for both sides' entities with health, visibility, selection, and a world health bar.</summary>
public abstract partial class SideEntity : Node3D, ICastTarget
{

    [Export] private SideId _side = SideId.Cyan;
    [Export] private string _displayName = "Entity";
    [Export] private int _maxHp = 100;
    [Export] private float _sightRange = 10f;
    [Export] private WorldHealthBar? _worldHealthBar;

    private Node3D? _selectionIndicator;
    private EntityId _id;
    private int _currentHp = 100;
    private bool _isSelected;
    private bool _hasDied;
    private bool _isVisibleToPlayer = true;
    private bool _visibilityInitialized;

    public event Action<SideEntity>? HealthChanged;
    public event Action<SideEntity, int>? Damaged;
    public event Action<SideEntity>? Died;

    /// <summary>The entity id in the match this node draws, or none before it is bound (or shown from a LAN Guest's view).</summary>
    public EntityId Id => _id;
    public SideId Side => _side;
    public string DisplayName => _displayName;
    public int MaxHp => _maxHp;
    public int CurrentHp => _currentHp;
    public float SightRange => _sightRange;
    public float HealthFraction => _maxHp > 0 ? Mathf.Clamp(_currentHp / (float)_maxHp, 0f, 1f) : 0f;
    public bool IsSelected => _isSelected;
    public bool IsAlive => !_hasDied && _currentHp > 0;
    public bool IsDamaged => IsAlive && _currentHp < _maxHp;
    public bool IsVisibleToPlayer => _isVisibleToPlayer;
    public virtual float HealthBarHeight => 2.2f;
    public virtual float HealthBarWidth => 1.3f;

    public override void _Ready()
    {
        if (_currentHp <= 0 && !_hasDied)
        {
            _currentHp = Mathf.Max(1, _maxHp);
        }

        SetSelected(_isSelected);
        RefreshHealthBar();
    }

    public void InitializeEntity(SideId ownerSide, string entityName, int entityMaxHp, float entitySightRange = -1f)
    {
        _side = ownerSide;
        _displayName = entityName;
        _maxHp = Mathf.Max(1, entityMaxHp);
        if (entitySightRange > 0f)
        {
            _sightRange = entitySightRange;
        }
        _currentHp = _maxHp;
        _hasDied = false;
        SetSelected(_isSelected);
        HealthChanged?.Invoke(this);
        RefreshHealthBar();
    }

    public void SetSightRange(float range)
    {
        _sightRange = Mathf.Max(0f, range);
    }

    /// <summary>Sets the entity id this node draws: when bound to the match, or shown from a LAN Guest's view.</summary>
    internal void SetId(EntityId id)
    {
        _id = id;
    }

    /// <summary>Shows health from a LAN Guest's view of the Host's entity.</summary>
    internal void ShowHealth(int currentHp, int maxHp)
    {
        _maxHp = Mathf.Max(1, maxHp);
        int clamped = Mathf.Clamp(currentHp, 0, _maxHp);
        bool changed = _currentHp != clamped;
        _currentHp = clamped;
        _hasDied = _currentHp <= 0;
        if (changed)
        {
            HealthChanged?.Invoke(this);
            RefreshHealthBar();
        }
    }

    public void SetVisibleToPlayer(bool visible)
    {
        if (_visibilityInitialized && _isVisibleToPlayer == visible)
        {
            return;
        }

        _visibilityInitialized = true;
        _isVisibleToPlayer = visible;
        ApplyPlayerVisibilityToVisuals(this, visible);
        RefreshHealthBar();
    }

    protected void ReapplyPlayerVisibility()
    {
        if (!_visibilityInitialized)
        {
            return;
        }

        ApplyPlayerVisibilityToVisuals(this, _isVisibleToPlayer);
    }

    private void ApplyPlayerVisibilityToVisuals(Node root, bool visible)
    {
        foreach (Node child in root.GetChildren())
        {
            if (KeepsOwnVisibility(child))
            {
                continue;
            }

            if (child is VisualInstance3D visual)
            {
                visual.Visible = visible;
            }

            ApplyPlayerVisibilityToVisuals(child, visible);
        }
    }

    /// <summary>
    /// True for a child that shows and hides by its own state rather than with the entity's
    /// visibility to the player: the selection indicator, the health bar and what a subclass adds.
    /// </summary>
    protected virtual bool KeepsOwnVisibility(Node child) => child == _selectionIndicator || child == _worldHealthBar;

    public virtual Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition)
    {
        Vector3 pos = IsInsideTree() ? GlobalPosition : Position;
        return new Vector3(pos.X, pos.Y, pos.Z);
    }

    public float GetHorizontalDistanceToEdge(Vector3 fromWorldPosition)
    {
        Vector3 edge = GetClosestEdgePoint(fromWorldPosition);
        float dx = fromWorldPosition.X - edge.X;
        float dz = fromWorldPosition.Z - edge.Z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Shows this entity's death (the destroyed cue and effects, then the view goes) once the match says it was destroyed.</summary>
    internal void ShowDestroyed()
    {
        if (IsAlive)
        {
            ApplyDamage(0, CurrentHp);
        }
    }

    /// <summary>Shows a hit on a node outside any match (screenshot previews); a match's views only draw its HP.</summary>
    internal void ShowUnboundHit(int amount)
    {
        if (amount > 0 && IsAlive)
        {
            ApplyDamage(Mathf.Max(0, _currentHp - amount), amount);
        }
    }

    /// <summary>
    /// Shows a hit of <paramref name="amount"/> that left <paramref name="hpAfter"/> HP: events, the
    /// hit cue, the health bar and, at zero, the death. For entities whose HP the simulation keeps.
    /// </summary>
    protected void ApplyDamage(int hpAfter, int amount)
    {
        _currentHp = Mathf.Clamp(hpAfter, 0, _maxHp);
        HealthChanged?.Invoke(this);
        Damaged?.Invoke(this, amount);
        if (_isVisibleToPlayer)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Hit);
        }
        RefreshHealthBar();

        if (_currentHp <= 0)
        {
            _hasDied = true;
            if (_isSelected)
            {
                SetSelected(false);
            }

            OnBeforeDeath();
            Died?.Invoke(this);
            OnDeath();
        }
    }

    /// <summary>Shows a hit the match dealt (a shot or melee blow) that left <paramref name="hpAfter"/> HP; nothing once dead.</summary>
    internal void ShowHit(int hpAfter, int amount)
    {
        if (IsAlive)
        {
            ApplyDamage(hpAfter, amount);
        }
    }

    /// <summary>Takes the HP the simulation holds without a hit (recovery): only the health events and bar.</summary>
    protected void SyncHp(int hp, int maxHp)
    {
        int clamped = Mathf.Clamp(hp, 0, Mathf.Max(1, maxHp));
        if (clamped == _currentHp && maxHp == _maxHp)
        {
            return;
        }

        _maxHp = Mathf.Max(1, maxHp);
        _currentHp = clamped;
        HealthChanged?.Invoke(this);
        RefreshHealthBar();
    }

    /// <summary>Marks this entity gone from the match without dying: no <see cref="Died"/>, no damage.</summary>
    protected void MarkRemoved()
    {
        if (_hasDied)
        {
            return;
        }

        _hasDied = true;
        if (_isSelected)
        {
            SetSelected(false);
        }

        RefreshHealthBar();
    }

    protected virtual void OnBeforeDeath()
    {
    }

    protected virtual void OnDeath()
    {
    }

    public void SetSelectionIndicator(Node3D? indicator)
    {
        _selectionIndicator = indicator;
        if (_selectionIndicator != null && GodotObject.IsInstanceValid(_selectionIndicator))
        {
            _selectionIndicator.Visible = _isSelected;
        }
    }

    public virtual void SetSelected(bool selected)
    {
        _isSelected = selected;
        if (_selectionIndicator != null && GodotObject.IsInstanceValid(_selectionIndicator))
        {
            _selectionIndicator.Visible = selected;
        }
        RefreshHealthBar();
    }

    public WorldHealthBar? WorldHealthBar => _worldHealthBar;

    private void RefreshHealthBar()
    {
        if (_worldHealthBar == null || !GodotObject.IsInstanceValid(_worldHealthBar))
        {
            if (!IsAlive || !_isVisibleToPlayer || !WorldHealthBar.IsAskedFor(this, App.GameSettings.From(this)))
            {
                return;
            }

            _worldHealthBar = WorldHealthBar.Create(this);
        }

        _worldHealthBar.BindEntity(this);
        _worldHealthBar.Refresh();
    }
}
