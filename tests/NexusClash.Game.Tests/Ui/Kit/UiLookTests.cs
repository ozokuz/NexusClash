using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Kit;

/// <summary>Every look can dress the whole UI: it has each colour, icon and surface that the shared theme names, and each that another look has.</summary>
[TestSuite]
public sealed class UiLookTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EveryLookHasAllThatTheThemeNames()
    {
        Theme theme = GameProjectSettings.LoadTheme();
        string[] colours = [.. theme.GetMeta("colours").AsGodotDictionary<string, string>().Values.Select(role => role.Split('@')[0]).Distinct()];
        string[] icons = [.. theme.GetMeta("icons").AsGodotDictionary<string, string>().Values.Distinct()];
        UiFrame[] frames = [.. theme.GetStyleboxTypeList().SelectMany(type => theme.GetStyleboxList(type).Select(name => theme.GetStylebox(name, type))).OfType<UiFrame>()];
        AssertThat(frames.Length).IsGreater(0);

        UiLook[] looks = [.. UiLook.Names.Select(UiLook.Named)];
        string[] allColours = [.. colours.Union(looks.SelectMany(look => look.ColourNames))];
        string[] allIcons = [.. icons.Union(looks.SelectMany(look => look.IconNames))];
        string[] allSurfaces = [.. frames.Select(frame => frame.Surface).Union(looks.SelectMany(look => look.Surfaces))];
        List<string> missing = [];
        foreach (UiLook look in looks)
        {
            string file = look.ResourcePath.GetFile();
            missing.AddRange(allColours.Except(look.ColourNames).Select(colour => $"{file}: colour {colour}"));
            missing.AddRange(allIcons.Except(look.IconNames).Select(icon => $"{file}: icon {icon}"));
            missing.AddRange(allSurfaces.Except(look.Surfaces).Select(surface => $"{file}: surface {surface}"));
        }

        AssertThat(missing).IsEmpty();
    }

    /// <summary>A ground that stays behind would cost every other look the copy of the screen that only Glass needs.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public async Task OnlyGlassPutsABlurredGroundBehindAPanel()
    {
        UiLook before = UiLook.Shown;
        ISceneRunner runner = ISceneRunner.Load(AutoFree(new PanelContainer { Theme = UiTheme.Resource, CustomMinimumSize = new Vector2(200f, 100f) })!);
        try
        {
            UiTheme.Show(UiLook.Named("glass"));
            await runner.SimulateFrames(2);
            AssertThat(UiGlass.Count).IsGreater(0);

            UiTheme.Show(UiLook.Named("brass"));
            await runner.SimulateFrames(2);
            AssertThat(UiGlass.Count).IsEqual(0);
        }
        finally
        {
            UiTheme.Show(before);
        }
    }

    /// <summary>Glass lets the Map through, so the darker Sides' names need more light there; Brass keeps the colours as they are.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void TextInTheColourOfASideIsLightEnoughForTheLook()
    {
        UiLook before = UiLook.Shown;
        Color[] sides = [.. SidePaletteResource.Default.Sides.SelectMany(side => new[] { side.StandardColour, side.ColourBlindColour })];
        try
        {
            UiLook.Shown = UiLook.Named("glass");
            AssertThat(sides.Where(side => UiTheme.SideInk(side).SrgbToLinear().Luminance < UiLook.Shown.SideInkLight - 0.01f)).IsEmpty();

            UiLook.Shown = UiLook.Named("brass");
            AssertThat(sides.Where(side => UiTheme.SideInk(side) != side)).IsEmpty();
        }
        finally
        {
            UiLook.Shown = before;
        }
    }
}
