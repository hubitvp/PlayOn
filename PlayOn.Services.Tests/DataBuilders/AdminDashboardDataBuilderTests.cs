using PlayOn.Common.Enums;
using PlayOn.Services.Data.AdminDashboard.ResponseModels;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for AdminDashboardDataBuilderTests.</summary>
[TestClass]
public class AdminDashboardDataBuilderTests
{
    /// <summary>Verifies Upcoming Match Projection Maps Match Sport And Venue Fields.</summary>
    [TestMethod]
    public void UpcomingMatchProjection_MapsMatchSportAndVenueFields()
    {
        var match = ModelFactory.CreateMatch(5, MatchStatus.Confirmed);

        var result = AdminDashboardDataBuilder.UpcomingMatchProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
    }

    /// <summary>Verifies Upcoming Match Projection Counts Only Joined Participants.</summary>
    [TestMethod]
    public void UpcomingMatchProjection_CountsOnlyJoinedParticipants()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 2, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 3, ParticipantStatus.Waitlisted);
        ModelFactory.AddParticipant(match, 4, ParticipantStatus.Cancelled);
        ModelFactory.AddParticipant(match, 5, ParticipantStatus.Attended);
        ModelFactory.AddParticipant(match, 6, ParticipantStatus.NoShow);

        var result = AdminDashboardDataBuilder.UpcomingMatchProjection().Compile()(match);

        Assert.AreEqual(2, result.Joined);
    }

    /// <summary>Verifies Upcoming Match Projection No Participants Joined Is Zero.</summary>
    [TestMethod]
    public void UpcomingMatchProjection_NoParticipants_JoinedIsZero()
    {
        var match = ModelFactory.CreateMatch();

        var result = AdminDashboardDataBuilder.UpcomingMatchProjection().Compile()(match);

        Assert.AreEqual(0, result.Joined);
    }

    /// <summary>Verifies Dashboard To Response Model Maps Every Counter.</summary>
    [TestMethod]
    public void DashboardToResponseModel_MapsEveryCounter()
    {
        var upcoming = new List<AdminUpcomingMatchResponseModel>();

        var result = AdminDashboardDataBuilder.DashboardToResponseModel(
            usersCount: 1,
            activeUsersCount: 2,
            matchesCount: 3,
            upcomingMatchesCount: 4,
            cancelledMatchesCount: 5,
            sportsCount: 6,
            venuesCount: 7,
            freeVenuesCount: 8,
            ratingsCount: 9,
            upcomingMatches: upcoming);

        Assert.AreEqual(1, result.UsersCount);
        Assert.AreEqual(2, result.ActiveUsersCount);
        Assert.AreEqual(3, result.MatchesCount);
        Assert.AreEqual(4, result.UpcomingMatchesCount);
        Assert.AreEqual(5, result.CancelledMatchesCount);
        Assert.AreEqual(6, result.SportsCount);
        Assert.AreEqual(7, result.VenuesCount);
        Assert.AreEqual(8, result.FreeVenuesCount);
        Assert.AreEqual(9, result.RatingsCount);
    }

    /// <summary>Verifies Dashboard To Response Model Keeps The Same Upcoming Matches List.</summary>
    [TestMethod]
    public void DashboardToResponseModel_KeepsTheSameUpcomingMatchesList()
    {
        var upcoming = new List<AdminUpcomingMatchResponseModel>();

        var result = AdminDashboardDataBuilder.DashboardToResponseModel(0, 0, 0, 0, 0, 0, 0, 0, 0, upcoming);

        Assert.AreSame(upcoming, result.UpcomingMatches);
        Assert.AreEqual(0, result.UpcomingMatches.Count);
    }
}
