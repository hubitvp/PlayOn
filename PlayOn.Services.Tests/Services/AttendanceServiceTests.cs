using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Attendance.RequestData;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for AttendanceServiceTests.</summary>
[TestClass]
public sealed partial class AttendanceServiceTests : PlayOnServiceTest
{
    private readonly ApplicationUser stranger = TestData.NewUser("Stranger");

    private PlayOn.Services.Contracts.IAttendanceService CreateService()
        => fixture.ResolveService<PlayOn.Services.Contracts.IAttendanceService>();

    /// <summary>A match that has ended (yesterday) and that is not closed yet.</summary>
    private Match AddEndedMatch(MatchStatus status = MatchStatus.Open, string? title = null)
        => AddMatch(TestData.Today.AddDays(-1), new TimeOnly(18, 0), status, title: title, durationMinutes: 60);

    private static AttendanceRequestData Request(Match match, Guid actorId, bool isAdmin, params (ApplicationUser User, bool Attended)[] entries) => new()
    {
        MatchId = match.Id,
        ActorId = actorId,
        ActorIsAdmin = isAdmin,
        Entries = entries.Select(x => new AttendanceEntryRequestData { UserId = x.User.Id, Attended = x.Attended }).ToList()
    };

    // ---------------- access rules shared by GetAsync and SubmitAsync ----------------

