using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Ui.World;

namespace NexusClash.Entities;

/// <summary>Base class for both sides' entities with health, visibility, selection, and a world health bar.</summary>
public abstract partial class SideEntity : Node3D
{
    private const float HealRoundingEpsilon = 0.0001f;

    [Export] private SideId _side = SideId.Cyan;
    [Export] private string _displayName = "Entity";
    [Export] private int _maxHp = 100;
    [Export] private float _sightRange = 10f;
    [Export] private WorldHealthBar? _worldHealthBar;

    private Node3D? _selectionIndicator;
    private int _netId;
    private int _currentHp = 100;
    private float _secondsSinceLastDamage;
    private float _healRemainder;
    private bool _isSelected;
    private bool _hasDied;
    private bool _isVisibleToPlayer = true;
    private bool _visibilityInitialized;

    public event Action<SideEntity>? HealthChanged;
    public event Action<SideEntity, int>? Damaged;
    public event Action<SideEntity>? Died;

    /// <summary>Adds what every entity shares to the state hash: identity, health and where it stands.</summary>
    protected void AppendEntityStateHash(StateHasher hasher)
    {
        hasher.Add(_netId);
        hasher.Add((int)_side);
        hasher.Add(_maxHp);
        hasher.Add(_currentHp);
        hasher.Add(_secondsSinceLastDamage);
        hasher.Add(_healRemainder);
        hasher.Add(_hasDied);
        hasher.Add(IsInsideTree() ? GlobalPosition : Position);
        hasher.Add(Rotation.Y);
    }

    public int NetId => _netId;
    public SideId Side => _side;
    public string DisplayName => _displayName;
    public int MaxHp => _maxHp;
    public int CurrentHp => _currentHp;
    public float SecondsSinceLastDamage => _secondsSinceLastDamage;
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
        _secondsSinceLastDamage = 0f;
        _healRemainder = 0f;
        _hasDied = false;
        SetSelected(_isSelected);
        HealthChanged?.Invoke(this);
        RefreshHealthBar();
    }

    public void SetSightRange(float range)
    {
        _sightRange = Mathf.Max(0f, range);
    }

    internal void SetNetId(int id)
    {
        _netId = id;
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
            if (child == _selectionIndicator || child == _worldHealthBar)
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

    public virtual void TakeDamage(int amount)
    {
        if (amount <= 0 || !IsAlive)
        {
            return;
        }

        ApplyDamage(Mathf.Max(0, _currentHp - amount), amount);
    }

    /// <summary>
    /// Shows a hit of <paramref name="amount"/> that left <paramref name="hpAfter"/> HP: events, the
    /// hit cue, the health bar and, at zero, the death. For entities whose HP the simulation keeps.
    /// </summary>
    protected void ApplyDamage(int hpAfter, int amount)
    {
        _currentHp = Mathf.Clamp(hpAfter, 0, _maxHp);
        _secondsSinceLastDamage = 0f;
        _healRemainder = 0f;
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

    public virtual int Heal(int amount)
    {
        if (amount <= 0 || !IsAlive || _currentHp >= _maxHp)
        {
            return 0;
        }

        int before = _currentHp;
        _currentHp = Mathf.Min(_maxHp, _currentHp + amount);
        int healed = _currentHp - before;
        if (_currentHp >= _maxHp)
        {
            _healRemainder = 0f;
        }

        if (healed > 0)
        {
            HealthChanged?.Invoke(this);
            RefreshHealthBar();
        }

        return healed;
    }

    protected float AdvanceRecoveryTimer(float deltaTime, float delaySeconds)
    {
        if (!IsAlive || deltaTime <= 0f)
        {
            return 0f;
        }

        float previous = _secondsSinceLastDamage;
        _secondsSinceLastDamage += deltaTime;

        float requiredDelay = Mathf.Max(0f, delaySeconds);
        if (_secondsSinceLastDamage < requiredDelay)
        {
            _healRemainder = 0f;
            return 0f;
        }

        return previous >= requiredDelay
            ? deltaTime
            : Mathf.Max(0f, _secondsSinceLastDamage - requiredDelay);
    }

    protected int ApplyFractionalHealing(float hpDelta)
    {
        if (!IsAlive || !IsDamaged || hpDelta <= 0f)
        {
            _healRemainder = 0f;
            return 0;
        }

        _healRemainder += hpDelta;
        int wholeHp = Mathf.FloorToInt(_healRemainder + HealRoundingEpsilon);
        if (wholeHp <= 0)
        {
            return 0;
        }

        _healRemainder = Mathf.Max(0f, _healRemainder - wholeHp);
        return Heal(wholeHp);
    }

    protected void ClearHealRemainder()
    {
        _healRemainder = 0f;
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
            if (!IsAlive || !_isVisibleToPlayer || (!_isSelected && !IsDamaged))
            {
                return;
            }

            _worldHealthBar = WorldHealthBar.Create(this);
        }

        _worldHealthBar.BindEntity(this);
        _worldHealthBar.Refresh();
    }
}
