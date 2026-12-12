using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.World;
using RimWorld;

namespace ProjectVigilance.Geoscape.Tests;

[TestClass]
public class TradeCaravanStockTests
{
    [TestMethod]
    public void ShouldGenerateFallbackTradeStock_EmptyStock_ReturnsTrue()
    {
        Assert.IsTrue(WorldObject_Incursion.ShouldGenerateFallbackTradeStock(
            foundAnyPackAnimalStock: false,
            extractedItemCount: 0,
            hasSilver: false,
            TradeCurrency.Silver));

        Assert.IsTrue(WorldObject_Incursion.ShouldGenerateFallbackTradeStock(
            foundAnyPackAnimalStock: true,
            extractedItemCount: 0,
            hasSilver: false,
            TradeCurrency.Silver));
    }

    [TestMethod]
    public void ShouldGenerateFallbackTradeStock_IncidentalPocketItemsWithoutPackAnimals_ReturnsTrue()
    {
        Assert.IsTrue(WorldObject_Incursion.ShouldGenerateFallbackTradeStock(
            foundAnyPackAnimalStock: false,
            extractedItemCount: 2,
            hasSilver: false,
            TradeCurrency.Silver));
    }

    [TestMethod]
    public void ShouldGenerateFallbackTradeStock_PackAnimalStock_ReturnsFalse()
    {
        Assert.IsFalse(WorldObject_Incursion.ShouldGenerateFallbackTradeStock(
            foundAnyPackAnimalStock: true,
            extractedItemCount: 1,
            hasSilver: false,
            TradeCurrency.Silver));
    }

    [TestMethod]
    public void ShouldGenerateFallbackTradeStock_FootTraderWithSilverOrSubstantialStock_ReturnsFalse()
    {
        Assert.IsFalse(WorldObject_Incursion.ShouldGenerateFallbackTradeStock(
            foundAnyPackAnimalStock: false,
            extractedItemCount: 1,
            hasSilver: true,
            TradeCurrency.Silver));

        Assert.IsFalse(WorldObject_Incursion.ShouldGenerateFallbackTradeStock(
            foundAnyPackAnimalStock: false,
            extractedItemCount: 6,
            hasSilver: false,
            TradeCurrency.Favor));
    }
}
