using PlayOn.Services.DataBuilders;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class AttendanceDataBuilderTests
{
    [TestMethod]
    public void ReliabilityScore_WhenMinimumRecordsAreMet_ReturnsRoundedAttendancePercentage()
    {
        var result = AttendanceDataBuilder.ReliabilityScore(attended: 2, noShow: 1, lateCancel: 0);

        Assert.AreEqual(67, result);
    }
}
