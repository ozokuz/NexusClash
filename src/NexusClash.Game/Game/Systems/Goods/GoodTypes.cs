namespace NexusClash.Systems.Goods;

/// <summary>Stable wire identifiers for all five Goods (raw and manufactured).</summary>
public enum GoodType
{
    Wood = 0,
    Ore = 1,
    Crystal = 2,
    Metal = 3,
    Ammo = 4
}

/// <summary>Raw resources gathered from Deposits in the arena.</summary>
public enum RawResourceType
{
    Wood = 0,
    Ore = 1,
    Crystal = 2
}

/// <summary>Conversions between <see cref="GoodType"/> and <see cref="RawResourceType"/>.</summary>
public static class GoodTypeExtensions
{
    public static GoodType ToGoodType(this RawResourceType rawResource)
    {
        return rawResource switch
        {
            RawResourceType.Wood => GoodType.Wood,
            RawResourceType.Ore => GoodType.Ore,
            RawResourceType.Crystal => GoodType.Crystal,
            _ => GoodType.Wood
        };
    }
}
