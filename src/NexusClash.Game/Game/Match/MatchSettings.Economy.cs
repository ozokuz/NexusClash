using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>The settings only some Match modes have (<see cref="MatchModeDefinition.OwnSettings"/>), and which of the others mean something in the chosen one.</summary>
public sealed partial record MatchSettings
{
    private const string LengthKey = "length_seconds";
    private const string OpeningCreditsKey = "opening_credits";
    private const string ClaimsKey = "claims";
    private const string TradersKey = "traders";

    /// <summary>What the Host picked for a mode with an economy. Another mode leaves it alone, so that going there and back loses nothing.</summary>
    public EconomySettings Economy { get; init; } = new();

    /// <summary><see cref="Economy"/> as the match is played: unchanged in a mode that has no such settings.</summary>
    public EconomySettings PlayedEconomy => MatchConfig.FindMode(Mode)?.OwnSettings != null ? Economy : new EconomySettings();

    /// <summary><see cref="StartingResources"/> as the match is played: Standard in a mode that hides them.</summary>
    public StartingResourcesLevel PlayedStartingResources => MatchConfig.FindMode(Mode) is { HidesStartingResources: true } ? StartingResourcesLevel.Standard : StartingResources;

    internal static void WriteEconomy(ConfigFile file, string section, EconomySettings economy)
    {
        WriteOptional(file, section, LengthKey, economy.LengthSeconds);
        WriteOptional(file, section, OpeningCreditsKey, economy.OpeningCredits);
        file.SetValue(section, ClaimsKey, economy.HasClaims);
        file.SetValue(section, TradersKey, economy.HasTraders);
    }

    /// <summary>Reads what <see cref="WriteEconomy"/> saved; as in the mode where there is nothing, or a number no match can have.</summary>
    internal static EconomySettings ReadEconomy(ConfigFile file, string section)
    {
        EconomySettings saved = new()
        {
            LengthSeconds = ReadOptional(file, section, LengthKey),
            OpeningCredits = ReadOptional(file, section, OpeningCreditsKey),
            HasClaims = ReadBool(file, section, ClaimsKey, true),
            HasTraders = ReadBool(file, section, TradersKey, true),
        };
        return saved.IsSound ? saved : new EconomySettings();
    }

    /// <summary>Leaves the key out for null, also when it was there before.</summary>
    private static void WriteOptional(ConfigFile file, string section, string key, int? value) => file.SetValue(section, key, value is int number ? number : default(Variant));

    private static int? ReadOptional(ConfigFile file, string section, string key) =>
        file.HasSectionKey(section, key) && file.GetValue(section, key) is { VariantType: Variant.Type.Int } saved ? saved.AsInt32() : null;
}
