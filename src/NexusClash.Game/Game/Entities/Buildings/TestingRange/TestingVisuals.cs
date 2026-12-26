using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.TestingRange;

/// <summary>
/// What stands on the bed of a Testing Range: what its player chose to test, which jolts and smokes while a test is on. A rival sees that there is one, and always the same machine,
/// because it isn't told what is tested.
/// </summary>
public sealed partial class TestingVisuals : KnowHowVisuals
{
    /// <summary>The machine for each of its tests, in their order; two can have the same.</summary>
    [Export] private Node3D[] _tested = [];
    [Export] private Node3D[] _places = [];
    [Export] private GpuParticles3D _smoke = null!;

    /// <summary>How far a jolt goes back, in metres, and how long it is from one to the next.</summary>
    [Export] private float _jolt = 0.22f;
    [Export] private float _joltSeconds = 1.6f;

    private CrewFigures _crew = null!;
    private Vector3[] _rest = [];
    private double _time;

    public bool IsTesting { get; private set; }
    public int ShownCrew => _crew.Count;

    /// <summary>Which test the machine on the bed is for.</summary>
    public int Shown { get; private set; }

    public override void _Ready()
    {
        _crew = new CrewFigures(_places);
        _rest = System.Array.ConvertAll(_tested, machine => machine.Position);
        base._Ready();
    }

    public override void _Process(double delta)
    {
        if (!IsTesting)
        {
            return;
        }

        // Back at once, then slowly forward again.
        _time = (_time + delta) % _joltSeconds;
        float back = _jolt * Mathf.Max(0f, 1f - (2f * (float)_time / _joltSeconds));
        _tested[Shown].Position = _rest[Shown] + (Vector3.Left * back);
    }

    protected override void Show(BuildingView building)
    {
        bool isTesting = building.Learning?.IsTesting == true;
        int shown = Mathf.Clamp(building.Detail?.Learning?.Test ?? 0, 0, _tested.Length - 1);
        if (!isTesting || shown != Shown)
        {
            _tested[Shown].Position = _rest[Shown];
        }

        (IsTesting, Shown, _smoke.Emitting) = (isTesting, shown, isTesting);
        foreach (Node3D machine in _tested)
        {
            machine.Visible = machine == _tested[shown];
        }

        _crew.Show(building, Match?.Config);
    }
}
