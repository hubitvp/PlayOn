using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for ParticipationServiceJoinTests.</summary>
[TestClass]
public sealed partial class ParticipationServiceJoinTests : PlayOnServiceTest
{
    private PlayOn.Services.Contracts.IParticipationService CreateService()
        => fixture.ResolveService<PlayOn.Services.Contracts.IParticipationService>();

    private ParticipationRequestData JoinRequest(Match match, ApplicationUser? user = null) => new()
    {
        MatchId = match.Id,
        UserId = (user ?? Player).Id
    };

    private Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>> JoinAsync(Match match, ApplicationUser? user = null)
    {
        fixture.PersistUser(user ?? Player);
        return CreateService().JoinAsync(JoinRequest(match, user));
    }

    // ---------------- existence and state of the match ----------------

    /// <summary>Verifies JoinAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_NullRequest_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => CreateService().JoinAsync(null!));
    }

    /// <summary>Verifies JoinAsync UnknownDeletedOrEventlessMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_UnknownDeletedOrEventlessMatch_ReturnsNotFound()
    {
        var deleted = AddMatch(FutureDate, matchDeleted: true);
        var eventless = new Match { Id = Guid.NewGuid(), Title = "x", Event = null };
        Database.Seed(eventless);

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id, eventless.Id })
        {
            var response = await CreateService().JoinAsync(new ParticipationRequestData { MatchId = id, UserId = Player.Id });
            ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
        }
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    /// <summary>Verifies JoinAsync MatchThatIsClosed IsAConflict behavior.</summary>
    [DataRow(MatchStatus.Completed)]
    public async Task JoinAsync_MatchThatIsClosed_IsAConflict(MatchStatus status)
    {
        var match = AddMatch(FutureDate, status: status);

        var response = await JoinAsync(match);

        ResponseAssert.IsConflict(response, ParticipationMessages.MatchClosedMessage);
        Assert.IsNull(ParticipantOf(match, Player));
    }

    /// <summary>Verifies JoinAsync MatchThatAlreadyStarted IsAConflict behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_MatchThatAlreadyStarted_IsAConflict()
    {
        var match = AddMatch(TestData.Today, new TimeOnly(11, 59)); // the clock says 12:00

        ResponseAssert.IsConflict(await JoinAsync(match), ParticipationMessages.MatchClosedMessage);
    }

    /// <summary>Verifies JoinAsync MatchLaterToday CanStillBeJoined behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_MatchLaterToday_CanStillBeJoined()
    {
        var match = AddMatch(TestData.Today, new TimeOnly(12, 1));

        ResponseAssert.IsSuccess(await JoinAsync(match));
    }

    // ---------------- existing participation ----------------

    [TestMethod]
    [DataRow(ParticipantStatus.Joined)]
    /// <summary>Verifies JoinAsync AlreadyJoinedOrWaitlisted IsAConflict behavior.</summary>
    [DataRow(ParticipantStatus.Waitlisted)]
    public async Task JoinAsync_AlreadyJoinedOrWaitlisted_IsAConflict(ParticipantStatus status)
    {
        var match = AddMatch(FutureDate);
        TestData.AddParticipant(match, Player, status);
        Database.SeedMatch(match);

        var response = await JoinAsync(match);

        ResponseAssert.IsConflict(response, ParticipationMessages.DuplicateJoinMessage);
        Assert.AreEqual(0, Database.SaveChangesCallCount);
    }

    [TestMethod]
    [DataRow(ParticipantStatus.Attended)]
    /// <summary>Verifies JoinAsync AlreadyPlayedTheMatch CannotJoinAgain behavior.</summary>
    [DataRow(ParticipantStatus.NoShow)]
    public async Task JoinAsync_AlreadyPlayedTheMatch_CannotJoinAgain(ParticipantStatus status)
    {
        var match = AddMatch(FutureDate);
        TestData.AddParticipant(match, Player, status);
        Database.SeedMatch(match);

        ResponseAssert.IsConflict(await JoinAsync(match), ParticipationMessages.CannotJoinAgain);
    }

    /// <summary>Verifies JoinAsync AfterLeaving ReusesTheParticipation behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_AfterLeaving_ReusesTheParticipation()
    {
        var match = AddMatch(FutureDate);
        var participant = TestData.AddParticipant(
            match, Player, ParticipantStatus.Cancelled,
            joinedOn: Clock.LocalNow.AddDays(-3), statusChangedOn: Clock.LocalNow.AddDays(-1), isLateCancel: true);
        Database.SeedMatch(match);

        var response = await JoinAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(ParticipantStatus.Joined, response.ResponseData.Status);
        Assert.AreEqual(1, Database.Set<MatchParticipant>().Items.Count, "No second row is created.");
        Assert.AreEqual(ParticipantStatus.Joined, participant.Status);
        Assert.AreEqual(Clock.LocalNow, participant.JoinedOn);
        Assert.AreEqual(Clock.LocalNow, participant.StatusChangedOn);
        Assert.IsFalse(participant.IsLateCancel);
    }

    // ---------------- rules: strikes ----------------

    /// <summary>Verifies JoinAsync ThreeRecentStrikes BlocksTheUser behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_ThreeRecentStrikes_BlocksTheUser()
    {
        AddStrike(Player, Clock.LocalNow.AddDays(-20), noShow: true);
        AddStrike(Player, Clock.LocalNow.AddDays(-10), noShow: false); // a late cancellation
        AddStrike(Player, Clock.LocalNow.AddDays(-3), noShow: true);
        var match = AddMatch(FutureDate);

        var response = await JoinAsync(match);

        ResponseAssert.IsInvalid(response, ParticipationMessages.BlockedByStrikes);
        Assert.IsNull(ParticipantOf(match, Player));
    }

    /// <summary>Verifies JoinAsync TwoStrikes AreNotEnoughToBlock behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_TwoStrikes_AreNotEnoughToBlock()
    {
        AddStrike(Player, Clock.LocalNow.AddDays(-5));
        AddStrike(Player, Clock.LocalNow.AddDays(-2));

        ResponseAssert.IsSuccess(await JoinAsync(AddMatch(FutureDate)));
    }

    /// <summary>Verifies JoinAsync StrikesOutsideTheWindow AreNotCounted behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_StrikesOutsideTheWindow_AreNotCounted()
    {
        AddStrike(Player, Clock.LocalNow.AddDays(-(ParticipationRules.StrikeWindowDays + 1)));
        AddStrike(Player, Clock.LocalNow.AddDays(-(ParticipationRules.StrikeWindowDays + 5)));
        AddStrike(Player, Clock.LocalNow.AddDays(-3));

        ResponseAssert.IsSuccess(await JoinAsync(AddMatch(FutureDate)));
    }

    /// <summary>Verifies JoinAsync StrikeJustInsideTheWindow IsCounted behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_StrikeJustInsideTheWindow_IsCounted()
    {
        // Only the newest strike decides when the block ends, so keep it recent.
        AddStrike(Player, Clock.LocalNow.AddDays(-ParticipationRules.StrikeWindowDays));
        AddStrike(Player, Clock.LocalNow.AddDays(-30));
        AddStrike(Player, Clock.LocalNow.AddDays(-1));

        ResponseAssert.IsInvalid(await JoinAsync(AddMatch(FutureDate)), ParticipationMessages.BlockedByStrikes);
    }

    /// <summary>Verifies JoinAsync BlockEndsAfterTheBlockPeriodSinceTheLastStrike behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_BlockEndsAfterTheBlockPeriodSinceTheLastStrike()
    {
        var lastStrike = Clock.LocalNow.AddDays(-ParticipationRules.BlockDays).AddMinutes(-1);
        AddStrike(Player, lastStrike.AddDays(-20));
        AddStrike(Player, lastStrike.AddDays(-10));
        AddStrike(Player, lastStrike);

        ResponseAssert.IsSuccess(await JoinAsync(AddMatch(FutureDate)));
    }

    /// <summary>Verifies JoinAsync StillBlockedJustBeforeTheBlockPeriodEnds behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_StillBlockedJustBeforeTheBlockPeriodEnds()
    {
        var lastStrike = Clock.LocalNow.AddDays(-ParticipationRules.BlockDays).AddMinutes(1);
        AddStrike(Player, lastStrike.AddDays(-20));
        AddStrike(Player, lastStrike.AddDays(-10));
        AddStrike(Player, lastStrike);

        ResponseAssert.IsInvalid(await JoinAsync(AddMatch(FutureDate)), ParticipationMessages.BlockedByStrikes);
    }

    /// <summary>Verifies JoinAsync StrikesOfOtherUsersAreIgnored behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_StrikesOfOtherUsersAreIgnored()
    {
        var other = TestData.NewUser();
        AddStrike(other, Clock.LocalNow.AddDays(-3));
        AddStrike(other, Clock.LocalNow.AddDays(-4));
        AddStrike(other, Clock.LocalNow.AddDays(-5));

        ResponseAssert.IsSuccess(await JoinAsync(AddMatch(FutureDate)));
    }

    // ---------------- rules: skill ----------------

    /// <summary>Verifies JoinAsync WithoutASkillPreference IsTreatedAsABeginner behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_WithoutASkillPreference_IsTreatedAsABeginner()
    {
        var beginnersMatch = AddMatch(FutureDate, minSkill: SkillLevel.Beginner, maxSkill: SkillLevel.Beginner);
        var intermediateMatch = AddMatch(FutureDate, minSkill: SkillLevel.Intermediate, maxSkill: SkillLevel.Advanced);

        ResponseAssert.IsSuccess(await JoinAsync(beginnersMatch));
        ResponseAssert.IsInvalid(await JoinAsync(intermediateMatch), ParticipationMessages.SkillOutOfRange);
    }

    [TestMethod]
    [DataRow(SkillLevel.Beginner, SkillLevel.Intermediate, SkillLevel.Advanced, false)]
    [DataRow(SkillLevel.Intermediate, SkillLevel.Intermediate, SkillLevel.Advanced, true)]
    [DataRow(SkillLevel.Advanced, SkillLevel.Intermediate, SkillLevel.Advanced, true)]
    [DataRow(SkillLevel.Advanced, SkillLevel.Beginner, SkillLevel.Intermediate, false)]
    /// <summary>Verifies JoinAsync SkillMustBeWithinTheRangeOfTheMatch behavior.</summary>
    [DataRow(SkillLevel.Beginner, SkillLevel.Beginner, SkillLevel.Intermediate, true)]
    public async Task JoinAsync_SkillMustBeWithinTheRangeOfTheMatch(
        SkillLevel playerSkill, SkillLevel minSkill, SkillLevel maxSkill, bool allowed)
    {
        var match = AddMatch(FutureDate, minSkill: minSkill, maxSkill: maxSkill);
        var sport = match.Event!.Sport;
        Database.Seed(TestData.NewPreference(Player, sport, playerSkill));

        var response = await JoinAsync(match);

        if (allowed)
        {
            ResponseAssert.IsSuccess(response);
        }
        else
        {
            ResponseAssert.IsInvalid(response, ParticipationMessages.SkillOutOfRange);
        }
    }

    /// <summary>Verifies JoinAsync OnlyTheSkillForTheSportOfTheMatchCounts behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_OnlyTheSkillForTheSportOfTheMatchCounts()
    {
        var match = AddMatch(FutureDate, minSkill: SkillLevel.Advanced, maxSkill: SkillLevel.Advanced);
        Database.Seed(TestData.NewPreference(Player, TestData.NewSport("Other sport"), SkillLevel.Advanced));

        ResponseAssert.IsInvalid(await JoinAsync(match), ParticipationMessages.SkillOutOfRange);
    }

    // ---------------- rules: overlapping bookings ----------------

    private Match AddOtherBooking(
        DateOnly date, TimeOnly startsAt, int durationMinutes = 60,
        ParticipantStatus status = ParticipantStatus.Joined, MatchStatus matchStatus = MatchStatus.Open, bool deleted = false)
    {
        var other = AddMatch(date, startsAt, matchStatus, durationMinutes: durationMinutes, matchDeleted: deleted);
        TestData.AddParticipant(other, Player, status);
        return Database.SeedMatch(other);
    }

    [TestMethod]
    [DataRow(17, 30, 60, true)]   // 17:30-18:30 overlaps 18:00-19:00
    [DataRow(18, 0, 60, true)]    // same time
    [DataRow(18, 30, 120, true)]  // starts inside
    [DataRow(16, 0, 60, false)]   // 16:00-17:00 is before
    [DataRow(17, 0, 60, false)]   // ends exactly when the new match starts
    /// <summary>Verifies JoinAsync OverlappingMatchOnTheSameDay IsRejected behavior.</summary>
    [DataRow(19, 0, 60, false)]   // starts exactly when the new match ends
    public async Task JoinAsync_OverlappingMatchOnTheSameDay_IsRejected(int hour, int minute, int duration, bool overlaps)
    {
        var match = AddMatch(FutureDate, new TimeOnly(18, 0), durationMinutes: 60);
        AddOtherBooking(FutureDate, new TimeOnly(hour, minute), duration);

        var response = await JoinAsync(match);

        if (overlaps)
        {
            ResponseAssert.IsInvalid(response, ParticipationMessages.OverlappingBooking);
        }
        else
        {
            ResponseAssert.IsSuccess(response);
        }
    }

    /// <summary>Verifies JoinAsync WaitlistedPlaceInAnotherMatch AlsoOverlaps behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_WaitlistedPlaceInAnotherMatch_AlsoOverlaps()
    {
        var match = AddMatch(FutureDate, new TimeOnly(18, 0));
        AddOtherBooking(FutureDate, new TimeOnly(18, 0), status: ParticipantStatus.Waitlisted);

        ResponseAssert.IsInvalid(await JoinAsync(match), ParticipationMessages.OverlappingBooking);
    }

    /// <summary>Verifies JoinAsync BookingsThatDoNotCount DoNotOverlap behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_BookingsThatDoNotCount_DoNotOverlap()
    {
        var match = AddMatch(FutureDate, new TimeOnly(18, 0));
        AddOtherBooking(FutureDate.AddDays(1), new TimeOnly(18, 0));                                    // another day
        AddOtherBooking(FutureDate, new TimeOnly(18, 0), status: ParticipantStatus.Cancelled);          // left
        AddOtherBooking(FutureDate, new TimeOnly(18, 0), matchStatus: MatchStatus.Cancelled);           // cancelled match
        AddOtherBooking(FutureDate, new TimeOnly(18, 0), deleted: true);                                // deleted match

        ResponseAssert.IsSuccess(await JoinAsync(match));
    }

    // ---------------- outcome ----------------

    /// <summary>Verifies JoinAsync MatchWithFreeSpots JoinsThePlayer behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_MatchWithFreeSpots_JoinsThePlayer()
    {
        var match = AddMatch(FutureDate, minPlayers: 3, maxPlayers: 4);

        var response = await JoinAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(ParticipantStatus.Joined, response.ResponseData.Status);
        Assert.AreEqual(0, response.ResponseData.WaitlistPosition);
        Assert.IsFalse(response.ResponseData.MatchConfirmed);
        var participant = ParticipantOf(match, Player)!;
        Assert.AreEqual(ParticipantStatus.Joined, participant.Status);
        Assert.AreEqual(Clock.LocalNow, participant.JoinedOn);
        Assert.AreEqual(Clock.LocalNow, participant.StatusChangedOn);
        Assert.IsFalse(participant.IsLateCancel);
        Assert.AreEqual(MatchStatus.Open, match.Status);
        Assert.AreEqual(0, Database.Set<Notification>().Items.Count);
    }

    /// <summary>Verifies JoinAsync RunsInASerializableTransaction AndMarksTheMatchForConcurrencyChecking behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_RunsInASerializableTransaction_AndMarksTheMatchForConcurrencyChecking()
    {
        var match = AddMatch(FutureDate);

        await JoinAsync(match);

        CollectionAssert.AreEqual(new[] { System.Data.IsolationLevel.Serializable }, Database.Transactions);
        Assert.AreEqual(1, Database.SaveChangesCallCount);
        Assert.AreEqual(1, Database.UpdatedEntities.Count(x => ReferenceEquals(x, match)));
    }

    /// <summary>Verifies JoinAsync WhenTheMatchIsFull PutsThePlayerOnTheWaitingList behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_WhenTheMatchIsFull_PutsThePlayerOnTheWaitingList()
    {
        var match = AddMatch(FutureDate, maxPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 2);
        AddParticipants(match, ParticipantStatus.Waitlisted, 2);

        var response = await JoinAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(ParticipantStatus.Waitlisted, response.ResponseData.Status);
        Assert.AreEqual(3, response.ResponseData.WaitlistPosition);
        Assert.IsFalse(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(ParticipantStatus.Waitlisted, ParticipantOf(match, Player)!.Status);
    }

    /// <summary>Verifies JoinAsync PlayersWhoLeftDoNotTakeASpot behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_PlayersWhoLeftDoNotTakeASpot()
    {
        var match = AddMatch(FutureDate, maxPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 1);
        AddParticipants(match, ParticipantStatus.Cancelled, 5);

        var response = await JoinAsync(match);

        Assert.AreEqual(ParticipantStatus.Joined, response.ResponseData.Status);
    }

    /// <summary>Verifies JoinAsync TheJoinThatReachesTheMinimum ConfirmsTheMatchAndNotifiesEveryone behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_TheJoinThatReachesTheMinimum_ConfirmsTheMatchAndNotifiesEveryone()
    {
        var match = AddMatch(FutureDate, title: "Derby", minPlayers: 3, maxPlayers: 6);
        var first = AddParticipants(match, ParticipantStatus.Joined, 2);
        AddParticipants(match, ParticipantStatus.Waitlisted, 1);   // waiting players are not notified
        AddParticipants(match, ParticipantStatus.Cancelled, 1);    // neither are players who left

        var response = await JoinAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.IsTrue(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(MatchStatus.Confirmed, match.Status);
        var notifications = Database.Set<Notification>().Items;
        CollectionAssert.AreEquivalent(
            first.Select(x => x.UserId).Append(Player.Id).ToList(),
            notifications.Select(x => x.UserId).ToList());
        foreach (var notification in notifications)
        {
            Assert.AreEqual(NotificationType.MatchConfirmed, notification.Type);
            Assert.AreEqual(string.Format(ParticipationMessages.MatchConfirmedFormat, "Derby"), notification.Message);
            Assert.AreEqual(match.Id, notification.MatchId);
            Assert.AreEqual(Clock.LocalNow, notification.CreatedOn);
        }
    }

    /// <summary>Verifies JoinAsync RejoiningPlayerWhoCompletesTheMinimum IsNotifiedOnce behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_RejoiningPlayerWhoCompletesTheMinimum_IsNotifiedOnce()
    {
        var match = AddMatch(FutureDate, minPlayers: 2, maxPlayers: 4);
        AddParticipants(match, ParticipantStatus.Joined, 1);
        TestData.AddParticipant(match, Player, ParticipantStatus.Cancelled);
        Database.SeedMatch(match);

        await JoinAsync(match);

        Assert.AreEqual(2, Database.Set<Notification>().Items.Count);
        Assert.AreEqual(1, Database.Set<Notification>().Items.Count(x => x.UserId == Player.Id));
    }

    /// <summary>Verifies JoinAsync MatchThatIsAlreadyConfirmed SendsNoNewConfirmation behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_MatchThatIsAlreadyConfirmed_SendsNoNewConfirmation()
    {
        var match = AddMatch(FutureDate, status: MatchStatus.Confirmed, minPlayers: 2, maxPlayers: 6);
        AddParticipants(match, ParticipantStatus.Joined, 3);

        var response = await JoinAsync(match);

        Assert.IsFalse(response.ResponseData.MatchConfirmed);
        Assert.AreEqual(MatchStatus.Confirmed, match.Status);
        Assert.AreEqual(0, Database.Set<Notification>().Items.Count);
    }

    /// <summary>Verifies JoinAsync WhenAnotherPlayerTookTheLastSpot ThePlayerIsWaitlisted behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_WhenAnotherPlayerTookTheLastSpot_ThePlayerIsWaitlisted()
    {
        var match = AddMatch(FutureDate, minPlayers: 2, maxPlayers: 2);
        AddParticipants(match, ParticipantStatus.Joined, 1);
        ResponseAssert.IsSuccess(await JoinAsync(match, TestData.NewUser())); // takes the last spot and confirms the match

        var response = await JoinAsync(match);

        Assert.AreEqual(ParticipantStatus.Waitlisted, response.ResponseData.Status);
        Assert.AreEqual(1, response.ResponseData.WaitlistPosition);
        Assert.IsFalse(response.ResponseData.MatchConfirmed, "Waiting players do not confirm a match.");
    }

    // ---------------- concurrency and retries ----------------

    /// <summary>Verifies JoinAsync ConcurrencyConflicts AreRetried behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_ConcurrencyConflicts_AreRetried()
    {
        var match = AddMatch(FutureDate);
        Database.FailNextSaves(2, () => new DbUpdateConcurrencyException("The row was changed."));

        var response = await JoinAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(3, Database.SaveChangesCallCount);
        Assert.AreEqual(2, Database.ClearChangeTrackerCallCount);
        Assert.AreEqual(1, Database.Set<MatchParticipant>().Items.Count(x => x.UserId == Player.Id));
    }

    /// <summary>Verifies JoinAsync RetryStartsFromTheSavedState behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_RetryStartsFromTheSavedState()
    {
        var match = AddMatch(FutureDate);
        var participant = TestData.AddParticipant(match, Player, ParticipantStatus.Cancelled);
        Database.SeedMatch(match);
        Database.FailNextSaves(1, () => new DbUpdateConcurrencyException("The row was changed."));

        var response = await JoinAsync(match);

        // Without discarding the unsaved edit of the failed attempt, the retry would see a joined player.
        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(ParticipantStatus.Joined, participant.Status);
    }

    /// <summary>Verifies JoinAsync WhenEveryAttemptConflicts GivesUpWithAConflict behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_WhenEveryAttemptConflicts_GivesUpWithAConflict()
    {
        var match = AddMatch(FutureDate);
        Database.SaveChangesFailure = _ => new DbUpdateConcurrencyException("The row was changed.");

        var response = await JoinAsync(match);

        ResponseAssert.IsConflict(response, ParticipationMessages.ConcurrencyMessage);
        Assert.AreEqual(RetryPolicy.MaxConcurrencyRetries + 1, Database.SaveChangesCallCount);
        Assert.IsNull(ParticipantOf(match, Player));
    }

    [TestMethod]
    [DataRow(2627)] // unique constraint
    /// <summary>Verifies JoinAsync UniqueViolation MeansTheUserJoinedInTheMeantime behavior.</summary>
    [DataRow(2601)] // unique index
    public async Task JoinAsync_UniqueViolation_MeansTheUserJoinedInTheMeantime(int errorNumber)
    {
        var match = AddMatch(FutureDate);
        var failure = DbUpdateWithSqlError(errorNumber);
        Database.SaveChangesFailure = _ => failure;

        var response = await JoinAsync(match);

        ResponseAssert.IsConflict(response, ParticipationMessages.DuplicateJoinMessage);
        Assert.AreEqual(1, Database.SaveChangesCallCount, "A duplicate is not retried.");
        Assert.AreEqual(1, Database.ClearChangeTrackerCallCount);
    }

    [TestMethod]
    [DataRow(1205)] // deadlock victim
    /// <summary>Verifies JoinAsync DeadlocksAndLockTimeouts AreRetried behavior.</summary>
    [DataRow(1222)] // lock timeout
    public async Task JoinAsync_DeadlocksAndLockTimeouts_AreRetried(int errorNumber)
    {
        var match = AddMatch(FutureDate);
        var failure = DbUpdateWithSqlError(errorNumber);
        Database.FailNextSaves(1, () => failure);

        var response = await JoinAsync(match);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(2, Database.SaveChangesCallCount);
    }

    /// <summary>Verifies JoinAsync DeadlockThatNeverGoesAway IsEventuallyThrown behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_DeadlockThatNeverGoesAway_IsEventuallyThrown()
    {
        var match = AddMatch(FutureDate);
        var failure = DbUpdateWithSqlError(1205);
        Database.SaveChangesFailure = _ => failure;

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => JoinAsync(match));

        Assert.AreEqual(RetryPolicy.MaxConcurrencyRetries + 1, Database.SaveChangesCallCount);
    }

    /// <summary>Verifies JoinAsync OtherDatabaseErrors AreNotSwallowed behavior.</summary>
    [TestMethod]
    public async Task JoinAsync_OtherDatabaseErrors_AreNotSwallowed()
    {
        var match = AddMatch(FutureDate);
        Database.SaveChangesFailure = _ => new DbUpdateException("Something else went wrong.");

        await Assert.ThrowsExactlyAsync<DbUpdateException>(() => JoinAsync(match));

        Assert.AreEqual(1, Database.SaveChangesCallCount);
        Assert.AreEqual(1, Database.ClearChangeTrackerCallCount);
    }
}
