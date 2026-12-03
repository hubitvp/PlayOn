using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for ParticipationDataBuilderTests.</summary>
[TestClass]
public class ParticipationDataBuilderTests
{
    /// <summary>Verifies Join Info Projection Maps Match Rules And The Sport Id.</summary>
    [TestMethod]
    public void JoinInfoProjection_MapsMatchRulesAndTheSportId()
    {
        var organiser = ModelFactory.CreateUser(60);
        var match = ModelFactory.CreateMatch(2, MatchStatus.Confirmed, organiser);
        match.MinSkill = SkillLevel.Intermediate;
        match.MaxSkill = SkillLevel.Advanced;

        var result = ParticipationDataBuilder.JoinInfoProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.IsFalse(result.IsDeleted);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual(organiser.Id, result.OrganiserId);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(match.Event!.SportId, result.SportId);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
    }

    /// <summary>Verifies My Match Projection Maps Match Sport And Venue Fields.</summary>
    [TestMethod]
    public void MyMatchProjection_MapsMatchSportAndVenueFields()
    {
        var match = ModelFactory.CreateMatch(4, MatchStatus.Confirmed);
        var participant = ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);

        var result = ParticipationDataBuilder.MyMatchProjection().Compile()(participant);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(ParticipantStatus.Joined, result.Status);
        Assert.AreEqual(MatchStatus.Confirmed, result.MatchStatus);
    }

    /// <summary>Verifies My Match Projection Participant That Is Not Waitlisted Has Waitlist Position Zero.</summary>
    [TestMethod]
    [DataRow(ParticipantStatus.Joined)]
    [DataRow(ParticipantStatus.Attended)]
    [DataRow(ParticipantStatus.Cancelled)]
    [DataRow(ParticipantStatus.NoShow)]
    public void MyMatchProjection_ParticipantThatIsNotWaitlisted_HasWaitlistPositionZero(ParticipantStatus status)
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Waitlisted, new DateTime(2026, 11, 1, 8, 0, 0));
        var participant = ModelFactory.AddParticipant(match, 2, status, new DateTime(2026, 11, 1, 9, 0, 0));

        var result = ParticipationDataBuilder.MyMatchProjection().Compile()(participant);

        Assert.AreEqual(0, result.WaitlistPosition);
    }

    /// <summary>Verifies My Match Projection Waitlist Position Follows The Join Order.</summary>
    [TestMethod]
    public void MyMatchProjection_WaitlistPosition_FollowsTheJoinOrder()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 10, ParticipantStatus.Joined, new DateTime(2026, 11, 1, 7, 0, 0));
        var first = ModelFactory.AddParticipant(match, 11, ParticipantStatus.Waitlisted, new DateTime(2026, 11, 1, 8, 0, 0));
        var second = ModelFactory.AddParticipant(match, 12, ParticipantStatus.Waitlisted, new DateTime(2026, 11, 1, 9, 0, 0));
        var third = ModelFactory.AddParticipant(match, 13, ParticipantStatus.Waitlisted, new DateTime(2026, 11, 1, 10, 0, 0));
        var projection = ParticipationDataBuilder.MyMatchProjection().Compile();

        Assert.AreEqual(1, projection(first).WaitlistPosition);
        Assert.AreEqual(2, projection(second).WaitlistPosition);
        Assert.AreEqual(3, projection(third).WaitlistPosition);
    }

    /// <summary>Verifies My Match Projection Waitlist Position Same Join Time Is Ordered By User Id.</summary>
    [TestMethod]
    public void MyMatchProjection_WaitlistPosition_SameJoinTimeIsOrderedByUserId()
    {
        var match = ModelFactory.CreateMatch();
        var sameMoment = new DateTime(2026, 11, 1, 8, 0, 0);
        var higherId = ModelFactory.AddParticipant(match, 22, ParticipantStatus.Waitlisted, sameMoment);
        var lowerId = ModelFactory.AddParticipant(match, 21, ParticipantStatus.Waitlisted, sameMoment);
        var projection = ParticipationDataBuilder.MyMatchProjection().Compile();

        Assert.AreEqual(1, projection(lowerId).WaitlistPosition);
        Assert.AreEqual(2, projection(higherId).WaitlistPosition);
    }

    /// <summary>Verifies My Match Projection Waitlist Position Ignores Players Who Are Not Waitlisted.</summary>
    [TestMethod]
    public void MyMatchProjection_WaitlistPosition_IgnoresPlayersWhoAreNotWaitlisted()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 30, ParticipantStatus.Joined, new DateTime(2026, 11, 1, 6, 0, 0));
        ModelFactory.AddParticipant(match, 31, ParticipantStatus.Cancelled, new DateTime(2026, 11, 1, 6, 30, 0));
        var waitlisted = ModelFactory.AddParticipant(match, 32, ParticipantStatus.Waitlisted, new DateTime(2026, 11, 1, 7, 0, 0));

        var result = ParticipationDataBuilder.MyMatchProjection().Compile()(waitlisted);

        Assert.AreEqual(1, result.WaitlistPosition);
    }

    /// <summary>Verifies My Match Projection Organiser Participant Is Marked As Organiser.</summary>
    [TestMethod]
    public void MyMatchProjection_OrganiserParticipant_IsMarkedAsOrganiser()
    {
        var organiser = ModelFactory.CreateUser(70);
        var match = ModelFactory.CreateMatch(1, MatchStatus.Open, organiser);
        var participant = new MatchParticipant
        {
            MatchId = match.Id,
            Match = match,
            UserId = organiser.Id,
            User = organiser,
            Status = ParticipantStatus.Joined,
            JoinedOn = ModelFactory.SampleNow
        };
        match.Participants.Add(participant);

        var result = ParticipationDataBuilder.MyMatchProjection().Compile()(participant);

        Assert.IsTrue(result.IsOrganiser);
    }

    /// <summary>Verifies My Match Projection Other Participant Is Not Marked As Organiser.</summary>
    [TestMethod]
    public void MyMatchProjection_OtherParticipant_IsNotMarkedAsOrganiser()
    {
        var match = ModelFactory.CreateMatch();
        var participant = ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);

        var result = ParticipationDataBuilder.MyMatchProjection().Compile()(participant);

        Assert.IsFalse(result.IsOrganiser);
    }

    /// <summary>Verifies My Match Projection Can Rate Only For Attended Players Of ACompleted Match.</summary>
    [TestMethod]
    [DataRow(MatchStatus.Completed, ParticipantStatus.Attended, true)]
    [DataRow(MatchStatus.Completed, ParticipantStatus.NoShow, false)]
    [DataRow(MatchStatus.Completed, ParticipantStatus.Joined, false)]
    [DataRow(MatchStatus.Open, ParticipantStatus.Attended, false)]
    [DataRow(MatchStatus.Confirmed, ParticipantStatus.Attended, false)]
    [DataRow(MatchStatus.Cancelled, ParticipantStatus.Attended, false)]
    public void MyMatchProjection_CanRate_OnlyForAttendedPlayersOfACompletedMatch(
        MatchStatus matchStatus,
        ParticipantStatus participantStatus,
        bool expected)
    {
        var match = ModelFactory.CreateMatch(1, matchStatus);
        var participant = ModelFactory.AddParticipant(match, 1, participantStatus);

        var result = ParticipationDataBuilder.MyMatchProjection().Compile()(participant);

        Assert.AreEqual(expected, result.CanRate);
    }

    /// <summary>Verifies Participant To Entity Sets Both Timestamps To The Given Time And Is Not ALate Cancel.</summary>
    [TestMethod]
    public void ParticipantToEntity_SetsBothTimestampsToTheGivenTimeAndIsNotALateCancel()
    {
        var now = new DateTime(2026, 11, 3, 18, 45, 0);

        var result = ParticipationDataBuilder.ParticipantToEntity(
            ModelFactory.Id(5),
            ModelFactory.Id(6),
            ParticipantStatus.Waitlisted,
            now);

        Assert.AreEqual(ModelFactory.Id(5), result.MatchId);
        Assert.AreEqual(ModelFactory.Id(6), result.UserId);
        Assert.AreEqual(ParticipantStatus.Waitlisted, result.Status);
        Assert.AreEqual(now, result.JoinedOn);
        Assert.AreEqual(now, result.StatusChangedOn);
        Assert.IsFalse(result.IsLateCancel);
    }

    /// <summary>Verifies Join To Response Model Maps Every Value.</summary>
    [TestMethod]
    [DataRow(ParticipantStatus.Joined, 0, true)]
    [DataRow(ParticipantStatus.Joined, 0, false)]
    [DataRow(ParticipantStatus.Waitlisted, 3, false)]
    public void JoinToResponseModel_MapsEveryValue(ParticipantStatus status, int waitlistPosition, bool matchConfirmed)
    {
        var result = ParticipationDataBuilder.JoinToResponseModel(status, waitlistPosition, matchConfirmed);

        Assert.AreEqual(status, result.Status);
        Assert.AreEqual(waitlistPosition, result.WaitlistPosition);
        Assert.AreEqual(matchConfirmed, result.MatchConfirmed);
    }

    /// <summary>Verifies Leave To Response Model Maps Both Flags.</summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public void LeaveToResponseModel_MapsBothFlags(bool isLateCancel, bool promotedAnotherPlayer)
    {
        var result = ParticipationDataBuilder.LeaveToResponseModel(isLateCancel, promotedAnotherPlayer);

        Assert.AreEqual(isLateCancel, result.IsLateCancel);
        Assert.AreEqual(promotedAnotherPlayer, result.PromotedAnotherPlayer);
    }
}
