using PlayOn.Common.Enums;
using PlayOn.Services.Data.Attendance;
using PlayOn.Services.Data.Attendance.ResponseModels;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for AttendanceDataBuilderTests.</summary>
[TestClass]
public class AttendanceDataBuilderTests
{
    /// <summary>Verifies Attendance Info Projection Maps Match And Venue Fields.</summary>
    [TestMethod]
    public void AttendanceInfoProjection_MapsMatchAndVenueFields()
    {
        var organiser = ModelFactory.CreateUser(50);
        var match = ModelFactory.CreateMatch(8, MatchStatus.Confirmed, organiser);
        match.IsDeleted = true;

        var result = AttendanceDataBuilder.AttendanceInfoProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.IsTrue(result.IsDeleted);
        Assert.AreEqual(organiser.Id, result.OrganiserId);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(90, result.DurationMinutes);
    }

    /// <summary>Verifies Attendance Player Projection Maps The User Fields.</summary>
    [TestMethod]
    public void AttendancePlayerProjection_MapsTheUserFields()
    {
        var match = ModelFactory.CreateMatch();
        var participant = ModelFactory.AddParticipant(match, 3, ParticipantStatus.Joined, displayName: "Sam Taylor", city: "Plovdiv");

        var result = AttendanceDataBuilder.AttendancePlayerProjection().Compile()(participant);

        Assert.AreEqual(ModelFactory.Id(3), result.UserId);
        Assert.AreEqual("Sam Taylor", result.DisplayName);
        Assert.AreEqual("Plovdiv", result.City);
    }

    /// <summary>Verifies Attendance To Response Model Maps Info And Keeps The Players List.</summary>
    [TestMethod]
    public void AttendanceToResponseModel_MapsInfoAndKeepsThePlayersList()
    {
        var info = new AttendanceInfoRow
        {
            Id = ModelFactory.Id(8),
            Title = "Friday Night Basketball",
            VenueName = "Harbour Courts",
            City = "Varna",
            Date = ModelFactory.SampleDate,
            StartsAt = new TimeOnly(20, 0),
            DurationMinutes = 90
        };
        var players = new List<AttendancePlayerResponseModel>();

        var result = AttendanceDataBuilder.AttendanceToResponseModel(info, players);

        Assert.AreEqual(info.Id, result.MatchId);
        Assert.AreEqual("Friday Night Basketball", result.Title);
        Assert.AreEqual("Harbour Courts", result.VenueName);
        Assert.AreEqual("Varna", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(new TimeOnly(20, 0), result.StartsAt);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreSame(players, result.Players);
    }

    /// <summary>Verifies Reliability Score Fewer Records Than The Minimum Returns Null.</summary>
    [TestMethod]
    [DataRow(0, 0, 0)]
    [DataRow(1, 0, 0)]
    [DataRow(1, 1, 0)]
    [DataRow(0, 1, 1)]
    [DataRow(2, 0, 0)]
    public void ReliabilityScore_FewerRecordsThanTheMinimum_ReturnsNull(int attended, int noShow, int lateCancel)
    {
        var result = AttendanceDataBuilder.ReliabilityScore(attended, noShow, lateCancel);

        Assert.IsNull(result);
    }

    /// <summary>Verifies r el ia bi li ty sc or e e no ug hr ec or ds r et ur ns th er ou nd ed at te nd an ce pe rc en ta ge.</summary>
    [TestMethod]
    [DataRow(3, 0, 0, 100)]
    [DataRow(10, 0, 0, 100)]
    [DataRow(0, 3, 0, 0)]
    [DataRow(0, 0, 3, 0)]
    [DataRow(0, 2, 1, 0)]
    [DataRow(2, 1, 0, 67)]
    [DataRow(1, 2, 0, 33)]
    [DataRow(1, 1, 1, 33)]
    [DataRow(2, 0, 1, 67)]
    [DataRow(9, 1, 0, 90)]
    [DataRow(24, 0, 0, 100)]
    public void ReliabilityScore_EnoughRecords_ReturnsTheRoundedAttendancePercentage(
        int attended,
        int noShow,
        int lateCancel,
        int expected)
    {
        var result = AttendanceDataBuilder.ReliabilityScore(attended, noShow, lateCancel);

        Assert.AreEqual(expected, result);
    }

    /// <summary>Verifies Reliability Score Exact Half Percentage Rounds To The Nearest Even Number.</summary>
    [TestMethod]
    [DataRow(1, 7, 0, 12)]
    [DataRow(3, 5, 0, 38)]
    public void ReliabilityScore_ExactHalfPercentage_RoundsToTheNearestEvenNumber(
        int attended,
        int noShow,
        int lateCancel,
        int expected)
    {
        var result = AttendanceDataBuilder.ReliabilityScore(attended, noShow, lateCancel);

        Assert.AreEqual(expected, result);
    }

    /// <summary>Verifies Reliability Score Exactly The Minimum Number Of Records Returns AValue.</summary>
    [TestMethod]
    public void ReliabilityScore_ExactlyTheMinimumNumberOfRecords_ReturnsAValue()
    {
        var result = AttendanceDataBuilder.ReliabilityScore(1, 1, 1);

        Assert.IsNotNull(result);
    }
}
