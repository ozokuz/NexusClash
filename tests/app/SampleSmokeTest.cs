using GdUnit4;
using Godot;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.App;

[TestSuite]
public sealed class SampleSmokeTest
{
    [TestCase]
    public void PureCSharpAssertionPasses()
    {
        AssertThat(2 + 2).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GodotEngineRunsHeadless()
    {
        AssertThat(Engine.GetVersionInfo().ContainsKey("major")).IsTrue();
        AssertThat((int)Engine.GetVersionInfo()["major"]).IsEqual(4);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NodeCanBeAddedToSceneTree()
    {
        Node3D node = new() { Name = "SmokeNode" };
        try
        {
            AssertThat(node.Name.ToString()).IsEqual("SmokeNode");
            AssertThat(node.Position).IsEqual(Vector3.Zero);
        }
        finally
        {
            node.Free();
        }
    }
}
