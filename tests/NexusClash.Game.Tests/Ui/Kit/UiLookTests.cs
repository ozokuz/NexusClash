using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Kit;

/// <summary>Every look can dress the whole UI: it has each colour, icon and surface that the shared theme names.</summary>
[TestSuite]
public sealed class UiLookTests
{
    private const string LookFolder = "res://Game/Ui/Kit/Looks";

    [TestCase]
    [RequireGodotRuntime]
    public void EveryLookHasAllThatTheThemeNames()
    {
        Theme theme = GameProjectSettings.LoadTheme();
        string[] colours = [.. theme.GetMeta("colours").AsGodotDictionary<string, string>().Values.Select(role => role.Split('@')[0]).Distinct()];
        string[] icons = [.. theme.GetMeta("icons").AsGodotDictionary<string, string>().Values.Distinct()];
        UiFrame[] frames = [.. theme.GetStyleboxTypeList().SelectMany(type => theme.GetStyleboxList(type).Select(name => theme.GetStylebox(name, type))).OfType<UiFrame>()];
        AssertThat(frames.Length).IsGreater(0);

        List<string> missing = [];
        foreach (string file in ResourceLoader.ListDirectory(LookFolder).Where(file => file.EndsWith(".tres", System.StringComparison.Ordinal)))
        {
            UiLook look = GD.Load<UiLook>($"{LookFolder}/{file}");
            var surfaces = look.Paints.Select(paint => paint.Surface).ToHashSet();
            missing.AddRange(colours.Where(colour => !look.Colours.ContainsKey(colour)).Select(colour => $"{file}: colour {colour}"));
            missing.AddRange(icons.Where(icon => !look.Icons.ContainsKey(icon)).Select(icon => $"{file}: icon {icon}"));
            missing.AddRange(frames.Select(frame => frame.Surface).Distinct().Where(surface => !surfaces.Contains(surface)).Select(surface => $"{file}: surface {surface}"));
        }

        AssertThat(missing).IsEmpty();
    }
}
