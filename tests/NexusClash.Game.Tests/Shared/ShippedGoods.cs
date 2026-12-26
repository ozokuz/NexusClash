using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Tests.Shared;

/// <summary>The Goods the game ships, by name, for tests that stage or check amounts of them.</summary>
internal static class ShippedGoods
{
    public static DefinitionId Wood { get; } = new("wood");
    public static DefinitionId Ore { get; } = new("ore");
    public static DefinitionId Crystal { get; } = new("crystal");
    public static DefinitionId Metal { get; } = new("metal");
    public static DefinitionId Ammo { get; } = new("ammo");
    public static DefinitionId Mana { get; } = new("mana");
    public static DefinitionId Scrap { get; } = new("scrap");
    public static DefinitionId Glory { get; } = new("glory");
    public static DefinitionId Embers { get; } = new("embers");
    public static DefinitionId Shinies { get; } = new("shinies");
    public static DefinitionId Honey { get; } = new("honey");

    /// <summary>A record for each of them, in display order, for tests that hold Goods without the shipped Resources.</summary>
    public static GoodRecord[] Records =>
        [new() { Id = Wood }, new() { Id = Ore }, new() { Id = Crystal }, new() { Id = Metal }, new() { Id = Ammo }, new() { Id = Mana }, new() { Id = Scrap }, new() { Id = Glory }, new() { Id = Embers }, new() { Id = Shinies }, new() { Id = Honey }];

    public static GoodAmounts Of(int wood = 0, int ore = 0, int crystal = 0, int metal = 0, int ammo = 0, int mana = 0, int scrap = 0, int glory = 0, int embers = 0, int shinies = 0, int honey = 0) =>
    [
        new GoodAmount(Wood, wood),
        new GoodAmount(Ore, ore),
        new GoodAmount(Crystal, crystal),
        new GoodAmount(Metal, metal),
        new GoodAmount(Ammo, ammo),
        new GoodAmount(Mana, mana),
        new GoodAmount(Scrap, scrap),
        new GoodAmount(Glory, glory),
        new GoodAmount(Embers, embers),
        new GoodAmount(Shinies, shinies),
        new GoodAmount(Honey, honey),
    ];

    extension(GoodAmounts amounts)
    {
        public int Wood => amounts[ShippedGoods.Wood];
        public int Ore => amounts[ShippedGoods.Ore];
        public int Crystal => amounts[ShippedGoods.Crystal];
        public int Metal => amounts[ShippedGoods.Metal];
        public int Ammo => amounts[ShippedGoods.Ammo];
        public int Mana => amounts[ShippedGoods.Mana];
        public int Scrap => amounts[ShippedGoods.Scrap];
        public int Glory => amounts[ShippedGoods.Glory];
        public int Embers => amounts[ShippedGoods.Embers];
        public int Shinies => amounts[ShippedGoods.Shinies];
        public int Honey => amounts[ShippedGoods.Honey];
    }
}
