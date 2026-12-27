using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>Bots judge Glades, Map events and peoples by their rules, so that a new one needs no Bot code.</summary>
public sealed partial class BotNamesNothingTests
{
    [Fact]
    public void NoBotCodeNamesAGladeAnEventAPeopleOrAStory()
    {
        HashSet<string> names = [];
        foreach (MatchModeRecord mode in ShippedDefinitions.Create().Modes)
        {
            names.UnionWith(mode.Glades?.Catalogue.SelectMany(glade => new[] { glade.Id.Value, glade.Sign.Value }) ?? []);
            names.UnionWith(mode.Glades?.EveryEffect.SelectMany(effect => effect.Burdens).Select(burden => burden.Id.Value) ?? []);
            names.UnionWith(mode.Glades?.Parts?.All.Select(part => part.Id.Value) ?? []);
            names.UnionWith(mode.Events?.Catalogue.Select(each => each.Id.Value) ?? []);
            names.UnionWith(mode.Events?.Peoples?.Catalogue.Select(people => people.Id.Value) ?? []);
        }

        string[] named = [.. BotFiles().SelectMany(file => Texts().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value).Where(names.Contains).Select(name => $"{Path.GetFileName(file)}: {name}"))];

        Assert.NotEmpty(names);
        Assert.Empty(named);
    }

    private static string[] BotFiles()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            string bots = Path.Combine(folder.FullName, "src", "NexusClash.Simulation", "Bot");
            if (Directory.Exists(bots))
            {
                return Directory.GetFiles(bots, "*.cs", SearchOption.AllDirectories);
            }
        }

        throw new DirectoryNotFoundException($"The Bots' code is not above {AppContext.BaseDirectory}.");
    }

    [GeneratedRegex("\"([a-z0-9_]+)\"")]
    private static partial Regex Texts();
}
