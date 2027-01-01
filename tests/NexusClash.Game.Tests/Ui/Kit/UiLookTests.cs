using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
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
}
