using GdUnit4;
using NexusClash.Data;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>Tests for GoodCatalog display order, descriptions, and shortage formatting.</summary>
[TestSuite]
public sealed class GoodCatalogTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GoodCatalogProvidesDisplayOrderNamesUsesAndShortageFormatting()
    {
        AssertThat(GoodCatalog.All.Length).IsEqual(5);
        AssertThat(GoodCatalog.All[0]).IsEqual(GoodType.Wood);
        AssertThat(GoodCatalog.All[4]).IsEqual(GoodType.Ammo);

        foreach (GoodType good in GoodCatalog.All)
        {
            AssertThat(GoodCatalog.GetDisplayName(good)).IsEqual(good.ToString());
            AssertThat(GoodCatalog.GetUse(good)).IsNotEmpty();
        }

        GoodAmounts cost = new(wood: 20, ore: 10, crystal: 4, metal: 8, ammo: 0);
        GoodAmounts full = new(wood: 20, ore: 10, crystal: 4, metal: 8, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, full)).IsEqual(string.Empty);

        GoodAmounts missingOne = new(wood: 20, ore: 10, crystal: 4, metal: 5, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, missingOne)).IsEqual("3 Metal");

        GoodAmounts missingTwo = new(wood: 20, ore: 10, crystal: 2, metal: 5, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, missingTwo)).IsEqual("2 Crystal and 3 Metal");

        GoodAmounts missingThree = new(wood: 15, ore: 10, crystal: 2, metal: 5, ammo: 0);
        AssertThat(GoodCatalog.FormatMissing(cost, missingThree, "more "))
            .IsEqual("5 more Wood, 2 more Crystal and 3 more Metal");
    }
}
