using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Common.Helpers;
using PlayOn.Services.Data.Attendance.ResponseModels;
using PlayOn.Services.Data.Match.ResponseModels;
using PlayOn.Web.ViewModels.Match;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class MatchDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private MatchDataBuilder CreateBuilder() => new(formatter.Object);

    private static SportOptionResponseModel Sport(int id, string name)
    {
        return new SportOptionResponseModel { Id = Samples.Id(id), Name = name };
    }

    // ---- MatchSearchToRequestData

    [TestMethod]
    public void MatchSearchToRequestData_CopiesEveryFilter()
    {
        var source = new MatchViewModel
        {
            SearchTerm = "five",
            SportId = Samples.Id(3),
            City = "Plovdiv",
            From = "2026-12-24",
            Skill = SkillLevel.Intermediate,
            OnlyWithFreeSpots = true,
            Sort = MatchSort.Cheapest
        };

        var result = CreateBuilder().MatchSearchToRequestData(source);

        Assert.AreEqual("five", result.SearchTerm);
        Assert.AreEqual(Samples.Id(3), result.SportId);
        Assert.AreEqual("Plovdiv", result.City);
        Assert.AreEqual(new DateOnly(2026, 12, 24), result.From);
        Assert.AreEqual(SkillLevel.Intermediate, result.Skill);
        Assert.IsTrue(result.OnlyWithFreeSpots);
        Assert.AreEqual(MatchSort.Cheapest, result.Sort);
    }

    [TestMethod]
    public void MatchSearchToRequestData_DefaultForm_GivesTheDefaultSearch()
    {
        var result = CreateBuilder().MatchSearchToRequestData(new MatchViewModel());

        Assert.IsNull(result.SearchTerm);
        Assert.IsNull(result.SportId);
        Assert.IsNull(result.City);
        Assert.IsNull(result.From);
        Assert.IsNull(result.Skill);
        Assert.IsFalse(result.OnlyWithFreeSpots);
        Assert.AreEqual(MatchSort.Soonest, result.Sort);
    }

    [TestMethod]
    [DataRow((string?)null)]
    [DataRow("")]
    [DataRow("tomorrow-ish")]
    public void MatchSearchToRequestData_MissingOrInvalidDate_GivesNull(string? from)
    {
        var result = CreateBuilder().MatchSearchToRequestData(new MatchViewModel { From = from });

        Assert.IsNull(result.From);
    }

    // ---- ToViewModel (search page)

    [TestMethod]
    public void ToViewModel_Search_FillsPageAndAllThreeOptionLists()
    {
        var options = Samples.MatchOptions(
            [Sport(1, "Football"), Sport(2, "Padel")],
            [Samples.CourtOption(1)],
            [Samples.VenueOption(1), Samples.VenueOption(2)]);
        var response = new MatchResponseModel
        {
            Page = Samples.PageOf(Samples.MatchCard(1), Samples.MatchCard(2), Samples.MatchCard(3)),
            Options = options
        };
        var model = new MatchViewModel { SportId = Samples.Id(2) };

        var result = CreateBuilder().ToViewModel(model, response);

        Assert.AreSame(model, result);
        Assert.AreEqual(3, result.Page!.PageItems.Count);
        Assert.AreEqual(2, result.SportOptions!.Count);
        Assert.AreEqual(1, result.CourtOptions!.Count);
        Assert.AreEqual(2, result.VenueOptions!.Count);
    }

    [TestMethod]
    public void ToViewModel_Search_SelectsTheFilteredSport()
    {
        var options = Samples.MatchOptions([Sport(1, "Football"), Sport(2, "Padel")]);
        var model = new MatchViewModel { SportId = Samples.Id(2) };

        var result = CreateBuilder().ToViewModel(model, Samples.PageOf<MatchCardResponseModel>(), options);

        CollectionAssert.AreEqual(new[] { false, true }, result.SportOptions!.Select(x => x.Selected).ToArray());
    }

    // ---- MatchCardToViewModel

    [TestMethod]
    public void MatchCardToViewModel_MapsEveryField()
    {
        var result = CreateBuilder().MatchCardToViewModel(Samples.MatchCard(9, icon: SportIcon.Volleyball));

        Assert.AreEqual(Samples.Id(9), result.Id);
        Assert.AreEqual(Slug.Create("Saturday Morning Football"), result.Slug);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Volleyball.ToCssClass(), result.SportIcon);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual("SDT[2026-11-07 10:00]", result.StartsAt);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(14, result.Joined);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(3, result.Waitlisted);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual("P[7.5]", result.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
    }

    // ---- MatchDetailsToViewModel

    [TestMethod]
    public void MatchDetailsToViewModel_MapsTheDescriptiveFields()
    {
        var result = CreateBuilder().MatchDetailsToViewModel(Samples.MatchDetails(), "my-slug");

        Assert.AreEqual(Samples.Id(1), result.Id);
        Assert.AreEqual("my-slug", result.Slug);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Casual five-a-side game.", result.Description);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
        Assert.AreEqual("Rain", result.CancelReason);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football.ToCssClass(), result.SportIcon);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual("Main Football Pitch", result.CourtName);
        Assert.AreEqual(Surface.Artificial, result.Surface);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(14, result.Joined);
        Assert.AreEqual(3, result.Waitlisted);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual("Olivia Organiser", result.OrganiserName);
        Assert.AreEqual(95, result.OrganiserReliability);
    }

    [TestMethod]
    public void MatchDetailsToViewModel_MapsThePermissionFlags()
    {
        var result = CreateBuilder().MatchDetailsToViewModel(Samples.MatchDetails(), "s");

        Assert.IsTrue(result.CanManage);
        Assert.IsTrue(result.CanJoin);
        Assert.IsTrue(result.CanLeave);
        Assert.IsTrue(result.CanTakeAttendance);
        Assert.IsTrue(result.CanRate);
        Assert.AreEqual(ParticipantStatus.Waitlisted, result.CurrentUserStatus);
    }

    [TestMethod]
    public void MatchDetailsToViewModel_FormatsStartPriceAndEndTime()
    {
        var result = CreateBuilder().MatchDetailsToViewModel(Samples.MatchDetails(), "s");

        Assert.AreEqual("DT[2026-11-07 10:00]", result.StartsAt);
        Assert.AreEqual("P[7.5]", result.PricePerPlayer);
        Assert.AreEqual("TD[2026-11-07 11:30]", result.EndsAt);
    }

    [TestMethod]
    public void MatchDetailsToViewModel_EndTimeIsStartPlusTheDuration()
    {
        var result = CreateBuilder().MatchDetailsToViewModel(Samples.MatchDetails(durationMinutes: 45), "s");

        Assert.AreEqual("TD[2026-11-07 10:45]", result.EndsAt);
    }

    [TestMethod]
    public void MatchDetailsToViewModel_MatchPastMidnight_EndsOnTheNextDay()
    {
        var source = Samples.MatchDetails(new TimeOnly(23, 0), 90);

        var result = CreateBuilder().MatchDetailsToViewModel(source, "s");

        Assert.AreEqual("TD[2026-11-08 00:30]", result.EndsAt);
    }

    [TestMethod]
    public void MatchDetailsToViewModel_MapsParticipantsInOrder()
    {
        var source = Samples.MatchDetails(null, 90, Samples.Participant(1, true), Samples.Participant(2));

        var result = CreateBuilder().MatchDetailsToViewModel(source, "s");

        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2) },
            result.Participants.Select(x => x.UserId).ToArray());
    }

    [TestMethod]
    public void MatchParticipantToViewModel_MapsEveryField()
    {
        var result = CreateBuilder().MatchParticipantToViewModel(Samples.Participant(4, true));

        Assert.AreEqual(Samples.Id(4), result.UserId);
        Assert.AreEqual("Player 4", result.DisplayName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ParticipantStatus.Joined, result.Status);
        Assert.IsTrue(result.IsOrganiser);
        Assert.AreEqual(88, result.Reliability);
    }

    // ---- Edit

    [TestMethod]
    public void MatchEditToViewModel_MapsTheEditableFieldsAndTheRowVersion()
    {
        var rowVersion = new byte[] { 9, 8, 7 };

        var result = CreateBuilder().MatchEditToViewModel(Samples.MatchEdit(rowVersion));

        Assert.AreEqual(Samples.Id(1), result.MatchId);
        CollectionAssert.AreEqual(rowVersion, result.RowVersion);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Casual five-a-side game.", result.Description);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
    }

    [TestMethod]
    public void MatchEditToViewModel_AlsoFillsTheReadOnlyDisplayData()
    {
        var result = CreateBuilder().MatchEditToViewModel(Samples.MatchEdit());

        Assert.IsNotNull(result.EditDisplayData);
        Assert.AreEqual("Football", result.EditDisplayData.SportName);
        Assert.AreEqual(SportIcon.Football.ToCssClass(), result.EditDisplayData.SportIcon);
        Assert.AreEqual("Main Football Pitch", result.EditDisplayData.CourtName);
        Assert.AreEqual(22, result.EditDisplayData.CourtCapacity);
        Assert.AreEqual("Central Sports Park", result.EditDisplayData.VenueName);
        Assert.AreEqual("Sofia", result.EditDisplayData.City);
        Assert.AreEqual("DT[2026-11-07 10:00]", result.EditDisplayData.StartsAt);
        Assert.AreEqual(5, result.EditDisplayData.JoinedCount);
    }

    [TestMethod]
    public void MatchEditApplyDisplayData_KeepsTheUserInputAndReplacesOnlyTheDisplayData()
    {
        var target = new MatchEditViewModel { Title = "Typed by the user", MaxPlayers = 12 };

        var result = CreateBuilder().MatchEditApplyDisplayData(target, Samples.MatchEdit());

        Assert.AreSame(target, result);
        Assert.AreEqual("Typed by the user", result.Title);
        Assert.AreEqual(12, result.MaxPlayers);
        Assert.AreEqual("Football", result.EditDisplayData!.SportName);
    }

    [TestMethod]
    public void MatchEditApplyDisplayData_DisplayDataOverload_GivesTheSameResultAsTheEditOverload()
    {
        var builder = CreateBuilder();

        var viaEdit = builder.MatchEditApplyDisplayData(new MatchEditViewModel(), Samples.MatchEdit());
        var viaDisplay = builder.MatchEditApplyDisplayData(new MatchEditViewModel(), Samples.MatchEditDisplay());

        Assert.AreEqual(viaEdit.EditDisplayData!.StartsAt, viaDisplay.EditDisplayData!.StartsAt);
        Assert.AreEqual(viaEdit.EditDisplayData.VenueName, viaDisplay.EditDisplayData.VenueName);
        Assert.AreEqual(viaEdit.EditDisplayData.JoinedCount, viaDisplay.EditDisplayData.JoinedCount);
    }

    [TestMethod]
    public void MatchEditToRequestData_CopiesTheFormAndTheCaller()
    {
        var form = new MatchEditViewModel
        {
            RowVersion = [4, 5],
            Title = "New title",
            Description = "New description",
            DurationMinutes = 120,
            MinPlayers = 8,
            MaxPlayers = 16,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Intermediate,
            PricePerPlayer = 12.5m
        };

        var result = CreateBuilder().MatchEditToRequestData(Samples.Id(1), Samples.Id(2), true, form);

        Assert.AreEqual(Samples.Id(1), result.MatchId);
        Assert.AreEqual(Samples.Id(2), result.UserId);
        Assert.IsTrue(result.UserIsAdmin);
        CollectionAssert.AreEqual(new byte[] { 4, 5 }, result.RowVersion);
        Assert.AreEqual("New title", result.Title);
        Assert.AreEqual("New description", result.Description);
        Assert.AreEqual(120, result.DurationMinutes);
        Assert.AreEqual(8, result.MinPlayers);
        Assert.AreEqual(16, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(SkillLevel.Intermediate, result.MaxSkill);
        Assert.AreEqual(12.5m, result.PricePerPlayer);
    }

    // ---- Option mappers

    [TestMethod]
    public void SportOptionToSelectListItem_MapsAndMarksTheSelectedSport()
    {
        var builder = CreateBuilder();

        var selected = builder.SportOptionToSelectListItem(Sport(1, "Padel"), Samples.Id(1));
        var other = builder.SportOptionToSelectListItem(Sport(1, "Padel"), Samples.Id(2));
        var none = builder.SportOptionToSelectListItem(Sport(1, "Padel"), null);

        Assert.AreEqual("Padel", selected.Text);
        Assert.AreEqual(Samples.Id(1).ToString(), selected.Value);
        Assert.IsTrue(selected.Selected);
        Assert.IsFalse(other.Selected);
        Assert.IsFalse(none.Selected);
    }

    [TestMethod]
    public void CourtOptionToViewModel_MapsFieldsAndShowsTheSurfaceAsText()
    {
        var sportIds = new[] { Samples.Id(1), Samples.Id(2) };

        var result = CreateBuilder().CourtOptionToViewModel(Samples.CourtOption(5, sportIds));

        Assert.AreEqual(Samples.Id(5), result.CourtId);
        Assert.AreEqual("Padel Court 1", result.Name);
        Assert.AreEqual("Concrete", result.Surface);
        Assert.AreEqual(4, result.Capacity);
        CollectionAssert.AreEqual(sportIds, result.SportIds.ToArray());
    }

    [TestMethod]
    public void VenueOptionToViewModel_BuildsTheLabelFromDateTimeNameAndCity()
    {
        var result = CreateBuilder().VenueOptionToViewModel(Samples.VenueOption(7));

        Assert.AreEqual(Samples.Id(7), result.Id);
        Assert.AreEqual("SD[2026-11-07], T[10:00] - Central Sports Park, Sofia", result.Label);
        Assert.AreEqual("D[2026-11-07]", result.Date);
    }

    [TestMethod]
    [DataRow(0, 0, 0, 1, 0, 60)]
    [DataRow(9, 30, 570, 22, 15, 1335)]
    [DataRow(23, 59, 1439, 23, 59, 1439)]
    public void VenueOptionToViewModel_StartAndCloseAreMinutesSinceMidnight(
        int startHour, int startMinute, int expectedStart,
        int closeHour, int closeMinute, int expectedClose)
    {
        var source = Samples.VenueOption(
            1,
            new TimeOnly(startHour, startMinute),
            new TimeOnly(closeHour, closeMinute));

        var result = CreateBuilder().VenueOptionToViewModel(source);

        Assert.AreEqual(expectedStart, result.StartMinutes);
        Assert.AreEqual(expectedClose, result.CloseMinutes);
    }

    // ---- Cancel

    [TestMethod]
    public void MatchCancelToViewModel_UsesTheMatchIdAndFillsTheDisplayData()
    {
        var result = CreateBuilder().MatchCancelToViewModel(Samples.Id(6), Samples.MatchCancel());

        Assert.AreEqual(Samples.Id(6), result.MatchId);
        Assert.AreEqual("Friday Night Basketball", result.Title);
        Assert.AreEqual("Harbour Courts", result.VenueName);
        Assert.AreEqual("DT[2026-11-07 20:00]", result.StartsAt);
        Assert.AreEqual(6, result.JoinedCount);
        Assert.AreEqual(string.Empty, result.Reason);
    }

    [TestMethod]
    public void MatchCancelApplyDisplayData_KeepsTheTypedReason()
    {
        var target = new MatchCancelViewModel { MatchId = Samples.Id(6), Reason = "Pitch is flooded" };

        var result = CreateBuilder().MatchCancelApplyDisplayData(target, Samples.MatchCancel());

        Assert.AreSame(target, result);
        Assert.AreEqual("Pitch is flooded", result.Reason);
        Assert.AreEqual("Friday Night Basketball", result.Title);
    }

    [TestMethod]
    public void MatchCancelToRequestData_CopiesTheCallerAndTheReason()
    {
        var form = new MatchCancelViewModel { Reason = "Not enough players" };

        var result = CreateBuilder().MatchCancelToRequestData(Samples.Id(1), Samples.Id(2), true, form);

        Assert.AreEqual(Samples.Id(1), result.MatchId);
        Assert.AreEqual(Samples.Id(2), result.UserId);
        Assert.IsTrue(result.UserIsAdmin);
        Assert.AreEqual("Not enough players", result.Reason);
    }

    // ---- Attendance

    [TestMethod]
    public void AttendancePlayerToViewModel_MapsThePlayerAndPreselectsAttended()
    {
        var result = CreateBuilder().AttendancePlayerToViewModel(Samples.AttendancePlayer(3, "Sam", "Varna"));

        Assert.AreEqual(Samples.Id(3), result.UserId);
        Assert.AreEqual("Sam", result.DisplayName);
        Assert.AreEqual("Varna", result.City);
        Assert.IsTrue(result.Attended);
    }

    [TestMethod]
    public void AttendanceToViewModel_MapsMatchPlayersAndDisplayData()
    {
        var source = Samples.Attendance(Samples.AttendancePlayer(1), Samples.AttendancePlayer(2));

        var result = CreateBuilder().AttendanceToViewModel(source);

        Assert.AreEqual(Samples.Id(1), result.MatchId);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("DT[2026-11-07 10:00]", result.StartsAt);
        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2) },
            result.Players.Select(x => x.UserId).ToArray());
        Assert.IsTrue(result.Players.All(x => x.Attended));
    }

    [TestMethod]
    public void AttendanceApplyDisplayData_KeepsTheSubmittedAttendedFlags()
    {
        var target = new MatchAttendanceViewModel
        {
            Players =
            [
                new MatchAttendanceInputModel { UserId = Samples.Id(1), DisplayName = "x", City = "x", Attended = false },
                new MatchAttendanceInputModel { UserId = Samples.Id(2), DisplayName = "x", City = "x", Attended = true }
            ]
        };
        var source = Samples.Attendance(
            Samples.AttendancePlayer(1, "Ann", "Ruse"),
            Samples.AttendancePlayer(2, "Bob", "Pleven"));

        var result = CreateBuilder().AttendanceApplyDisplayData(target, source);

        CollectionAssert.AreEqual(new[] { false, true }, result.Players.Select(x => x.Attended).ToArray());
        CollectionAssert.AreEqual(new[] { "Ann", "Bob" }, result.Players.Select(x => x.DisplayName).ToArray());
        CollectionAssert.AreEqual(new[] { "Ruse", "Pleven" }, result.Players.Select(x => x.City).ToArray());
        Assert.AreEqual("Central Sports Park", result.VenueName);
    }

    [TestMethod]
    public void AttendanceApplyDisplayData_PlayerMissingFromTheSource_IsLeftUnchanged()
    {
        var target = new MatchAttendanceViewModel
        {
            Players = [new MatchAttendanceInputModel { UserId = Samples.Id(99), DisplayName = "Ghost", City = "Nowhere" }]
        };

        var result = CreateBuilder().AttendanceApplyDisplayData(target, Samples.Attendance(Samples.AttendancePlayer(1)));

        Assert.AreEqual("Ghost", result.Players[0].DisplayName);
        Assert.AreEqual("Nowhere", result.Players[0].City);
    }

    [TestMethod]
    public void AttendanceToRequestData_MapsTheCallerAndOneEntryPerPlayer()
    {
        var form = new MatchAttendanceViewModel
        {
            Players =
            [
                new MatchAttendanceInputModel { UserId = Samples.Id(1), DisplayName = "a", City = "a", Attended = true },
                new MatchAttendanceInputModel { UserId = Samples.Id(2), DisplayName = "b", City = "b", Attended = false }
            ]
        };

        var result = CreateBuilder().AttendanceToRequestData(Samples.Id(7), Samples.Id(8), true, form);

        Assert.AreEqual(Samples.Id(7), result.MatchId);
        Assert.AreEqual(Samples.Id(8), result.ActorId);
        Assert.IsTrue(result.ActorIsAdmin);
        Assert.AreEqual(2, result.Entries.Count);
        Assert.AreEqual(Samples.Id(1), result.Entries[0].UserId);
        Assert.IsTrue(result.Entries[0].Attended);
        Assert.AreEqual(Samples.Id(2), result.Entries[1].UserId);
        Assert.IsFalse(result.Entries[1].Attended);
    }

    // ---- Create

    [TestMethod]
    public void ToViewModel_Options_FillsAllThreeOptionListsOfTheCreateForm()
    {
        var options = Samples.MatchOptions(
            [Sport(1, "Football")],
            [Samples.CourtOption(1), Samples.CourtOption(2)],
            [Samples.VenueOption(1)]);

        var result = CreateBuilder().ToViewModel(options);

        Assert.AreEqual(1, result.SportOptions.Count);
        Assert.AreEqual(2, result.CourtOptions.Count);
        Assert.AreEqual(1, result.VenueOptions.Count);
        Assert.IsFalse(result.SportOptions.Any(x => x.Selected));
    }

    [TestMethod]
    public void EmbedOptionsToViewModel_KeepsTheUserInputAndMarksTheChosenSport()
    {
        var target = new MatchCreateInputModel { Title = "Typed title", SportId = Samples.Id(2) };
        var options = Samples.MatchOptions([Sport(1, "Football"), Sport(2, "Padel")]);

        var result = CreateBuilder().EmbedOptionsToViewModel(target, options);

        Assert.AreSame(target, result);
        Assert.AreEqual("Typed title", result.Title);
        CollectionAssert.AreEqual(new[] { false, true }, result.SportOptions.Select(x => x.Selected).ToArray());
    }

    [TestMethod]
    public void MatchCreateInputToRequestData_CopiesEveryFieldAndTheOrganiser()
    {
        var source = new MatchCreateInputModel
        {
            SportId = Samples.Id(1),
            CourtId = Samples.Id(2),
            VenueId = Samples.Id(3),
            Title = "New match",
            Description = "Bring water",
            DurationMinutes = 75,
            MinPlayers = 6,
            MaxPlayers = 10,
            MinSkill = SkillLevel.Intermediate,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 4m
        };

        var result = CreateBuilder().MatchCreateInputToRequestData(Samples.Id(9), source);

        Assert.AreEqual(Samples.Id(9), result.OrganiserId);
        Assert.AreEqual(Samples.Id(1), result.SportId);
        Assert.AreEqual(Samples.Id(2), result.CourtId);
        Assert.AreEqual(Samples.Id(3), result.VenueId);
        Assert.AreEqual("New match", result.Title);
        Assert.AreEqual("Bring water", result.Description);
        Assert.AreEqual(75, result.DurationMinutes);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(10, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(4m, result.PricePerPlayer);
    }
}
