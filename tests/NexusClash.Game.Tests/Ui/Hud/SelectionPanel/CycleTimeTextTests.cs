using GdUnit4;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>The selection panel tells how long a factory's cycle takes without rounding half a second away.</summary>
[TestSuite]
public sealed class CycleTimeTextTests
{
    [TestCase]
    public void ACycleShowsItsHalfSeconds()
    {
        AssertThat(StatusText.CycleTime(6f)).IsEqual("every 6s");
        AssertThat(StatusText.CycleTime(6.5f)).IsEqual("every 6.5s");
    }
}
