using NUnit.Framework;
using UnityEngine;

/// <summary>1v1 prize math used on win panels and backend settlement expectations.</summary>
public class TrucoSettlementEditModeTests
{
    [TestCase(5, 9)]
    [TestCase(10, 18)]
    [TestCase(25, 45)]
    [TestCase(50, 90)]
    [TestCase(100, 180)]
    [TestCase(250, 450)]
    [TestCase(500, 900)]
    [TestCase(1000, 1800)]
    [TestCase(5000, 9000)]
    public void ComputeOneVsOnePrize_MatchesPotMinusTenPercent(int entry, int expectedPrize)
    {
        Assert.AreEqual(expectedPrize, Player1v1MatchExtensions.ComputeOneVsOnePrize(entry));
    }

    [Test]
    public void ComputeOneVsOnePrize_NetGainAfterEntryIsPrizeMinusEntry()
    {
        int entry = 10;
        int prize = Player1v1MatchExtensions.ComputeOneVsOnePrize(entry);
        Assert.AreEqual(8, prize - entry, "Winner nets entry back + profit after join deducted entry once.");
    }

    [Test]
    public void ComputeOneVsOnePrize_ZeroOrNegativeEntryReturnsZero()
    {
        Assert.AreEqual(0, Player1v1MatchExtensions.ComputeOneVsOnePrize(0));
        Assert.AreEqual(0, Player1v1MatchExtensions.ComputeOneVsOnePrize(-5));
    }

    [TestCase(100, 5, 190)]
    [TestCase(100, 8, 184)]
    [TestCase(100, 10, 180)]
    [TestCase(5, 8, 9)]     // 9.2 rounds down
    [TestCase(25, 5, 47)]   // 47.5 rounds down
    [TestCase(100, 7, 180)] // unsupported value falls back to 10 %
    public void Commission_ComputePrize_SupportsSuperAdminPercents(int entry, int percent, int expected)
    {
        Assert.AreEqual(expected, TrucoOneVsOneCommission.ComputePrize(entry, percent));
    }

    [Test]
    public void ServerPrize_OverridesPreviewForExistingRoom()
    {
        var room = new Player1v1Match { _id = "r1", cost = 100, prize = 190 };
        Assert.AreEqual(190, room.GetPrizeForDisplay(), "Room created at 5 % keeps its advertised prize.");
    }
}
