using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using FieldGuideDialog = NexusClash.Ui.Dialogs.FieldGuide.FieldGuide;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>Texts name the keys the player really has (#249).</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class KeyTextTests
{
    private const string SettingsPath = "user://test_settings_key_text_249.cfg";

    [TestCase]
    public void EveryKeyInShippedTextIsThatOfAnAction()
    {
        string game = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../../src/NexusClash.Game/Game"));
        string[] ids = [.. Directory.EnumerateFiles(game, "*", SearchOption.AllDirectories).Where(file => Path.GetExtension(file) is ".cs" or ".tscn" or ".tres")
            .Select(File.ReadAllText)
            .SelectMany(text => KeyText.IdsIn(text).Concat(Regex.Matches(text, "^_actionId = \"(.*)\"", RegexOptions.Multiline).Select(match => match.Groups[1].Value)))];

        AssertThat(ids.Length).IsGreater(0);
        AssertThat(string.Join(", ", ids.Where(id => GameActions.Find(id) == null))).IsEmpty();
    }

    [TestCase]
    public void AnOpenPageFollowsAChangeAndSaysWhenThereIsNoKey()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out Node3D host);
        try
        {
            scene.TitleController.FieldGuideButton.InvokeClick();
            FieldGuideDialog guide = FieldGuideDialog.Find(host)!;
            while (guide.PageTitleLabel.Text != "Heroes")
            {
                guide.NextButton.InvokeClick();
            }

            // A bracket would be markup if it weren't escaped.
            ControlBindings bindings = GameSettings.From(null)!.Bindings;
            UiKeyedText body = guide.PageBodyLabel;
            foreach ((Binding[] keys, string says) in new (Binding[], string)[] { ([Key.H], "H"), ([Key.F10], "F10"), ([Key.Bracketleft], "["), ([], KeyText.NoKey) })
            {
                AssertThat(bindings.Set(GameActions.SelectHero, keys)).IsEqual(BindOutcome.Bound);
                AssertThat(body.PlainText).Contains($"Press {says} to select your Hero");
                AssertThat(Regex.Replace(body.GetParsedText(), @"\s+", " ")).Contains($"Press {says} to select your Hero");
            }
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}
