using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.RequestData;
using PlayOn.Services.Data.Participation.ResponseModels;

namespace PlayOn.Services.Tests;

[TestClass]
public class ParticipationServiceTests
{
    private sealed class Fixture
    {
        public Fixture(
            IEnumerable<Match>? matches = null,
            IEnumerable<MatchParticipant>? participants = null,
            IEnumerable<SportPreference>? preferences = null)
        {
            Matches = new RepositoryMock<Match>(matches);
            Participants = new RepositoryMock<MatchParticipant>(participants);
            Preferences = new RepositoryMock<SportPreference>(preferences);
            Notifications = new RepositoryMock<Notification>();

            // Untracked reads see what was last saved; tracked reads see the live entities (like a real DbContext).
            Participants.SimulateDatabaseSnapshots();

            // The database transaction is replaced by a pass-through: the work runs against the mocks.
            Matches.PassThroughTransactions<ServiceResponse<JoinMatchResponseModel>>();
            Matches.PassThroughTransactions<ServiceResponse<LeaveMatchResponseModel>>();

            Sut = new ParticipationService(
                Matches.Object, Participants.Object, Preferences.Object, Notifications.Object, Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public RepositoryMock<Match> Matches { get; }

        public RepositoryMock<MatchParticipant> Participants { get; }

        public RepositoryMock<SportPreference> Preferences { get; }

        public RepositoryMock<Notification> Notifications { get; }

        public ParticipationService Sut { get; }

        public static Fixture For(
            MatchScenario s,
            IEnumerable<MatchParticipant>? extraParticipants = null,
            IEnumerable<SportPreference>? preferences = null,
            IEnumerable<Match>? extraMatches = null)
        {
            return new Fixture(
                new[] { s.Match }.Concat(extraMatches ?? Array.Empty<Match>()),
                s.Participants.Concat(extraParticipants ?? Array.Empty<MatchParticipant>()),
                preferences);
        }
    }

    private static DateOnly InDays(int days) => new TestClock().Today.AddDays(days);

    private static ParticipationRequestData Request(MatchScenario s, Guid userId)
        => new() { MatchId = s.Match.Id, UserId = userId };

    /// <summary>A match comfortably in the future, with room for a handful of players.</summary>
    private static MatchScenario FutureMatch(
        MatchStatus status = MatchStatus.Open, int minPlayers = 4, int maxPlayers = 10)
        => new(InDays(5), new TimeOnly(18, 0), status, minPlayers: minPlayers, maxPlayers: maxPlayers, durationMinutes: 60);

    /// <summary>A match starting in the given number of minutes from the frozen "now".</summary>
    private static MatchScenario MatchStartingIn(int minutes, MatchStatus status = MatchStatus.Confirmed)
    {
        var start = new TestClock().Now.AddMinutes(minutes);
        return new MatchScenario(DateOnly.FromDateTime(start), TimeOnly.FromDateTime(start), status, maxPlayers: 10, minPlayers: 2);
    }

    private static List<MatchParticipant> Strikes(Guid userId, int count, DateTime changedOn)
        => Enumerable.Range(0, count)
            .Select(_ => new MatchParticipant
            {
                MatchId = Guid.NewGuid(),
                UserId = userId,
                Status = ParticipantStatus.NoShow,
                StatusChangedOn = changedOn
            })
            .ToList();

    // =====================================================================
    // JoinAsync
    // =====================================================================

    [TestMethod]
    public async Task JoinAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = Fixture.For(FutureMatch());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.JoinAsync(null!));
    }

