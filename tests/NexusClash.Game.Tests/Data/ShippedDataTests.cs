using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.World.MapGeneration;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// The simulation tests and the balance tool play with the numbers the game ships: Shared/ShippedData there is what the
/// Resources convert to. With <see cref="FolderVariable"/> set, as tools/update_shipped_definitions.py does, the test writes the files.
/// </summary>
[TestSuite]
public sealed class ShippedDataTests
{
    private const string FolderVariable = "NEXUSCLASH_SHIPPED_DATA_FOLDER";

    [TestCase]
    [RequireGodotRuntime]
    public void TheGeneratedNumbersAreWhatTheResourcesConvertTo()
    {
        var config = MatchConfig.LoadDefault();
        ShippedFill[] fills =
        [
            .. MatchConfig.LoadDefaultRules().UnlistedFills.Select(fill => new ShippedFill(
                new DefinitionId(fill.Environment), fill.Mode.Length == 0 ? null : new DefinitionId(fill.Mode), fill.Fill!.ToRecord())),
        ];
        Dictionary<string, string> files = ShippedData.Generate(config.BuildDefinitions(), MapGenerationRules.FromConfig(config), config.MapSettings, fills);

        if (Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } folder)
        {
            foreach ((string name, string text) in files)
            {
                File.WriteAllText(Path.Combine(folder, name), text);
            }

            foreach (string old in Directory.GetFiles(folder, "*.json").Where(path => !files.ContainsKey(Path.GetFileName(path))))
            {
                File.Delete(old);
            }

            return;
        }

        Dictionary<string, string> committed = ShippedData.Files();
        string[] outdated = [.. files.Keys.Union(committed.Keys).Where(name => files.GetValueOrDefault(name) != committed.GetValueOrDefault(name)).Order()];
        AssertThat(outdated)
            .OverrideFailureMessage($"Out of date: {string.Join(", ", outdated)}. Run: uv run tools/update_shipped_definitions.py")
            .IsEmpty();
    }
}
