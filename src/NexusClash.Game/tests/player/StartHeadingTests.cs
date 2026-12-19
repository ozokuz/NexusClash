using GdUnit4;
using Godot;
using NexusClash.Player;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The Start heading looks from an HQ toward the Map centre.</summary>
[TestSuite]
public sealed class StartHeadingTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void LooksFromTheHqTowardTheMapCentre()
    {
        AssertThat(StartHeading.FromHq(new Vector3(0f, 0f, -30f))).IsEqualApprox(0f, 0.01f);
        AssertThat(StartHeading.FromHq(new Vector3(-30f, 0f, 0f))).IsEqualApprox(90f, 0.01f);
        AssertThat(StartHeading.FromHq(new Vector3(0f, 0f, 30f))).IsEqualApprox(180f, 0.01f);
        AssertThat(StartHeading.FromHq(new Vector3(30f, 0f, 0f))).IsEqualApprox(270f, 0.01f);
        AssertThat(StartHeading.FromHq(new Vector3(-20f, 4f, -20f))).IsEqualApprox(45f, 0.01f);
        AssertThat(StartHeading.FromHq(new Vector3(20f, 0f, 20f))).IsEqualApprox(225f, 0.01f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AnHqOnTheMapCentreFallsBackToTheDefault()
    {
        AssertThat(StartHeading.FromHq(new Vector3(0f, 2f, 0f))).IsEqual(StartHeading.Fallback);
    }
}
