using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Attendance.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class AttendanceServiceTests
{
    private sealed class Fixture
    {
        public Fixture(MatchScenario scenario, IEnumerable<MatchParticipant>? extraParticipants = null)
        {
            Scenario = scenario;
            Matches = new RepositoryMock<Match>(new[] { scenario.Match });
            Participants = new RepositoryMock<MatchParticipant>(
                scenario.Participants.Concat(extraParticipants ?? Array.Empty<MatchParticipant>()));
            Users = new RepositoryMock<ApplicationUser>(scenario.Users);
            Notifications = new RepositoryMock<Notification>();
            Sut = new AttendanceService(
                Matches.Object, Participants.Object, Users.Object, Notifications.Object, Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public MatchScenario Scenario { get; }

        public RepositoryMock<Match> Matches { get; }

        public RepositoryMock<MatchParticipant> Participants { get; }

        public RepositoryMock<ApplicationUser> Users { get; }

        public RepositoryMock<Notification> Notifications { get; }

        public AttendanceService Sut { get; }
    }

    /// <summary>A match that finished yesterday and is still waiting for its attendance.</summary>
    private static MatchScenario EndedMatch(MatchStatus status = MatchStatus.Confirmed)
        => new(new TestClock().Today.AddDays(-1), new TimeOnly(18, 0), status, durationMinutes: 60, title: "Evening game");

    private static AttendanceRequestData Request(
        MatchScenario s, Guid? actorId = null, bool isAdmin = false, params (Guid UserId, bool Attended)[] entries)
        => new()
        {
            MatchId = s.Match.Id,
            ActorId = actorId ?? s.Organiser.Id,
            ActorIsAdmin = isAdmin,
            Entries = entries.Select(e => new AttendanceEntryRequestData { UserId = e.UserId, Attended = e.Attended }).ToList()
        };

    // ---------- GetAsync ----------

    [TestMethod]
    public async Task GetAsync_EmptyMatchId_ReturnsNotFound()
    {
        var f = new Fixture(EndedMatch());

        var response = await f.Sut.GetAsync(Guid.Empty, Guid.NewGuid(), true);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetAsync_UnknownMatch_ReturnsNotFound()
    {
        var f = new Fixture(EndedMatch());

        var response = await f.Sut.GetAsync(Guid.NewGuid(), Guid.NewGuid(), true);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetAsync_DeletedMatch_ReturnsNotFound()
    {
        var s = EndedMatch();
        s.Match.IsDeleted = true;
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetAsync_NeitherOrganiserNorAdministrator_ReturnsForbidden()
    {
        var s = EndedMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, Guid.NewGuid(), false);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
    }

    [TestMethod]
    public async Task GetAsync_ForbiddenIsReportedBeforeTheMatchState()
    {
        var s = EndedMatch(MatchStatus.Cancelled);
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, Guid.NewGuid(), false);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
    }

    [TestMethod]
    public async Task GetAsync_CancelledMatch_ReturnsConflict()
    {
        var s = EndedMatch(MatchStatus.Cancelled);
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AttendanceMessages.MatchCancelled, response);
    }

    [TestMethod]
    public async Task GetAsync_AttendanceAlreadyRecorded_ReturnsConflict()
    {
        var s = EndedMatch(MatchStatus.Completed);
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AttendanceMessages.AlreadyRecorded, response);
    }

    [TestMethod]
    public async Task GetAsync_MatchNotYetEnded_ReturnsConflict()
    {
        var clock = new TestClock();
        var s = new MatchScenario(clock.Today.AddDays(1));
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AttendanceMessages.MatchNotEnded, response);
    }

    [TestMethod]
    public async Task GetAsync_MatchEndingExactlyNow_IsConsideredEnded()
    {
        var clock = new TestClock();
        var start = clock.Now.AddMinutes(-60);
        var s = new MatchScenario(DateOnly.FromDateTime(start), TimeOnly.FromDateTime(start), durationMinutes: 60);
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task GetAsync_MatchEndingOneMinuteFromNow_IsNotEndedYet()
    {
        var clock = new TestClock();
        var start = clock.Now.AddMinutes(-59);
        var s = new MatchScenario(DateOnly.FromDateTime(start), TimeOnly.FromDateTime(start), durationMinutes: 60);
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasError(AttendanceMessages.MatchNotEnded, response);
    }

    [TestMethod]
    public async Task GetAsync_AdministratorWhoIsNotTheOrganiser_CanOpenTheSheet()
    {
        var s = EndedMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, Guid.NewGuid(), true);

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task GetAsync_ReturnsMatchDetailsAndOnlyJoinedPlayersInJoinOrder()
    {
        var s = EndedMatch();
        var second = s.AddParticipant(ParticipantStatus.Joined, TestData.NewUser("Second", "Varna"), new DateTime(2026, 11, 2));
        var first = s.AddParticipant(ParticipantStatus.Joined, TestData.NewUser("First", "Sofia"), new DateTime(2026, 11, 1));
        s.AddParticipant(ParticipantStatus.Waitlisted, TestData.NewUser("Waiting"));
        s.AddParticipant(ParticipantStatus.Cancelled, TestData.NewUser("Left"));
        var f = new Fixture(s);

        var response = await f.Sut.GetAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.Succeeded(response);
        var model = response.ResponseData;
        Assert.AreEqual(s.Match.Id, model.MatchId);
        Assert.AreEqual("Evening game", model.Title);
        Assert.AreEqual(s.Venue.Name, model.VenueName);
        Assert.AreEqual(s.Venue.City, model.City);
        Assert.AreEqual(s.Venue.Date, model.Date);
        Assert.AreEqual(new TimeOnly(18, 0), model.StartsAt);
        Assert.AreEqual(60, model.DurationMinutes);
        CollectionAssert.AreEqual(
            new[] { first.UserId, second.UserId },
            model.Players.Select(x => x.UserId).ToList());
        Assert.AreEqual("Sofia", model.Players[0].City);
        Assert.AreEqual("First", model.Players[0].DisplayName);
    }

    // ---------- SubmitAsync ----------

    [TestMethod]
    public async Task SubmitAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture(EndedMatch());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.SubmitAsync(null!));
    }

    [TestMethod]
    public async Task SubmitAsync_NoEntries_ReturnsInvalidInput()
    {
        var s = EndedMatch();
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_EmptyMatchId_ReturnsInvalidInput()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);
        var request = Request(s, entries: (p.UserId, true));
        request.MatchId = Guid.Empty;

        var response = await f.Sut.SubmitAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasErrorOnMember(nameof(AttendanceRequestData.MatchId), response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_NotOrganiserNorAdministrator_ReturnsForbiddenAndChangesNothing()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, Guid.NewGuid(), false, (p.UserId, true)));

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
        Assert.AreEqual(ParticipantStatus.Joined, p.Status);
        Assert.AreEqual(MatchStatus.Confirmed, s.Match.Status);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_MatchNotEnded_ReturnsConflict()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(1));
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, entries: (p.UserId, true)));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AttendanceMessages.MatchNotEnded, response);
    }

    [TestMethod]
    public async Task SubmitAsync_JoinedPlayerMissingFromTheEntries_ReturnsFailureOnThePlayersMember()
    {
        var s = EndedMatch();
        var marked = s.AddParticipant(ParticipantStatus.Joined);
        s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, entries: (marked.UserId, true)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(AttendanceMessages.MarkEveryPlayer, response);
        ResponseAssert.HasErrorOnMember(FormMembers.Players, response);
        Assert.AreEqual(ParticipantStatus.Joined, marked.Status, "Nothing may change when the sheet is incomplete.");
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_MarksAttendedAndNoShowCompletesTheMatchAndNotifiesNoShows()
    {
        var s = EndedMatch();
        var present = s.AddParticipant(ParticipantStatus.Joined, TestData.NewUser("Present"));
        var absent = s.AddParticipant(ParticipantStatus.Joined, TestData.NewUser("Absent"));
        var waiting = s.AddParticipant(ParticipantStatus.Waitlisted, TestData.NewUser("Waiting"));
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, entries: new[] { (present.UserId, true), (absent.UserId, false) }));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(s.Match.Id, response.ResponseData);

        Assert.AreEqual(ParticipantStatus.Attended, present.Status);
        Assert.AreEqual(ParticipantStatus.NoShow, absent.Status);
        Assert.AreEqual(f.Clock.Now, present.StatusChangedOn);
        Assert.AreEqual(f.Clock.Now, absent.StatusChangedOn);
        Assert.AreEqual(ParticipantStatus.Waitlisted, waiting.Status, "Waitlisted players are not part of the sheet.");
        Assert.AreEqual(MatchStatus.Completed, s.Match.Status);

        var notification = f.Notifications.Added.Single();
        Assert.AreEqual(absent.UserId, notification.UserId);
        Assert.AreEqual(NotificationType.StrikeAdded, notification.Type);
        Assert.AreEqual(s.Match.Id, notification.MatchId);
        Assert.AreEqual(string.Format(AttendanceMessages.NoShowNotificationFormat, "Evening game"), notification.Message);
        Assert.AreEqual(f.Clock.Now, notification.CreatedOn);

        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_EveryoneAttended_CreatesNoStrikeNotifications()
    {
        var s = EndedMatch();
        var a = s.AddParticipant(ParticipantStatus.Joined);
        var b = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, entries: new[] { (a.UserId, true), (b.UserId, true) }));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Notifications.Added.Count);
    }

    [TestMethod]
    public async Task SubmitAsync_AdministratorWhoIsNotTheOrganiser_CanSubmit()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, Guid.NewGuid(), true, (p.UserId, true)));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(MatchStatus.Completed, s.Match.Status);
    }

    [TestMethod]
    public async Task SubmitAsync_DuplicateEntriesForAPlayer_LastOneWins()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s, entries: new[] { (p.UserId, true), (p.UserId, false) }));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(ParticipantStatus.NoShow, p.Status);
    }

    [TestMethod]
    public async Task SubmitAsync_EntriesForPeopleOutsideTheMatch_AreIgnored()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(
            Request(s, entries: new[] { (p.UserId, true), (Guid.NewGuid(), false) }));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Notifications.Added.Count);
    }

    [TestMethod]
    public async Task SubmitAsync_WithoutEnoughHistory_UpdatesMatchesPlayedButLeavesReliabilityUnset()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        await f.Sut.SubmitAsync(Request(s, entries: (p.UserId, true)));

        Assert.AreEqual(1, p.User.MatchesPlayed);
        if (ParticipationRules.ReliabilityMinRecords > 1)
        {
            Assert.IsNull(p.User.ReliabilityScore);
        }
    }

    [TestMethod]
    public async Task SubmitAsync_WithEnoughAttendedHistory_ComputesAFullReliabilityScore()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var history = Enumerable.Range(0, ParticipationRules.ReliabilityMinRecords)
            .Select(_ => new MatchParticipant
            {
                MatchId = Guid.NewGuid(),
                UserId = p.UserId,
                Status = ParticipantStatus.Attended
            })
            .ToList();
        var f = new Fixture(s, history);

        await f.Sut.SubmitAsync(Request(s, entries: (p.UserId, true)));

        Assert.AreEqual(ParticipationRules.ReliabilityMinRecords + 1, p.User.MatchesPlayed);
        Assert.AreEqual(100, p.User.ReliabilityScore);
    }

    [TestMethod]
    public async Task SubmitAsync_NoShowAndLateCancelsLowerTheReliabilityScore()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var attended = ParticipationRules.ReliabilityMinRecords;
        var history = Enumerable.Range(0, attended)
            .Select(_ => new MatchParticipant { MatchId = Guid.NewGuid(), UserId = p.UserId, Status = ParticipantStatus.Attended })
            .Append(new MatchParticipant
            {
                MatchId = Guid.NewGuid(),
                UserId = p.UserId,
                Status = ParticipantStatus.Cancelled,
                IsLateCancel = true
            })
            .ToList();
        var f = new Fixture(s, history);

        await f.Sut.SubmitAsync(Request(s, entries: (p.UserId, false)));

        // attended = history only, noShow = 1 (this match), lateCancel = 1.
        var total = attended + 1 + 1;
        Assert.AreEqual(attended, p.User.MatchesPlayed);
        Assert.AreEqual((int)Math.Round(attended * Percentages.Full / total), p.User.ReliabilityScore);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenTheMatchWasModifiedConcurrently_ReturnsConflict()
    {
        var s = EndedMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);
        f.Matches.ThrowOnSave(new DbUpdateConcurrencyException("row changed"));

        var response = await f.Sut.SubmitAsync(Request(s, entries: (p.UserId, true)));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AttendanceMessages.ConcurrentChange, response);
    }
}
