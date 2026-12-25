using System;
using System.Linq;
using Godot;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Who stages the match shots whose names begin with a prefix: picks the Factions or the Environment the match scene is then set up with, and
/// stages the shot in it, with Goods of its own, returning the point to look at. A Faction, Hero or Environment with shots of its own is a row here.
/// </summary>
internal sealed record ShotStaging(string Prefix, Action<string> ChooseFactions, Func<ArenaBuildResult, string, Vector3> Stage)
{
    /// <summary>The first one that fits counts, so the Heroes whose Faction doesn't stage them stand before it.</summary>
    private static readonly ShotStaging[] _all =
    [
        new(HeroStaging.ShotPrefix, HeroStaging.ChooseFaction, HeroStaging.Stage),
        new(ElaranStaging.ShotPrefix, _ => ElaranStaging.ChooseFactions(), ElaranStaging.Stage),
        new(GrizzikStaging.ShotPrefix, _ => SnaggletoothStaging.ChooseFactions(), GrizzikStaging.Stage),
        new(FizzStaging.ShotPrefix, _ => SnaggletoothStaging.ChooseFactions(), FizzStaging.Stage),
        new(SnaggletoothStaging.ShotPrefix, _ => SnaggletoothStaging.ChooseFactions(), SnaggletoothStaging.Stage),
        new(GorrakaiStaging.ShotPrefix, GorrakaiStaging.ChooseFactions, GorrakaiStaging.Stage),
        new(CinderhoardStaging.ShotPrefix, _ => CinderhoardStaging.ChooseFactions(), CinderhoardStaging.Stage),
        new(BlackquillStaging.ShotPrefix, _ => BlackquillStaging.ChooseFactions(), BlackquillStaging.Stage),
        new(CombholdStaging.ShotPrefix, _ => CombholdStaging.ChooseFactions(), CombholdStaging.Stage),
        new(MineralPlanetStaging.ShotPrefix, _ => MineralPlanetStaging.ChooseEnvironment(), MineralPlanetStaging.Stage),
    ];

    /// <summary>Who stages <paramref name="shotId"/>; null for a shot of the plain HUD, a screen or an entity.</summary>
    public static ShotStaging? For(string shotId) => _all.FirstOrDefault(staging => shotId.StartsWith(staging.Prefix, StringComparison.Ordinal));
}
