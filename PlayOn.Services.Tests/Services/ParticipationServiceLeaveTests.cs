using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.RequestData;
using PlayOn.Services.Data.Participation.ResponseModels;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for ParticipationServiceLeaveTests.</summary>
[TestClass]
public sealed partial class ParticipationServiceLeaveTests : PlayOnServiceTest
{
    private PlayOn.Services.Contracts.IParticipationService CreateService()
        => fixture.ResolveService<PlayOn.Services.Contracts.IParticipationService>();

    private Task<ServiceResponse<LeaveMatchResponseModel>> LeaveAsync(Match match, ApplicationUser? user = null)
        => CreateService().LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = (user ?? Player).Id });

    /// <summary>A match that the player has joined.</summary>
    private Match AddJoinedMatch(
        DateOnly? date = null, TimeOnly? startsAt = null, MatchStatus status = MatchStatus.Open,
        int minPlayers = 2, int maxPlayers = 4, ParticipantStatus playerStatus = ParticipantStatus.Joined,
        string? title = null)
    {
        var match = AddMatch(date ?? FutureDate, startsAt, status, title: title, minPlayers: minPlayers, maxPlayers: maxPlayers);
        TestData.AddParticipant(match, Player, playerStatus, joinedOn: Clock.LocalNow.AddDays(-2));
        return Database.SeedMatch(match);
    }

    // ---------------- checks ----------------

    /// <summary>Verifies LeaveAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_NullRequest_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => CreateService().LeaveAsync(null!));
    }

    /// <summary>Verifies LeaveAsync UnknownDeletedOrEventlessMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_UnknownDeletedOrEventlessMatch_ReturnsNotFound()
    {
        var deleted = AddMatch(FutureDate, matchDeleted: true);
        var eventless = new Match { Id = Guid.NewGuid(), Title = "x", Event = null };
        Database.Seed(eventless);

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id, eventless.Id })
        {
            var response = await CreateService().LeaveAsync(new ParticipationRequestData { MatchId = id, UserId = Player.Id });
            ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
        }
    }

    /// <summary>Verifies LeaveAsync TheOrganiser CannotLeave behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_TheOrganiser_CannotLeave()
    {
        var match = AddMatch(FutureDate);
        TestData.AddParticipant(match, Organiser, ParticipantStatus.Joined);
        Database.SeedMatch(match);

        var response = await LeaveAsync(match, Organiser);

        ResponseAssert.IsConflict(response, ParticipationMessages.OrganiserCannotLeave);
        Assert.AreEqual(0, Database.SaveChangesCallCount);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    /// <summary>Verifies LeaveAsync MatchThatIsClosed IsAConflict behavior.</summary>
    [DataRow(MatchStatus.Completed)]
    public async Task LeaveAsync_MatchThatIsClosed_IsAConflict(MatchStatus status)
    {
        var match = AddJoinedMatch(status: status);

        ResponseAssert.IsConflict(await LeaveAsync(match), ParticipationMessages.MatchClosedMessage);
    }

    /// <summary>Verifies LeaveAsync MatchThatAlreadyStarted IsAConflict behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_MatchThatAlreadyStarted_IsAConflict()
    {
        var match = AddJoinedMatch(TestData.Today, new TimeOnly(11, 0));

        ResponseAssert.IsConflict(await LeaveAsync(match), ParticipationMessages.MatchClosedMessage);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(ParticipantStatus.Cancelled)]
    /// <summary>Verifies LeaveAsync PlayerWhoIsNotJoinedOrWaitlisted IsAConflict behavior.</summary>
    [DataRow(ParticipantStatus.Attended)]
    public async Task LeaveAsync_PlayerWhoIsNotJoinedOrWaitlisted_IsAConflict(ParticipantStatus? status)
    {
        var match = AddMatch(FutureDate);
        if (status.HasValue)
        {
            TestData.AddParticipant(match, Player, status.Value);
            Database.SeedMatch(match);
        }

        ResponseAssert.IsConflict(await LeaveAsync(match), ParticipationMessages.NotParticipant);
    }

    // ---------------- leaving ----------------

    /// <summary>Verifies LeaveAsync JoinedPlayer LeavesWithoutAStrike behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_JoinedPlayer_LeavesWithoutAStrike()
    {
        var match = AddJoinedMatch(minPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 1);
        var participant = ParticipantOf(match, Player)!;

        var response = await LeaveAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.IsFalse(response.ResponseData.IsLateCancel);
        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Cancelled, participant.Status);
        Assert.AreEqual(Clock.LocalNow, participant.StatusChangedOn);
        Assert.IsFalse(participant.IsLateCancel);
        Assert.AreEqual(0, Database.Set<Notification>().Items.Count);
        Assert.AreEqual(1, Database.SaveChangesCallCount);
        CollectionAssert.AreEqual(new[] { System.Data.IsolationLevel.Serializable }, Database.Transactions);
    }

    /// <summary>Verifies LeaveAsync WaitlistedPlayer LeavesWithoutAnyEffectOnTheMatch behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WaitlistedPlayer_LeavesWithoutAnyEffectOnTheMatch()
    {
        var match = AddMatch(FutureDate, maxPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 2);
        TestData.AddParticipant(match, Player, ParticipantStatus.Waitlisted);
        var other = AddParticipants(match, ParticipantStatus.Waitlisted, 1)[0];
        Database.SeedMatch(match);

        var response = await LeaveAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Cancelled, ParticipantOf(match, Player)!.Status);
        Assert.AreEqual(ParticipantStatus.Waitlisted, other.Status);
        Assert.AreEqual(MatchStatus.Open, match.Status);
    }

    // ---------------- late cancellation ----------------

    /// <summary>Verifies LeaveAsync JoinedPlayerLeavingShortlyBeforeTheStart GetsAStrike behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_JoinedPlayerLeavingShortlyBeforeTheStart_GetsAStrike()
    {
        var match = AddJoinedMatch(TestData.Today, new TimeOnly(13, 0)); // one hour after the clock
        match.Title = "Derby";
        Database.SeedMatch(match);
        var participant = ParticipantOf(match, Player)!;

        var response = await LeaveAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.IsTrue(response.ResponseData.IsLateCancel);
        Assert.IsTrue(participant.IsLateCancel);
        var notification = Database.Set<Notification>().Items.Single();
        Assert.AreEqual(Player.Id, notification.UserId);
        Assert.AreEqual(NotificationType.StrikeAdded, notification.Type);
        Assert.AreEqual(
            string.Format(
                ParticipationMessages.LateLeaveStrikeFormat, "Derby", ParticipationRules.LateCancelHours, ParticipationRules.StrikeWindowDays),
            notification.Message);
        Assert.AreEqual(match.Id, notification.MatchId);
    }

    /// <summary>Verifies LeaveAsync ExactlyTheLateCancelPeriodBeforeTheStart IsNotLate behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_ExactlyTheLateCancelPeriodBeforeTheStart_IsNotLate()
    {
        var match = AddJoinedMatch(TestData.Today, new TimeOnly(12 + ParticipationRules.LateCancelHours, 0));

        var response = await LeaveAsync(match);

        Assert.IsFalse(response.ResponseData.IsLateCancel);
    }

    /// <summary>Verifies LeaveAsync OneMinuteInsideTheLateCancelPeriod IsLate behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_OneMinuteInsideTheLateCancelPeriod_IsLate()
    {
        var match = AddJoinedMatch(TestData.Today, new TimeOnly(11 + ParticipationRules.LateCancelHours, 59));

        var response = await LeaveAsync(match);

        Assert.IsTrue(response.ResponseData.IsLateCancel);
    }

    /// <summary>Verifies LeaveAsync WaitlistedPlayerLeavingLate GetsNoStrike behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WaitlistedPlayerLeavingLate_GetsNoStrike()
    {
        var match = AddJoinedMatch(TestData.Today, new TimeOnly(13, 0), playerStatus: ParticipantStatus.Waitlisted);

        var response = await LeaveAsync(match);

        Assert.IsFalse(response.ResponseData.IsLateCancel);
        Assert.AreEqual(0, Database.Set<Notification>().Items.Count);
    }

    // ---------------- promotion from the waiting list ----------------

    /// <summary>Verifies LeaveAsync WhenPlayersAreWaiting PromotesTheOneWhoWaitedLongest behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WhenPlayersAreWaiting_PromotesTheOneWhoWaitedLongest()
    {
        var match = AddJoinedMatch(title: "Derby", maxPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 1); // the match is full: the player and one more
        var late = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted, joinedOn: Clock.LocalNow.AddHours(-1));
        var early = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted, joinedOn: Clock.LocalNow.AddDays(-1));
        Database.SeedMatch(match);

        var response = await LeaveAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.IsTrue(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Joined, early.Status);
        Assert.AreEqual(Clock.LocalNow, early.StatusChangedOn);
        Assert.AreEqual(ParticipantStatus.Waitlisted, late.Status);
        var notification = Database.Set<Notification>().Items.Single();
        Assert.AreEqual(early.UserId, notification.UserId);
        Assert.AreEqual(NotificationType.Promoted, notification.Type);
        Assert.AreEqual(string.Format(ParticipationMessages.PromotedFormat, match.Title), notification.Message);
    }

    /// <summary>Verifies LeaveAsync PromotionTiesAreBrokenByUserId behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_PromotionTiesAreBrokenByUserId()
    {
        var match = AddJoinedMatch(maxPlayers: 1);
        var joinedOn = Clock.LocalNow.AddDays(-1);
        var a = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted, joinedOn: joinedOn);
        var b = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted, joinedOn: joinedOn);
        Database.SeedMatch(match);
        var expected = new[] { a, b }.OrderBy(x => x.UserId).First();

        await LeaveAsync(match);

        Assert.AreEqual(ParticipantStatus.Joined, expected.Status);
    }

    /// <summary>Verifies LeaveAsync NobodyWaiting PromotesNobody behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_NobodyWaiting_PromotesNobody()
    {
        var match = AddJoinedMatch(maxPlayers: 2);

        var response = await LeaveAsync(match);

        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
    }

    /// <summary>Verifies LeaveAsync WhenAPlaceIsFree PromotesAWaitingPlayer behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WhenAPlaceIsFree_PromotesAWaitingPlayer()
    {
        // Three places: the leaving player and another one are joined, and one player is waiting.
        var match = AddJoinedMatch(maxPlayers: 3);
        AddParticipants(match, ParticipantStatus.Joined, 1);
        var waiting = AddParticipants(match, ParticipantStatus.Waitlisted, 1)[0];

        var response = await LeaveAsync(match);

        Assert.IsTrue(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Joined, waiting.Status);
    }

    /// <summary>Verifies LeaveAsync WaitingPlayerWhoNoLongerMeetsTheRules IsSkipped behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WaitingPlayerWhoNoLongerMeetsTheRules_IsSkipped()
    {
        var match = AddJoinedMatch(maxPlayers: 1);
        var blocked = TestData.AddParticipant(match, TestData.NewUser("Blocked"), ParticipantStatus.Waitlisted, joinedOn: Clock.LocalNow.AddDays(-3));
        var eligible = TestData.AddParticipant(match, TestData.NewUser("Eligible"), ParticipantStatus.Waitlisted, joinedOn: Clock.LocalNow.AddDays(-1));
        Database.SeedMatch(match);
        AddStrike(blocked.User, Clock.LocalNow.AddDays(-5));
        AddStrike(blocked.User, Clock.LocalNow.AddDays(-4));
        AddStrike(blocked.User, Clock.LocalNow.AddDays(-3));

        var response = await LeaveAsync(match);

        Assert.IsTrue(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Waitlisted, blocked.Status);
        Assert.AreEqual(ParticipantStatus.Joined, eligible.Status);
    }

    /// <summary>Verifies LeaveAsync WaitingPlayerOutsideTheSkillRange IsSkipped behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WaitingPlayerOutsideTheSkillRange_IsSkipped()
    {
        var match = AddJoinedMatch(maxPlayers: 1);
        var waiting = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted);
        Database.SeedMatch(match);
        match.MinSkill = SkillLevel.Advanced;
        match.MaxSkill = SkillLevel.Advanced;
        Database.SeedMatch(match);

        var response = await LeaveAsync(match);

        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Waitlisted, waiting.Status);
    }

    /// <summary>Verifies LeaveAsync WaitingPlayerWhoIsBookedElsewhere IsSkipped behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WaitingPlayerWhoIsBookedElsewhere_IsSkipped()
    {
        var match = AddJoinedMatch(maxPlayers: 1);
        var waiting = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted);
        Database.SeedMatch(match);
        var other = AddMatch(match.Event!.Venue.Date, match.Event.Venue.StartsAt);
        TestData.AddParticipant(other, waiting.User, ParticipantStatus.Joined);
        Database.SeedMatch(other);

        var response = await LeaveAsync(match);

        Assert.IsFalse(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Waitlisted, waiting.Status);
    }

    // ---------------- match status ----------------

    /// <summary>Verifies LeaveAsync ConfirmedMatchDropsBelowTheMinimum BecomesOpenAgain behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_ConfirmedMatchDropsBelowTheMinimum_BecomesOpenAgain()
    {
        var match = AddJoinedMatch(status: MatchStatus.Confirmed, minPlayers: 2, maxPlayers: 4);
        AddParticipants(match, ParticipantStatus.Joined, 1);

        await LeaveAsync(match);

        Assert.AreEqual(MatchStatus.Open, match.Status);
    }

    /// <summary>Verifies LeaveAsync ConfirmedMatchStaysConfirmed WhenAWaitingPlayerTakesTheSpot behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_ConfirmedMatchStaysConfirmed_WhenAWaitingPlayerTakesTheSpot()
    {
        var match = AddJoinedMatch(status: MatchStatus.Confirmed, minPlayers: 2, maxPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 1);
        AddParticipants(match, ParticipantStatus.Waitlisted, 1);

        var response = await LeaveAsync(match);

        Assert.IsTrue(response.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, match.Status);
    }

    /// <summary>Verifies LeaveAsync ConfirmedMatchWithEnoughPlayersLeft StaysConfirmed behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_ConfirmedMatchWithEnoughPlayersLeft_StaysConfirmed()
    {
        var match = AddJoinedMatch(status: MatchStatus.Confirmed, minPlayers: 2, maxPlayers: 6);
        AddParticipants(match, ParticipantStatus.Joined, 3);

        await LeaveAsync(match);

        Assert.AreEqual(MatchStatus.Confirmed, match.Status);
    }

    /// <summary>Verifies LeaveAsync MarksTheMatchForConcurrencyChecking behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_MarksTheMatchForConcurrencyChecking()
    {
        var match = AddJoinedMatch();

        await LeaveAsync(match);

        Assert.AreEqual(1, Database.UpdatedEntities.Count(x => ReferenceEquals(x, match)));
    }

    // ---------------- concurrency and retries ----------------

    /// <summary>Verifies LeaveAsync ConcurrencyConflicts AreRetried behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_ConcurrencyConflicts_AreRetried()
    {
        var match = AddJoinedMatch();
        Database.FailNextSaves(2, () => new DbUpdateConcurrencyException("The row was changed."));

        var response = await LeaveAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(3, Database.SaveChangesCallCount);
        Assert.AreEqual(ParticipantStatus.Cancelled, ParticipantOf(match, Player)!.Status);
    }

    /// <summary>Verifies LeaveAsync RetryStartsFromTheSavedState behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_RetryStartsFromTheSavedState()
    {
        // The first attempt marks the player as cancelled and then fails to save. If that edit were not
        // discarded, the retry would no longer find an active participation and report a conflict.
        var match = AddJoinedMatch();
        Database.FailNextSaves(1, () => new DbUpdateConcurrencyException("The row was changed."));

        ResponseAssert.IsSuccess(await LeaveAsync(match));
    }

    /// <summary>Verifies LeaveAsync WhenEveryAttemptConflicts GivesUpWithAConflict behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_WhenEveryAttemptConflicts_GivesUpWithAConflict()
    {
        var match = AddJoinedMatch();
        Database.SaveChangesFailure = _ => new DbUpdateConcurrencyException("The row was changed.");

        var response = await LeaveAsync(match);

        ResponseAssert.IsConflict(response, ParticipationMessages.ConcurrencyMessage);
        Assert.AreEqual(RetryPolicy.MaxConcurrencyRetries + 1, Database.SaveChangesCallCount);
        Assert.AreEqual(ParticipantStatus.Joined, ParticipantOf(match, Player)!.Status, "The failed edit is discarded.");
    }

    /// <summary>Verifies LeaveAsync Deadlock IsRetried behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_Deadlock_IsRetried()
    {
        var match = AddJoinedMatch();
        var failure = DbUpdateWithSqlError(1205);
        Database.FailNextSaves(1, () => failure);

        ResponseAssert.IsSuccess(await LeaveAsync(match));
        Assert.AreEqual(2, Database.SaveChangesCallCount);
    }

    /// <summary>Verifies LeaveAsync OtherDatabaseErrors AreNotSwallowed behavior.</summary>
    [TestMethod]
    public async Task LeaveAsync_OtherDatabaseErrors_AreNotSwallowed()
    {
        var match = AddJoinedMatch();
        Database.SaveChangesFailure = _ => new DbUpdateException("Something else went wrong.");

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => LeaveAsync(match));

        Assert.AreEqual(1, Database.ClearChangeTrackerCallCount);
    }
}
