using GdUnit4;
using Godot;
using NexusClash.Ui.Hud.Minimap;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Minimap;

/// <summary>The Minimap's quarter-turn orientation: chosen from the Start heading, a rotation, never a mirror.</summary>
[TestSuite]
public sealed class MinimapTerrainShadingTests
{
    private static readonly Vector2 _areaMin = new(-48f, -48f);
    private static readonly Vector2 _areaSize = new(96f, 96f);

    [TestCase]
    [RequireGodotRuntime]
    public void UpHeadingIsTheQuarterNearestTheStartHeading()
    {
        AssertThat(MinimapTerrainShading.UpHeadingFor(0f)).IsEqual(0);
        AssertThat(MinimapTerrainShading.UpHeadingFor(44f)).IsEqual(0);
        AssertThat(MinimapTerrainShading.UpHeadingFor(45f)).IsEqual(90);
        AssertThat(MinimapTerrainShading.UpHeadingFor(134f)).IsEqual(90);
        AssertThat(MinimapTerrainShading.UpHeadingFor(225f)).IsEqual(270);
        AssertThat(MinimapTerrainShading.UpHeadingFor(314f)).IsEqual(270);
        AssertThat(MinimapTerrainShading.UpHeadingFor(315f)).IsEqual(0);
        AssertThat(MinimapTerrainShading.UpHeadingFor(-10f)).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EachQuarterTurnPutsItsHeadingUpWithoutMirroring()
    {
        foreach (int upHeading in new[] { 0, 90, 180, 270 })
        {
            float rad = Mathf.DegToRad(upHeading);
            Vector3 forward = new(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 right = forward.Cross(Vector3.Up);

            Vector2 centre = MinimapTerrainShading.WorldToNormalized(Vector3.Zero, _areaMin, _areaSize, upHeading);
            Vector2 up = MinimapTerrainShading.WorldToNormalized(forward * 24f, _areaMin, _areaSize, upHeading) - centre;
            Vector2 side = MinimapTerrainShading.WorldToNormalized(right * 24f, _areaMin, _areaSize, upHeading) - centre;

            AssertThat(centre.DistanceTo(new Vector2(0.5f, 0.5f))).IsLess(0.001f);
            AssertThat(up.DistanceTo(new Vector2(0f, 0.25f))).IsLess(0.001f);
            AssertThat(side.DistanceTo(new Vector2(0.25f, 0f))).IsLess(0.001f);

            Vector3 world = new(-24f, 0f, 12f);
            Vector2 normalized = MinimapTerrainShading.WorldToNormalized(world, _areaMin, _areaSize, upHeading);
            AssertThat(MinimapTerrainShading.NormalizedToWorld(normalized, _areaMin, _areaSize, upHeading).DistanceTo(world)).IsLess(0.001f);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NinetyUpKeepsTheOldFortyFiveDegreeLayout()
    {
        // +Z to the right, +X up: the layout the 45° camera always had.
        Vector2 point = MinimapTerrainShading.WorldToNormalized(new Vector3(-24f, 0f, 12f), _areaMin, _areaSize, 90);
        AssertThat(point.DistanceTo(new Vector2(0.625f, 0.25f))).IsLess(0.001f);
    }
}