    [TestMethod]
    public async Task JoinAsync_UnknownMatch_ReturnsNotFound()
    {
        var s = FutureMatch();
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(new ParticipationRequestData { MatchId = Guid.NewGuid(), UserId = Guid.NewGuid() });

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task JoinAsync_DeletedMatch_ReturnsNotFound()
    {
        var s = FutureMatch();
        s.Match.IsDeleted = true;
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    [DataRow(MatchStatus.Completed)]
    public async Task JoinAsync_MatchThatIsNotOpenOrConfirmed_ReturnsConflict(MatchStatus status)
    {
        var s = FutureMatch(status);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.MatchClosedMessage, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task JoinAsync_MatchThatAlreadyStarted_ReturnsConflict()
    {
        var s = MatchStartingIn(-30);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.MatchClosedMessage, response);
    }

    [TestMethod]
    [DataRow(ParticipantStatus.Joined)]
    [DataRow(ParticipantStatus.Waitlisted)]
    public async Task JoinAsync_UserAlreadyJoinedOrWaitlisted_ReturnsDuplicateConflict(ParticipantStatus existing)
    {
        var s = FutureMatch();
        var p = s.AddParticipant(existing);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, p.UserId));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.DuplicateJoinMessage, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    [DataRow(ParticipantStatus.Attended)]
    [DataRow(ParticipantStatus.NoShow)]
    public async Task JoinAsync_UserWithAFinalisedParticipation_CannotJoinAgain(ParticipantStatus existing)
    {
        var s = FutureMatch();
        var p = s.AddParticipant(existing);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, p.UserId));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.CannotJoinAgain, response);
    }

    [TestMethod]
    public async Task JoinAsync_UserBlockedByStrikes_ReturnsFailure()
    {
        var s = FutureMatch();
        var user = TestData.NewUser();
        var f = Fixture.For(s, Strikes(user.Id, ParticipationRules.StrikesToBlock, new TestClock().Now.AddMinutes(-1)));

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ParticipationMessages.BlockedByStrikes, response);
        Assert.AreEqual(0, f.Participants.Added.Count);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task JoinAsync_FewerStrikesThanTheBlockLimit_StillAllowsJoining()
    {
        var s = FutureMatch();
        var user = TestData.NewUser();
        var f = Fixture.For(s, Strikes(user.Id, ParticipationRules.StrikesToBlock - 1, new TestClock().Now.AddMinutes(-1)));

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task JoinAsync_StrikesOlderThanTheStrikeWindow_AreIgnored()
    {
        var s = FutureMatch();
        var user = TestData.NewUser();
        var old = new TestClock().Now.AddDays(-(ParticipationRules.StrikeWindowDays + 1));
        var f = Fixture.For(s, Strikes(user.Id, ParticipationRules.StrikesToBlock, old));

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task JoinAsync_SkillOutsideTheMatchRange_ReturnsFailure()
    {
        var s = new MatchScenario(InDays(5), minSkill: TestData.HighestSkill, maxSkill: TestData.HighestSkill);
        var user = TestData.NewUser();
        var preference = TestData.NewPreference(user, s.Sport, TestData.LowestSkill);
        var f = Fixture.For(s, preferences: new[] { preference });

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ParticipationMessages.SkillOutOfRange, response);
    }

    [TestMethod]
    public async Task JoinAsync_SkillInsideTheMatchRange_IsAccepted()
    {
        var s = new MatchScenario(InDays(5), minSkill: TestData.HighestSkill, maxSkill: TestData.HighestSkill);
        var user = TestData.NewUser();
        var preference = TestData.NewPreference(user, s.Sport, TestData.HighestSkill);
        var f = Fixture.For(s, preferences: new[] { preference });

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task JoinAsync_OverlappingBookingTheSameDay_ReturnsFailure()
    {
        var s = new MatchScenario(InDays(5), new TimeOnly(18, 0), durationMinutes: 60);
        var user = TestData.NewUser();
        var other = new MatchScenario(InDays(5), new TimeOnly(18, 30), durationMinutes: 60, title: "Other");
        other.AddParticipant(ParticipantStatus.Joined, user);
        var f = Fixture.For(s, other.Participants, extraMatches: new[] { other.Match });

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ParticipationMessages.OverlappingBooking, response);
    }

    [TestMethod]
    public async Task JoinAsync_BackToBackMatches_DoNotOverlap()
    {
        var s = new MatchScenario(InDays(5), new TimeOnly(18, 0), durationMinutes: 60);
        var user = TestData.NewUser();
        var other = new MatchScenario(InDays(5), new TimeOnly(19, 0), durationMinutes: 60, title: "Next");
        other.AddParticipant(ParticipantStatus.Joined, user);
        var f = Fixture.For(s, other.Participants, extraMatches: new[] { other.Match });

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task JoinAsync_CancelledOrOtherDayMatchesDoNotCountAsOverlap()
    {
        var s = new MatchScenario(InDays(5), new TimeOnly(18, 0), durationMinutes: 60);
        var user = TestData.NewUser();
        var cancelled = new MatchScenario(InDays(5), new TimeOnly(18, 0), MatchStatus.Cancelled, title: "Cancelled");
        cancelled.AddParticipant(ParticipantStatus.Joined, user);
        var otherDay = new MatchScenario(InDays(6), new TimeOnly(18, 0), title: "Other day");
        otherDay.AddParticipant(ParticipantStatus.Joined, user);
        var f = Fixture.For(
            s,
            cancelled.Participants.Concat(otherDay.Participants),
            extraMatches: new[] { cancelled.Match, otherDay.Match });

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task JoinAsync_MatchWithFreeSpots_AddsTheUserAsJoinedWithoutConfirmingTheMatch()
    {
        var s = FutureMatch(minPlayers: 4);
        s.AddParticipant(ParticipantStatus.Joined, s.Organiser);
        var user = TestData.NewUser();
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, user.Id));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(ParticipantStatus.Joined, response.ResponseData.Status);
        Assert.AreEqual(0, response.ResponseData.WaitlistPosition);
        Assert.IsFalse(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(MatchStatus.Open, s.Match.Status);

        var added = f.Participants.Added.Single();
        Assert.AreEqual(s.Match.Id, added.MatchId);
        Assert.AreEqual(user.Id, added.UserId);
        Assert.AreEqual(ParticipantStatus.Joined, added.Status);
        Assert.AreEqual(f.Clock.Now, added.JoinedOn);
        Assert.AreEqual(f.Clock.Now, added.StatusChangedOn);
        Assert.IsFalse(added.IsLateCancel);

        Assert.AreEqual(1, f.Matches.TransactionCount);
        Assert.AreEqual(1, f.Matches.SaveCount);
        Assert.AreEqual(0, f.Notifications.Added.Count);
    }

    [TestMethod]
    public async Task JoinAsync_ReachingTheMinimumPlayers_ConfirmsTheMatchAndNotifiesEveryPlayer()
    {
        var s = FutureMatch(minPlayers: 3);
        var organiser = s.AddParticipant(ParticipantStatus.Joined, s.Organiser);
        var other = s.AddParticipant(ParticipantStatus.Joined);
        s.AddParticipant(ParticipantStatus.Waitlisted);
        var joiner = TestData.NewUser("Joiner");
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, joiner.Id));

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(MatchStatus.Confirmed, s.Match.Status);

        CollectionAssert.AreEquivalent(
            new[] { organiser.UserId, other.UserId, joiner.Id },
            f.Notifications.Added.Select(x => x.UserId).ToList());
        Assert.IsTrue(f.Notifications.Added.All(x =>
            x.Type == NotificationType.MatchConfirmed
            && x.MatchId == s.Match.Id
            && x.Message == string.Format(ParticipationMessages.MatchConfirmedFormat, s.Match.Title)));
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task JoinAsync_AlreadyConfirmedMatch_DoesNotReportAnotherConfirmation()
    {
        var s = FutureMatch(MatchStatus.Confirmed, minPlayers: 2);
        s.AddParticipants(2, ParticipantStatus.Joined);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.Succeeded(response);
        Assert.IsFalse(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(MatchStatus.Confirmed, s.Match.Status);
        Assert.AreEqual(0, f.Notifications.Added.Count);
    }

    [TestMethod]
    public async Task JoinAsync_FullMatch_PutsTheUserOnTheWaitlistWithTheNextPosition()
    {
        var s = FutureMatch(maxPlayers: 2);
        s.AddParticipants(2, ParticipantStatus.Joined);
        s.AddParticipants(2, ParticipantStatus.Waitlisted);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(ParticipantStatus.Waitlisted, response.ResponseData.Status);
        Assert.AreEqual(3, response.ResponseData.WaitlistPosition);
        Assert.IsFalse(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(ParticipantStatus.Waitlisted, f.Participants.Added.Single().Status);
    }

    [TestMethod]
    public async Task JoinAsync_UserWhoPreviouslyCancelled_ReusesTheirParticipationRecord()
    {
        var s = FutureMatch();
        var previous = s.AddParticipant(
            ParticipantStatus.Cancelled, joinedOn: new DateTime(2026, 11, 1), isLateCancel: true);
        var f = Fixture.For(s);

        var response = await f.Sut.JoinAsync(Request(s, previous.UserId));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Participants.Added.Count, "The existing record is updated, not duplicated.");
        Assert.AreEqual(ParticipantStatus.Joined, previous.Status);
        Assert.AreEqual(f.Clock.Now, previous.JoinedOn);
        Assert.AreEqual(f.Clock.Now, previous.StatusChangedOn);
        Assert.IsFalse(previous.IsLateCancel);
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    // ---------- JoinAsync: concurrency handling ----------

    [TestMethod]
    public async Task JoinAsync_ConcurrencyConflictOnFirstAttempt_IsRetriedAndSucceeds()
    {
        var s = FutureMatch();
        var f = Fixture.For(s);
        f.Matches.PassThroughTransactions<ServiceResponse<JoinMatchResponseModel>>(
            attempt => attempt == 0 ? new DbUpdateConcurrencyException("changed") : null);

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(2, f.Matches.TransactionCount);
        Assert.AreEqual(1, f.Matches.ClearChangeTrackerCount);
    }

    [TestMethod]
    public async Task JoinAsync_ConcurrencyConflictOnEveryAttempt_GivesUpWithAConflict()
    {
        var s = FutureMatch();
        var f = Fixture.For(s);
        f.Matches.PassThroughTransactions<ServiceResponse<JoinMatchResponseModel>>(
            _ => new DbUpdateConcurrencyException("changed"));

        var response = await f.Sut.JoinAsync(Request(s, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.ConcurrencyMessage, response);
        Assert.AreEqual(RetryPolicy.MaxConcurrencyRetries + 1, f.Matches.TransactionCount);
        Assert.AreEqual(RetryPolicy.MaxConcurrencyRetries + 1, f.Matches.ClearChangeTrackerCount);
    }

    [TestMethod]
    public async Task JoinAsync_UnexpectedDatabaseUpdateError_ClearsTheTrackerAndIsRethrown()
    {
        var s = FutureMatch();
        var f = Fixture.For(s);
        f.Matches.PassThroughTransactions<ServiceResponse<JoinMatchResponseModel>>(
            _ => new DbUpdateException("boom", new InvalidOperationException()));

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => f.Sut.JoinAsync(Request(s, Guid.NewGuid())));

        Assert.AreEqual(1, f.Matches.ClearChangeTrackerCount);
        Assert.AreEqual(1, f.Matches.TransactionCount, "An unknown error must not be retried.");
    }

    // =====================================================================
    // LeaveAsync
    // =====================================================================

    [TestMethod]
    public async Task LeaveAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = Fixture.For(FutureMatch());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.LeaveAsync(null!));
    }

    [TestMethod]
    public async Task LeaveAsync_UnknownOrDeletedMatch_ReturnsNotFound()
    {
        var deleted = FutureMatch();
        deleted.Match.IsDeleted = true;
        var f = Fixture.For(deleted);

        var unknown = await f.Sut.LeaveAsync(new ParticipationRequestData { MatchId = Guid.NewGuid(), UserId = Guid.NewGuid() });
        var deletedResponse = await f.Sut.LeaveAsync(Request(deleted, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.NotFound, unknown);
        ResponseAssert.HasStatus(ServiceStatus.NotFound, deletedResponse);
    }

    [TestMethod]
    public async Task LeaveAsync_TheOrganiser_CannotLeave()
    {
        var s = FutureMatch();
        s.AddParticipant(ParticipantStatus.Joined, s.Organiser);
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, s.Organiser.Id));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.OrganiserCannotLeave, response);
    }

    [TestMethod]
    public async Task LeaveAsync_MatchNoLongerOpen_ReturnsConflict()
    {
        var s = FutureMatch(MatchStatus.Cancelled);
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, p.UserId));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.MatchClosedMessage, response);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LeaveAsync_UserNotActiveInTheMatch_ReturnsConflict(bool previouslyCancelled)
    {
        var s = FutureMatch();
        var cancelled = s.AddParticipant(ParticipantStatus.Cancelled);
        var f = Fixture.For(s);
        var userId = previouslyCancelled ? cancelled.UserId : Guid.NewGuid();

        var response = await f.Sut.LeaveAsync(Request(s, userId));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.NotParticipant, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task LeaveAsync_WellBeforeTheStart_CancelsWithoutAStrike()
    {
        var s = FutureMatch(minPlayers: 4);
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        s.AddParticipant(ParticipantStatus.Joined);
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.Succeeded(response);
        Assert.IsFalse(response.ResponseData.IsLateCancel);
        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Cancelled, leaver.Status);
        Assert.AreEqual(f.Clock.Now, leaver.StatusChangedOn);
        Assert.IsFalse(leaver.IsLateCancel);
        Assert.AreEqual(0, f.Notifications.Added.Count);
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task LeaveAsync_JoinedPlayerLeavingCloseToTheStart_IsALateCancelWithAStrikeNotification()
    {
        var s = MatchStartingIn(ParticipationRules.LateCancelHours * 60 - 30);
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(response.ResponseData.IsLateCancel);
        Assert.IsTrue(leaver.IsLateCancel);

        var strike = f.Notifications.Added.Single();
        Assert.AreEqual(leaver.UserId, strike.UserId);
        Assert.AreEqual(NotificationType.StrikeAdded, strike.Type);
        Assert.AreEqual(s.Match.Id, strike.MatchId);
        Assert.AreEqual(
            string.Format(
                ParticipationMessages.LateLeaveStrikeFormat,
                s.Match.Title,
                ParticipationRules.LateCancelHours,
                ParticipationRules.StrikeWindowDays),
            strike.Message);
    }

    [TestMethod]
    public async Task LeaveAsync_WaitlistedPlayerLeavingCloseToTheStart_IsNotPenalisedAndNobodyIsPromoted()
    {
        var s = MatchStartingIn(ParticipationRules.LateCancelHours * 60 - 30);
        var waiting = s.AddParticipant(ParticipantStatus.Waitlisted);
        var other = s.AddParticipant(ParticipantStatus.Waitlisted);
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, waiting.UserId));

        ResponseAssert.Succeeded(response);
        Assert.IsFalse(response.ResponseData.IsLateCancel);
        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Cancelled, waiting.Status);
        Assert.AreEqual(ParticipantStatus.Waitlisted, other.Status);
        Assert.AreEqual(0, f.Notifications.Added.Count);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenAJoinedPlayerLeavesAFullMatch_PromotesTheFirstWaitlistedPlayer()
    {
        var s = FutureMatch(MatchStatus.Confirmed, minPlayers: 3, maxPlayers: 3);
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        s.AddParticipants(2, ParticipantStatus.Joined);
        var first = s.AddParticipant(ParticipantStatus.Waitlisted, joinedOn: new DateTime(2026, 11, 10));
        var second = s.AddParticipant(ParticipantStatus.Waitlisted, joinedOn: new DateTime(2026, 11, 11));
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Joined, first.Status);
        Assert.AreEqual(f.Clock.Now, first.StatusChangedOn);
        Assert.AreEqual(ParticipantStatus.Waitlisted, second.Status);
        Assert.AreEqual(MatchStatus.Confirmed, s.Match.Status, "The promotion keeps the match at its minimum.");

        var promotion = f.Notifications.Added.Single();
        Assert.AreEqual(first.UserId, promotion.UserId);
        Assert.AreEqual(NotificationType.Promoted, promotion.Type);
        Assert.AreEqual(string.Format(ParticipationMessages.PromotedFormat, s.Match.Title), promotion.Message);
    }

    [TestMethod]
    public async Task LeaveAsync_SkipsWaitlistedPlayersWhoNoLongerQualify()
    {
        var s = FutureMatch(MatchStatus.Confirmed, minPlayers: 2, maxPlayers: 2);
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        s.AddParticipant(ParticipantStatus.Joined);
        var blockedUser = TestData.NewUser("Blocked");
        var blocked = s.AddParticipant(ParticipantStatus.Waitlisted, blockedUser, new DateTime(2026, 11, 10));
        var eligible = s.AddParticipant(ParticipantStatus.Waitlisted, joinedOn: new DateTime(2026, 11, 11));
        var strikes = Strikes(blockedUser.Id, ParticipationRules.StrikesToBlock, new TestClock().Now.AddMinutes(-1));
        var f = Fixture.For(s, strikes);

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(ParticipantStatus.Waitlisted, blocked.Status);
        Assert.AreEqual(ParticipantStatus.Joined, eligible.Status);
        Assert.AreEqual(eligible.UserId, f.Notifications.Added.Single().UserId);
    }

    [TestMethod]
    public async Task LeaveAsync_WithNobodyToPromote_ReopensAConfirmedMatchThatFellBelowTheMinimum()
    {
        var s = FutureMatch(MatchStatus.Confirmed, minPlayers: 3, maxPlayers: 10);
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        s.AddParticipants(2, ParticipantStatus.Joined);
        var f = Fixture.For(s);

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.Succeeded(response);
        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(MatchStatus.Open, s.Match.Status);
    }

    [TestMethod]
    public async Task LeaveAsync_ConcurrencyConflictOnFirstAttempt_IsRetriedAndSucceeds()
    {
        var s = FutureMatch();
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        var f = Fixture.For(s);
        f.Matches.PassThroughTransactions<ServiceResponse<LeaveMatchResponseModel>>(
            attempt => attempt == 0 ? new DbUpdateConcurrencyException("changed") : null);

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(2, f.Matches.TransactionCount);
        Assert.AreEqual(1, f.Matches.ClearChangeTrackerCount);
    }

    [TestMethod]
    public async Task LeaveAsync_ConcurrencyConflictOnEveryAttempt_GivesUpWithAConflict()
    {
        var s = FutureMatch();
        var leaver = s.AddParticipant(ParticipantStatus.Joined);
        var f = Fixture.For(s);
        f.Matches.PassThroughTransactions<ServiceResponse<LeaveMatchResponseModel>>(
            _ => new DbUpdateConcurrencyException("changed"));

        var response = await f.Sut.LeaveAsync(Request(s, leaver.UserId));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(ParticipationMessages.ConcurrencyMessage, response);
        Assert.AreEqual(RetryPolicy.MaxConcurrencyRetries + 1, f.Matches.TransactionCount);
    }

    // =====================================================================
    // GetSinglePageAsync ("my matches")
    // =====================================================================

    private static MyMatchesTab CancelledTab()
        => Enum.GetValues<MyMatchesTab>().First(t =>
            t != MyMatchesTab.Upcoming && t != MyMatchesTab.Waitlist && t != MyMatchesTab.Past);

    private sealed class MyMatchesData
    {
        public ApplicationUser User { get; } = TestData.NewUser("Me");

        public List<MatchScenario> Scenarios { get; } = new();

        public MatchScenario Add(
            int dayOffset, ParticipantStatus status, string title,
            MatchStatus matchStatus = MatchStatus.Confirmed, bool deleted = false, ApplicationUser? who = null)
        {
            var s = new MatchScenario(InDays(dayOffset), new TimeOnly(23, 0), matchStatus, title);
            s.Match.IsDeleted = deleted;
            s.AddParticipant(status, who ?? User);
            Scenarios.Add(s);
            return s;
        }

        public Fixture ToFixture() => new(
            Scenarios.Select(x => x.Match),
            Scenarios.SelectMany(x => x.Participants));
    }

    private static List<string> Titles(ServiceResponse<PageResult<MyMatchResponseModel>> response)
        => response.ResponseData.PageItems.Select(x => x.Title).ToList();

    [TestMethod]
    public async Task GetSinglePageAsync_NullArguments_ThrowArgumentNullException()
    {
        var f = new MyMatchesData().ToFixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.GetSinglePageAsync(null!, Page()));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => f.Sut.GetSinglePageAsync(new MyMatchesRequestData { UserId = Guid.NewGuid() }, null!));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_UndefinedTab_ReturnsInvalidInput()
    {
        var f = new MyMatchesData().ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Guid.NewGuid(), Tab = (MyMatchesTab)999 }, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    [TestMethod]
    public async Task GetSinglePageAsync_UpcomingTab_ListsJoinedFutureMatchesSoonestFirst()
    {
        var d = new MyMatchesData();
        d.Add(4, ParticipantStatus.Joined, "Later");
        d.Add(2, ParticipantStatus.Joined, "Sooner");
        d.Add(3, ParticipantStatus.Waitlisted, "On waitlist");
        d.Add(-2, ParticipantStatus.Joined, "Already played");
        d.Add(3, ParticipantStatus.Joined, "Match cancelled", MatchStatus.Cancelled);
        d.Add(3, ParticipantStatus.Joined, "Deleted", deleted: true);
        d.Add(3, ParticipantStatus.Joined, "Somebody else's", who: TestData.NewUser("Not me"));
        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = MyMatchesTab.Upcoming }, Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(new[] { "Sooner", "Later" }, Titles(response));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WaitlistTab_ListsWaitlistedFutureMatches()
    {
        var d = new MyMatchesData();
        d.Add(3, ParticipantStatus.Waitlisted, "Waiting");
        d.Add(3, ParticipantStatus.Joined, "Playing");
        d.Add(-1, ParticipantStatus.Waitlisted, "Missed out");
        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = MyMatchesTab.Waitlist }, Page());

        CollectionAssert.AreEqual(new[] { "Waiting" }, Titles(response));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_PastTab_ListsFinishedMatchesNewestFirst()
    {
        var d = new MyMatchesData();
        d.Add(-3, ParticipantStatus.Attended, "Attended", MatchStatus.Completed);
        d.Add(-1, ParticipantStatus.Joined, "Never recorded");
        d.Add(-5, ParticipantStatus.NoShow, "Skipped", MatchStatus.Completed);
        d.Add(4, ParticipantStatus.Joined, "Future");
        d.Add(-2, ParticipantStatus.Attended, "Cancelled match", MatchStatus.Cancelled);
        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = MyMatchesTab.Past }, Page());

        CollectionAssert.AreEqual(new[] { "Never recorded", "Attended", "Skipped" }, Titles(response));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_CancelledTab_ListsCancelledParticipationsAndCancelledMatches()
    {
        var d = new MyMatchesData();
        d.Add(3, ParticipantStatus.Cancelled, "I left");
        d.Add(3, ParticipantStatus.Joined, "Organiser cancelled", MatchStatus.Cancelled);
        d.Add(3, ParticipantStatus.Joined, "Still on");
        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = CancelledTab() }, Page());

        CollectionAssert.AreEquivalent(new[] { "I left", "Organiser cancelled" }, Titles(response));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheMatchDetailsFlagsAndWaitlistPosition()
    {
        var d = new MyMatchesData();
        var s = d.Add(3, ParticipantStatus.Waitlisted, "Waiting game");
        var ahead = TestData.NewUser("Ahead");
        // somebody who joined the waitlist earlier is ahead of "me"
        s.AddParticipant(ParticipantStatus.Waitlisted, ahead, new DateTime(2026, 10, 1));
        s.Participants.First(x => x.UserId == d.User.Id).JoinedOn = new DateTime(2026, 10, 5);
        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = MyMatchesTab.Waitlist }, Page());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(s.Match.Id, item.Id);
        Assert.AreEqual(s.Sport.Name, item.SportName);
        Assert.AreEqual(s.Venue.Name, item.VenueName);
        Assert.AreEqual(s.Venue.City, item.City);
        Assert.AreEqual(s.Venue.Date, item.Date);
        Assert.AreEqual(ParticipantStatus.Waitlisted, item.Status);
        Assert.AreEqual(MatchStatus.Confirmed, item.MatchStatus);
        Assert.AreEqual(2, item.WaitlistPosition);
        Assert.IsFalse(item.IsOrganiser);
        Assert.IsFalse(item.CanRate);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_FlagsOrganiserAndRatableMatches()
    {
        var d = new MyMatchesData();
        var s = d.Add(-2, ParticipantStatus.Attended, "Done", MatchStatus.Completed, who: null);
        s.Match.OrganiserId = d.User.Id;
        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = MyMatchesTab.Past }, Page());

        var item = response.ResponseData.PageItems.Single();
        Assert.IsTrue(item.IsOrganiser);
        Assert.IsTrue(item.CanRate);
        Assert.AreEqual(0, item.WaitlistPosition);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_Paginates()
    {
        var d = new MyMatchesData();
        for (var i = 1; i <= 5; i++)
        {
            d.Add(i, ParticipantStatus.Joined, $"Match {i}");
        }

        var f = d.ToFixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = d.User.Id, Tab = MyMatchesTab.Upcoming }, Page(2, 2));

        CollectionAssert.AreEqual(new[] { "Match 3", "Match 4" }, Titles(response));
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
    }
}
