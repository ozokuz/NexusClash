using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Ui.World;

namespace NexusClash.Entities;

/// <summary>Base class for both sides' entities with health, visibility, selection, and a world health bar.</summary>
public abstract partial class SideEntity : Node3D
{
    private const float HealRoundingEpsilon = 0.0001f;

    [Export] private SideId side = SideId.Cyan;
    [Export] private string displayName = "Entity";
    [Export] private int maxHp = 100;
    [Export] private float sightRange = 10f;
    [Export] private WorldHealthBar? worldHealthBar;

    private Node3D? selectionIndicator;
    private int netId;
    private int currentHp = 100;
    private float secondsSinceLastDamage;
    private float healRemainder;
    private bool isSelected;
    private bool hasDied;
    private bool isVisibleToPlayer = true;
    private bool visibilityInitialized;

    public event Action<SideEntity>? HealthChanged;
    public event Action<SideEntity, int>? Damaged;
    public event Action<SideEntity>? Died;

    /// <summary>Adds what every entity shares to the state hash: identity, health and where it stands.</summary>
    protected void AppendEntityStateHash(StateHasher hasher)
    {
        hasher.Add(netId);
        hasher.Add((int)side);
        hasher.Add(maxHp);
        hasher.Add(currentHp);
        hasher.Add(secondsSinceLastDamage);
        hasher.Add(healRemainder);
        hasher.Add(hasDied);
        hasher.Add(IsInsideTree() ? GlobalPosition : Position);
        hasher.Add(Rotation.Y);
    }

    public int NetId => netId;
    public SideId Side => side;
    public string DisplayName => displayName;
    public int MaxHp => maxHp;
    public int CurrentHp => currentHp;
    public float SecondsSinceLastDamage => secondsSinceLastDamage;
    public float SightRange => sightRange;
    public float HealthFraction => maxHp > 0 ? Mathf.Clamp(currentHp / (float)maxHp, 0f, 1f) : 0f;
    public bool IsSelected => isSelected;
    public bool IsAlive => !hasDied && currentHp > 0;
    public bool IsDamaged => IsAlive && currentHp < maxHp;
    public bool IsVisibleToPlayer => isVisibleToPlayer;
    public virtual float HealthBarHeight => 2.2f;
    public virtual float HealthBarWidth => 1.3f;

    public override void _Ready()
    {
        if (currentHp <= 0 && !hasDied)
        {
            currentHp = Mathf.Max(1, maxHp);
        }

        SetSelected(isSelected);
        RefreshHealthBar();
    }

    public void InitializeEntity(SideId ownerSide, string entityName, int entityMaxHp, float entitySightRange = -1f)
    {
        side = ownerSide;
        displayName = entityName;
        maxHp = Mathf.Max(1, entityMaxHp);
        if (entitySightRange > 0f)
        {
            sightRange = entitySightRange;
        }
        currentHp = maxHp;
        secondsSinceLastDamage = 0f;
        healRemainder = 0f;
        hasDied = false;
        SetSelected(isSelected);
        HealthChanged?.Invoke(this);
        RefreshHealthBar();
    }

    public void SetSightRange(float range)
    {
        sightRange = Mathf.Max(0f, range);
    }

    internal void SetNetId(int id)
    {
        netId = id;
    }

    internal void ApplyReplicatedHealth(int replicatedCurrentHp, int replicatedMaxHp)
    {
        maxHp = Mathf.Max(1, replicatedMaxHp);
        int clamped = Mathf.Clamp(replicatedCurrentHp, 0, maxHp);
        bool changed = currentHp != clamped;
        currentHp = clamped;
        hasDied = currentHp <= 0;
        if (changed)
        {
            HealthChanged?.Invoke(this);
            RefreshHealthBar();
        }
    }

    public void SetVisibleToPlayer(bool visible)
    {
        if (visibilityInitialized && isVisibleToPlayer == visible)
        {
            return;
        }

        visibilityInitialized = true;
        isVisibleToPlayer = visible;
        ApplyPlayerVisibilityToVisuals(this, visible);
        RefreshHealthBar();
    }

    protected void ReapplyPlayerVisibility()
    {
        if (!visibilityInitialized)
        {
            return;
        }

        ApplyPlayerVisibilityToVisuals(this, isVisibleToPlayer);
    }

    private void ApplyPlayerVisibilityToVisuals(Node root, bool visible)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child == selectionIndicator || child == worldHealthBar)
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

        currentHp = Mathf.Max(0, currentHp - amount);
        secondsSinceLastDamage = 0f;
        healRemainder = 0f;
        HealthChanged?.Invoke(this);
        Damaged?.Invoke(this, amount);
        if (isVisibleToPlayer)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Hit);
        }
        RefreshHealthBar();

        if (currentHp <= 0)
        {
            hasDied = true;
            if (isSelected)
            {
                SetSelected(false);
            }

            OnBeforeDeath();
            Died?.Invoke(this);
            OnDeath();
        }
    }

    public int Heal(int amount)
    {
        if (amount <= 0 || !IsAlive || currentHp >= maxHp)
        {
            return 0;
        }

        int before = currentHp;
        currentHp = Mathf.Min(maxHp, currentHp + amount);
        int healed = currentHp - before;
        if (currentHp >= maxHp)
        {
            healRemainder = 0f;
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

        float previous = secondsSinceLastDamage;
        secondsSinceLastDamage += deltaTime;

        float requiredDelay = Mathf.Max(0f, delaySeconds);
        if (secondsSinceLastDamage < requiredDelay)
        {
            healRemainder = 0f;
            return 0f;
        }

        return previous >= requiredDelay
            ? deltaTime
            : Mathf.Max(0f, secondsSinceLastDamage - requiredDelay);
    }

    protected int ApplyFractionalHealing(float hpDelta)
    {
        if (!IsAlive || !IsDamaged || hpDelta <= 0f)
        {
            healRemainder = 0f;
            return 0;
        }

        healRemainder += hpDelta;
        int wholeHp = Mathf.FloorToInt(healRemainder + HealRoundingEpsilon);
        if (wholeHp <= 0)
        {
            return 0;
        }

        healRemainder = Mathf.Max(0f, healRemainder - wholeHp);
        return Heal(wholeHp);
    }

    protected void ClearHealRemainder()
    {
        healRemainder = 0f;
    }

    /// <summary>Marks this entity gone from the match without dying: no <see cref="Died"/>, no damage.</summary>
    protected void MarkRemoved()
    {
        if (hasDied)
        {
            return;
        }

        hasDied = true;
        if (isSelected)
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
        selectionIndicator = indicator;
        if (selectionIndicator != null && GodotObject.IsInstanceValid(selectionIndicator))
        {
            selectionIndicator.Visible = isSelected;
        }
    }

    public virtual void SetSelected(bool selected)
    {
        isSelected = selected;
        if (selectionIndicator != null && GodotObject.IsInstanceValid(selectionIndicator))
        {
            selectionIndicator.Visible = selected;
        }
        RefreshHealthBar();
    }

    public WorldHealthBar? WorldHealthBar => worldHealthBar;

    private void RefreshHealthBar()
    {
        if (worldHealthBar == null || !GodotObject.IsInstanceValid(worldHealthBar))
        {
            if (!IsAlive || !isVisibleToPlayer || (!isSelected && !IsDamaged))
            {
                return;
            }

            worldHealthBar = WorldHealthBar.Create(this);
        }

        worldHealthBar.BindEntity(this);
        worldHealthBar.Refresh();
    }
}
