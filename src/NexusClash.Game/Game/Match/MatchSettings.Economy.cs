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
    private const string SchemesKey = "schemes";
    private const string PatentsKey = "patents";
    private const string ShocksKey = "shocks";
    private const string EventPaceKey = "event_pace";
    private const string EventPrizesKey = "event_prizes";
    private const string EventCallOnlyKey = "event_call_only";
    private const string PeoplesKey = "peoples";
    private const string LeftOutKindsKey = "event_kinds_left_out";

    /// <summary>What the Host picked for a mode with an economy. Another mode leaves it alone, so that going there and back loses nothing.</summary>
    public EconomySettings Economy { get; init; } = new();

    /// <summary><see cref="Economy"/> as the match is played: unchanged in a mode that has no such settings, but for Map events, which a mode can have without the rest.</summary>
    public EconomySettings PlayedEconomy => MatchConfig.FindMode(Mode) switch
    {
        { OwnSettings: not null } => Economy,
        { Events: not null } => new EconomySettings { Events = Economy.Events },
        _ => new EconomySettings(),
    };

    /// <summary><see cref="StartingResources"/> as the match is played: Standard in a mode that hides them.</summary>
    public StartingResourcesLevel PlayedStartingResources => MatchConfig.FindMode(Mode) is { HidesStartingResources: true } ? StartingResourcesLevel.Standard : StartingResources;

    internal static void WriteEconomy(ConfigFile file, string section, EconomySettings economy)
    {
        WriteOptional(file, section, LengthKey, economy.LengthSeconds);
        WriteOptional(file, section, OpeningCreditsKey, economy.OpeningCredits);
        file.SetValue(section, ClaimsKey, economy.HasClaims);
        file.SetValue(section, TradersKey, economy.HasTraders);
        file.SetValue(section, SchemesKey, economy.HasSchemes);
        file.SetValue(section, PatentsKey, economy.HasPatents);
        file.SetValue(section, ShocksKey, economy.HasShocks);
        file.SetValue(section, EventPaceKey, (int)economy.Events.Pace);
        file.SetValue(section, EventPrizesKey, (int)economy.Events.Prizes);
        file.SetValue(section, EventCallOnlyKey, economy.Events.IsCallOnly);
        file.SetValue(section, PeoplesKey, (int)economy.Events.Peoples);
        file.SetValue(section, LeftOutKindsKey, economy.Events.LeftOutKinds);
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
            HasSchemes = ReadBool(file, section, SchemesKey, true),
            HasPatents = ReadBool(file, section, PatentsKey, true),
            HasShocks = ReadBool(file, section, ShocksKey, true),
            Events = new MapEventSettings
            {
                Pace = (EventPace)(ReadOptional(file, section, EventPaceKey) ?? 0),
                Prizes = (EventPrizes)(ReadOptional(file, section, EventPrizesKey) ?? 0),
                IsCallOnly = ReadBool(file, section, EventCallOnlyKey, false),
                Peoples = (PeoplesChoice)(ReadOptional(file, section, PeoplesKey) ?? 0),
                LeftOutKinds = ReadOptional(file, section, LeftOutKindsKey) ?? 0,
            },
        };
        return saved.IsSound ? saved : new EconomySettings();
    }

    /// <summary>Leaves the key out for null, also when it was there before.</summary>
    private static void WriteOptional(ConfigFile file, string section, string key, int? value) => file.SetValue(section, key, value is int number ? number : default(Variant));

    private static int? ReadOptional(ConfigFile file, string section, string key) =>
        file.HasSectionKey(section, key) && file.GetValue(section, key) is { VariantType: Variant.Type.Int } saved ? saved.AsInt32() : null;
}