    /// <summary>Verifies GetAsync EmptyMatchId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetAsync_EmptyMatchId_ReturnsNotFound()
    {
        var response = await CreateService().GetAsync(Guid.Empty, Organiser.Id, false);

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies GetAsync UnknownDeletedOrEventlessMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetAsync_UnknownDeletedOrEventlessMatch_ReturnsNotFound()
    {
        var deleted = AddMatch(TestData.Today.AddDays(-1), matchDeleted: true);
        var eventless = new Match { Id = Guid.NewGuid(), Title = "x", Event = null };
        Database.Seed(eventless);

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id, eventless.Id })
        {
            ResponseAssert.HasStatus(await CreateService().GetAsync(id, Organiser.Id, true), ServiceStatus.NotFound);
        }
    }

    /// <summary>Verifies GetAsync UserWhoIsNotTheOrganiser IsForbidden behavior.</summary>
    [TestMethod]
    public async Task GetAsync_UserWhoIsNotTheOrganiser_IsForbidden()
    {
        var match = AddEndedMatch();

        ResponseAssert.HasStatus(await CreateService().GetAsync(match.Id, stranger.Id, false), ServiceStatus.Forbidden);
    }

    /// <summary>Verifies GetAsync Administrator MayTakeAttendanceForAnyMatch behavior.</summary>
    [TestMethod]
    public async Task GetAsync_Administrator_MayTakeAttendanceForAnyMatch()
    {
        var match = AddEndedMatch();

        ResponseAssert.IsSuccess(await CreateService().GetAsync(match.Id, stranger.Id, true));
    }

    /// <summary>Verifies GetAsync CancelledMatch HasNoAttendance behavior.</summary>
    [TestMethod]
    public async Task GetAsync_CancelledMatch_HasNoAttendance()
    {
        var match = AddEndedMatch(MatchStatus.Cancelled);

        ResponseAssert.IsConflict(await CreateService().GetAsync(match.Id, Organiser.Id, false), AttendanceMessages.MatchCancelled);
    }

    /// <summary>Verifies GetAsync CompletedMatch WasAlreadyRecorded behavior.</summary>
    [TestMethod]
    public async Task GetAsync_CompletedMatch_WasAlreadyRecorded()
    {
        var match = AddEndedMatch(MatchStatus.Completed);

        ResponseAssert.IsConflict(await CreateService().GetAsync(match.Id, Organiser.Id, false), AttendanceMessages.AlreadyRecorded);
    }

    /// <summary>Verifies GetAsync MatchThatHasNotEnded IsAConflict behavior.</summary>
    [TestMethod]
    public async Task GetAsync_MatchThatHasNotEnded_IsAConflict()
    {
        var match = AddMatch(TestData.Today, new TimeOnly(11, 1), durationMinutes: 60); // ends at 12:01, the clock says 12:00

        ResponseAssert.IsConflict(await CreateService().GetAsync(match.Id, Organiser.Id, false), AttendanceMessages.MatchNotEnded);
    }

    /// <summary>Verifies GetAsync MatchThatEndsExactlyNow HasEnded behavior.</summary>
    [TestMethod]
    public async Task GetAsync_MatchThatEndsExactlyNow_HasEnded()
    {
        var match = AddMatch(TestData.Today, new TimeOnly(11, 0), durationMinutes: 60);

        ResponseAssert.IsSuccess(await CreateService().GetAsync(match.Id, Organiser.Id, false));
    }

    // ---------------- GetAsync ----------------

    /// <summary>Verifies GetAsync ListsTheJoinedPlayersInTheOrderTheyJoined behavior.</summary>
    [TestMethod]
    public async Task GetAsync_ListsTheJoinedPlayersInTheOrderTheyJoined()
    {
        var match = AddEndedMatch(title: "Derby");
        var second = TestData.AddParticipant(match, TestData.NewUser("Second", "Plovdiv"), ParticipantStatus.Joined, joinedOn: Clock.LocalNow.AddDays(-4));
        var first = TestData.AddParticipant(match, TestData.NewUser("First", "Varna"), ParticipantStatus.Joined, joinedOn: Clock.LocalNow.AddDays(-6));
        TestData.AddParticipant(match, TestData.NewUser("Waiting"), ParticipantStatus.Waitlisted);
        TestData.AddParticipant(match, TestData.NewUser("Left"), ParticipantStatus.Cancelled);
        Database.SeedMatch(match);

        var response = await CreateService().GetAsync(match.Id, Organiser.Id, false);

        ResponseAssert.IsSuccess(response);
        var data = response.ResponseData;
        Assert.AreEqual(match.Id, data.MatchId);
        Assert.AreEqual("Derby", data.Title);
        Assert.AreEqual(match.Event!.Venue.Name, data.VenueName);
        Assert.AreEqual(match.Event.Venue.City, data.City);
        Assert.AreEqual(TestData.Today.AddDays(-1), data.Date);
        Assert.AreEqual(new TimeOnly(18, 0), data.StartsAt);
        Assert.AreEqual(60, data.DurationMinutes);
        CollectionAssert.AreEqual(new[] { first.UserId, second.UserId }, data.Players.Select(x => x.UserId).ToList());
        Assert.AreEqual("First", data.Players[0].DisplayName);
        Assert.AreEqual("Varna", data.Players[0].City);
    }

    // ---------------- SubmitAsync: validation and access ----------------

    /// <summary>Verifies SubmitAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_NullRequest_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => CreateService().SubmitAsync(null!));
    }

    /// <summary>Verifies SubmitAsync NoEntries IsInvalid behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_NoEntries_IsInvalid()
    {
        var match = AddEndedMatch();

        var response = await CreateService().SubmitAsync(Request(match, Organiser.Id, false));

        ResponseAssert.IsInvalid(response, AttendanceMessages.MarkEveryPlayer);
    }

    /// <summary>Verifies SubmitAsync EmptyMatchId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_EmptyMatchId_ReturnsNotFound()
    {
        var match = AddEndedMatch();
        var request = Request(match, Organiser.Id, false, (stranger, true));
        request.MatchId = Guid.Empty;

        ResponseAssert.HasStatus(await CreateService().SubmitAsync(request), ServiceStatus.NotFound);
    }

    /// <summary>Verifies SubmitAsync AppliesTheSameAccessRulesAsGet behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_AppliesTheSameAccessRulesAsGet()
    {
        var player = TestData.NewUser();
        var service = CreateService();
        var unknown = Request(AddEndedMatch(), Organiser.Id, false, (player, true));
        unknown.MatchId = Guid.NewGuid();

        ResponseAssert.HasStatus(await service.SubmitAsync(unknown), ServiceStatus.NotFound);
        ResponseAssert.HasStatus(
            await service.SubmitAsync(Request(AddEndedMatch(), stranger.Id, false, (player, true))), ServiceStatus.Forbidden);
        ResponseAssert.IsConflict(
            await service.SubmitAsync(Request(AddEndedMatch(MatchStatus.Cancelled), Organiser.Id, false, (player, true))),
            AttendanceMessages.MatchCancelled);
        ResponseAssert.IsConflict(
            await service.SubmitAsync(Request(AddEndedMatch(MatchStatus.Completed), Organiser.Id, false, (player, true))),
            AttendanceMessages.AlreadyRecorded);
        ResponseAssert.IsConflict(
            await service.SubmitAsync(Request(AddMatch(TestData.Today.AddDays(2)), Organiser.Id, false, (player, true))),
            AttendanceMessages.MatchNotEnded);
        Assert.AreEqual(0, Database.SaveChangesCallCount);
    }

    /// <summary>Verifies SubmitAsync EveryJoinedPlayerMustBeMarked behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_EveryJoinedPlayerMustBeMarked()
    {
        var match = AddEndedMatch();
        var marked = AddParticipants(match, ParticipantStatus.Joined, 1)[0];
        AddParticipants(match, ParticipantStatus.Joined, 1); // not in the request

        var response = await CreateService().SubmitAsync(Request(match, Organiser.Id, false, (marked.User, true)));

        ResponseAssert.IsInvalid(response, AttendanceMessages.MarkEveryPlayer, FormMembers.Players);
        Assert.AreEqual(MatchStatus.Open, match.Status);
        Assert.AreEqual(0, Database.SaveChangesCallCount);
    }

    // ---------------- SubmitAsync: outcome ----------------

    /// <summary>Verifies SubmitAsync RecordsAttendanceAndCompletesTheMatch behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_RecordsAttendanceAndCompletesTheMatch()
    {
        var match = AddEndedMatch(title: "Derby");
        var came = AddParticipants(match, ParticipantStatus.Joined, 1)[0];
        var missed = AddParticipants(match, ParticipantStatus.Joined, 1)[0];
        var waiting = AddParticipants(match, ParticipantStatus.Waitlisted, 1)[0];

        var response = await CreateService().SubmitAsync(
            Request(match, Organiser.Id, false, (came.User, true), (missed.User, false)));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData);
        Assert.AreEqual(MatchStatus.Completed, match.Status);
        Assert.AreEqual(ParticipantStatus.Attended, came.Status);
        Assert.AreEqual(ParticipantStatus.NoShow, missed.Status);
        Assert.AreEqual(Clock.LocalNow, came.StatusChangedOn);
        Assert.AreEqual(Clock.LocalNow, missed.StatusChangedOn);
        Assert.AreEqual(ParticipantStatus.Waitlisted, waiting.Status, "Waiting players are not part of the attendance.");
        Assert.AreEqual(1, Database.SaveChangesCallCount);
    }

    /// <summary>Verifies SubmitAsync OnlyNoShowsAreNotified behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_OnlyNoShowsAreNotified()
    {
        var match = AddEndedMatch(title: "Derby");
        var came = AddParticipants(match, ParticipantStatus.Joined, 1)[0];
        var missed = AddParticipants(match, ParticipantStatus.Joined, 1)[0];

        await CreateService().SubmitAsync(Request(match, Organiser.Id, false, (came.User, true), (missed.User, false)));

        var notification = Database.Set<Notification>().Items.Single();
        Assert.AreEqual(missed.UserId, notification.UserId);
        Assert.AreEqual(NotificationType.StrikeAdded, notification.Type);
        Assert.AreEqual(string.Format(AttendanceMessages.NoShowNotificationFormat, "Derby"), notification.Message);
        Assert.AreEqual(match.Id, notification.MatchId);
        Assert.AreEqual(Clock.LocalNow, notification.CreatedOn);
        Assert.IsFalse(notification.IsRead);
    }

    /// <summary>Verifies SubmitAsync Administrator CanSubmitForAnyMatch behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_Administrator_CanSubmitForAnyMatch()
    {
        var match = AddEndedMatch();
        var player = AddParticipants(match, ParticipantStatus.Joined, 1)[0];

        var response = await CreateService().SubmitAsync(Request(match, stranger.Id, true, (player.User, true)));

        ResponseAssert.IsSuccess(response);
    }

    /// <summary>Verifies SubmitAsync ExtraEntriesForOtherPeopleAreIgnored AndTheLastEntryOfAPlayerWins behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_ExtraEntriesForOtherPeopleAreIgnored_AndTheLastEntryOfAPlayerWins()
    {
        var match = AddEndedMatch();
        var player = AddParticipants(match, ParticipantStatus.Joined, 1)[0];

        var response = await CreateService().SubmitAsync(Request(
            match, Organiser.Id, false, (player.User, false), (stranger, true), (player.User, true)));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(ParticipantStatus.Attended, player.Status);
        Assert.AreEqual(0, Database.Set<Notification>().Items.Count);
    }

    /// <summary>Verifies SubmitAsync WhenSomeoneElseChangedTheMatch ReturnsAConflictAndSendsNothing behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_WhenSomeoneElseChangedTheMatch_ReturnsAConflictAndSendsNothing()
    {
        var match = AddEndedMatch();
        var player = AddParticipants(match, ParticipantStatus.Joined, 1)[0];
        Database.FailNextSaves(1, () => new DbUpdateConcurrencyException("The row was changed."));

        var response = await CreateService().SubmitAsync(Request(match, Organiser.Id, false, (player.User, false)));

        ResponseAssert.IsConflict(response, AttendanceMessages.ConcurrentChange);
        Assert.AreEqual(0, Database.Set<Notification>().Items.Count);
    }

    // ---------------- statistics of the players ----------------

    private ApplicationUser AddPlayerWithHistory(int attended, int noShow, int lateCancel, int matchesPlayed = 0)
    {
        var user = TestData.NewUser(matchesPlayed: matchesPlayed);
        var history = new List<(ParticipantStatus Status, bool Late)>();
        history.AddRange(Enumerable.Repeat((ParticipantStatus.Attended, false), attended));
        history.AddRange(Enumerable.Repeat((ParticipantStatus.NoShow, false), noShow));
        history.AddRange(Enumerable.Repeat((ParticipantStatus.Cancelled, true), lateCancel));

        foreach (var (status, late) in history)
        {
            var past = AddMatch(TestData.Today.AddDays(-20), status: MatchStatus.Completed);
            TestData.AddParticipant(past, user, status, isLateCancel: late);
            Database.SeedMatch(past);
        }

        Database.Seed(user);
        return user;
    }

    private async Task<ApplicationUser> SubmitAsync(ApplicationUser user, bool attended)
    {
        var match = AddEndedMatch();
        TestData.AddParticipant(match, user, ParticipantStatus.Joined);
        Database.SeedMatch(match);

        var response = await CreateService().SubmitAsync(Request(match, Organiser.Id, false, (user, attended)));
        ResponseAssert.IsSuccess(response);

        return user;
    }

    /// <summary>Verifies SubmitAsync FirstMatch CountsAsPlayedButHasNoScoreYet behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_FirstMatch_CountsAsPlayedButHasNoScoreYet()
    {
        var user = await SubmitAsync(TestData.NewUser(), attended: true);

        Assert.AreEqual(1, user.MatchesPlayed);
        Assert.IsNull(user.ReliabilityScore, "Too few records to calculate a score.");
    }

    /// <summary>Verifies SubmitAsync AddsTheAttendedMatchToTheHistory behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_AddsTheAttendedMatchToTheHistory()
    {
        // History: 4 attended, 1 no-show, 1 late cancellation. This match: attended -> 5 / 7.
        var user = await SubmitAsync(AddPlayerWithHistory(attended: 4, noShow: 1, lateCancel: 1), attended: true);

        Assert.AreEqual(5, user.MatchesPlayed);
        Assert.AreEqual(71, user.ReliabilityScore);
    }

    /// <summary>Verifies SubmitAsync AddsTheNoShowToTheHistory behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_AddsTheNoShowToTheHistory()
    {
        // History: 4 attended, 1 no-show, 1 late cancellation. This match: no-show -> 4 / 7.
        var user = await SubmitAsync(AddPlayerWithHistory(attended: 4, noShow: 1, lateCancel: 1), attended: false);

        Assert.AreEqual(4, user.MatchesPlayed);
        Assert.AreEqual(57, user.ReliabilityScore);
    }

    /// <summary>Verifies SubmitAsync StatisticsAreRecalculatedFromTheHistory NotIncremented behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_StatisticsAreRecalculatedFromTheHistory_NotIncremented()
    {
        var user = await SubmitAsync(AddPlayerWithHistory(attended: 2, noShow: 0, lateCancel: 0, matchesPlayed: 99), attended: true);

        Assert.AreEqual(3, user.MatchesPlayed);
        Assert.AreEqual(100, user.ReliabilityScore);
    }

    /// <summary>Verifies SubmitAsync OnlyUpdatesThePlayersOfTheMatch behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_OnlyUpdatesThePlayersOfTheMatch()
    {
        var bystander = AddPlayerWithHistory(attended: 3, noShow: 0, lateCancel: 0, matchesPlayed: 7);
        var user = await SubmitAsync(TestData.NewUser(), attended: true);

        Assert.AreEqual(1, user.MatchesPlayed);
        Assert.AreEqual(7, bystander.MatchesPlayed);
        Assert.IsNull(bystander.ReliabilityScore);
    }

    // ---------------- ReliabilityScore ----------------

    [TestMethod]
    [DataRow(0, 0, 0, null)]
    [DataRow(1, 1, 0, null)]   // fewer than the minimum number of records
    [DataRow(2, 0, 0, null)]
    [DataRow(3, 0, 0, 100)]
    [DataRow(2, 1, 0, 67)]
    [DataRow(1, 1, 1, 33)]
    [DataRow(0, 3, 0, 0)]
    [DataRow(1, 0, 2, 33)]    // late cancellations count against the score
    [DataRow(5, 1, 1, 71)]
    /// <summary>Verifies ReliabilityScore IsTheShareOfAttendedMatches behavior.</summary>
    [DataRow(5, 3, 0, 62)]    // 62.5 is rounded to the even neighbour (Math.Round)
    public void ReliabilityScore_IsTheShareOfAttendedMatches(int attended, int noShow, int lateCancel, int? expected)
    {
        Assert.AreEqual(expected, AttendanceDataBuilder.ReliabilityScore(attended, noShow, lateCancel));
    }
}
