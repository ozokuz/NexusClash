using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;

namespace NexusClash.Cards.Props;

/// <summary>
/// What a card puts by its building. Its root is there from the notice on, for as long as the card or its Tell is; the rest only while the card works. Its front is along +Z.
/// While the viewer may look into the Tell, a click on it does that (<see cref="Player.HumanPlayerInput"/>).
/// </summary>
public sealed partial class CardProp : Node3D
{
    /// <summary>What shows only while the card works; null for nothing.</summary>
    [Export] private Node3D? _working;

    /// <summary>What a click has to hit to find the Tell; null for a card without one.</summary>
    [Export] private CollisionObject3D? _tellBody;

    /// <summary>Names the sender for a Spectator; null for a card without a Tell.</summary>
    [Export] private Label3D? _senderLabel;

    /// <summary>Where it stands from the middle of the Exchange when it stands there, and how far from that each further one like it.</summary>
    [Export] private Vector3 _atExchange;
    [Export] private Vector3 _nextAtExchange;

    /// <summary>It stands before the Exchange though its card is on a whole Side, whose HQ it would stand at otherwise.</summary>
    [Export] public bool StandsAtExchange { get; private set; }

    /// <summary>Who comes walking until the card begins to work, and how fast, in metres a second; null for nobody.</summary>
    [Export] private Node3D? _walker;
    [Export] private float _walkSpeed;

    /// <summary>The Tell the viewer finds here; null when there is none, or none for this viewer.</summary>
    public TellView? Tell { get; private set; }

    public bool ShowsWorking => _working is { Visible: true };

    /// <summary>How far whoever comes walking still is from the building, in metres; 0 when nobody does.</summary>
    public float WalkerMetersAway => _walker?.Position.Z ?? 0f;

    /// <summary>What a Spectator reads over it; empty for a player.</summary>
    public string SenderText => _senderLabel is { Visible: true } label ? label.Text : string.Empty;

    /// <summary>Stands number <paramref name="index"/> of those like it before the <paramref name="exchange"/>, whose front is along -Z.</summary>
    public void StandAt(Vector3 exchange, int index)
    {
        Position = exchange + _atExchange + (_nextAtExchange * index);
        Rotation = new Vector3(0f, Mathf.Pi, 0f);
    }

    /// <param name="isWorking">Whether the card works now.</param>
    /// <param name="tell">The Tell the viewer knows of; null for none.</param>
    /// <param name="startsInSeconds">How long until it does.</param>
    public void ShowState(bool isWorking, TellView? tell, float startsInSeconds = 0f)
    {
        Tell = tell;
        if (_walker != null)
        {
            _walker.Position = new Vector3(0f, 0f, startsInSeconds * _walkSpeed);
        }

        if (_working != null)
        {
            _working.Visible = isWorking;
        }

        // Without a Tell a click there means the building.
        if (_tellBody != null)
        {
            _tellBody.CollisionLayer = tell != null ? 1u : 0u;
        }

        if (_senderLabel != null)
        {
            _senderLabel.Visible = tell?.Sender != null;
            if (tell?.Sender is SideId sender)
            {
                _senderLabel.Text = $"Sent by {SideNames.Of(sender)}";
                _senderLabel.Modulate = SidePaletteResource.Default.Of(sender).Colour;
            }
        }
    }
}
