namespace NexusClash.Entities.Deposits;

public sealed partial class Deposit
{
    /// <summary>Puts the Deposit back to <paramref name="remaining"/> yield from a keyframe (ADR 0009), refilling or depleting it.</summary>
    internal void RestoreKeyframeYield(int remaining)
    {
        bool wasDepleted = IsDepleted;
        _remainingYield = Godot.Mathf.Clamp(remaining, 0, _maxYield);
        UpdateVisualScale();
        if (wasDepleted != IsDepleted)
        {
            ApplyDepletedState(IsDepleted);
        }

        Changed?.Invoke(this);
    }
}
