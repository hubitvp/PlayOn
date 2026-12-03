using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Match;
using PlayOn.Services.Data.Match.RequestData;
using PlayOn.Services.Data.Match.ResponseModels;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;


/// <summary>Contains tests for MatchDataBuilderTests.</summary>
[TestClass]
public class MatchDataBuilderTests
{
    private static readonly Guid OrganiserId = ModelFactory.Id(100);

    private static DetailsRow CreateDetailsRow(
        MatchStatus status = MatchStatus.Open,
        params (int UserNumber, ParticipantStatus Status)[] participants)
    {
        var row = new DetailsRow
        {
            Id = ModelFactory.Id(1),
            Title = "Saturday Morning Football",
            Description = "Casual five-a-side game.",
            Status = status,
            CancelReason = null,
            DurationMinutes = 90,
            MinPlayers = 6,
            MaxPlayers = 22,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 7.5m,
            OrganiserId = OrganiserId,
            OrganiserName = "Olivia Organiser",
            OrganiserReliability = 95,
            SportName = "Football",
            SportIcon = SportIcon.Football,
            CourtName = "Main Football Pitch",
            Surface = Surface.Artificial,
            CourtCapacity = 22,
            VenueName = "Central Sports Park",
            Address = "1 Main Street",
            City = "Sofia",
            Date = ModelFactory.SampleDate,
            StartsAt = ModelFactory.SampleStart,
            ClosesAt = ModelFactory.SampleClosesAt
        };

        foreach (var participant in participants)
        {
            row.Participants.Add(new ParticipantRow
            {
                UserId = ModelFactory.Id(participant.UserNumber),
                DisplayName = "Player " + participant.UserNumber,
                City = "Sofia",
                Status = participant.Status,
                Reliability = 80 + participant.UserNumber
            });
        }

        return row;
    }

    private static EditRow CreateEditRow()
    {
        return new EditRow
        {
            Id = ModelFactory.Id(1),
            OrganiserId = OrganiserId,
            IsDeleted = false,
            Status = MatchStatus.Open,
            Title = "Saturday Morning Football",
            Description = "Casual five-a-side game.",
            DurationMinutes = 90,
            MinPlayers = 6,
            MaxPlayers = 22,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 7.5m,
            RowVersion = new byte[] { 9, 8, 7 },
            EditRowDisplayData = new EditRowDisplayData
            {
                SportName = "Football",
                SportIcon = SportIcon.Football,
                CourtId = ModelFactory.Id(1),
                CourtName = "Main Football Pitch",
                CourtCapacity = 22,
                VenueName = "Central Sports Park",
                City = "Sofia",
                Date = ModelFactory.SampleDate,
                StartsAt = ModelFactory.SampleStart,
                ClosesAt = ModelFactory.SampleClosesAt,
                JoinedCount = 5
            }
        };
    }

    private static MatchCreateRequestData CreateCreateRequest()
    {
        return new MatchCreateRequestData
        {
            OrganiserId = ModelFactory.Id(100),
            SportId = ModelFactory.Id(2),
            CourtId = ModelFactory.Id(3),
            VenueId = ModelFactory.Id(4),
            Title = "  Thursday 5-a-side  ",
            Description = "Bring both shirts.",
            DurationMinutes = 60,
            MinPlayers = 8,
            MaxPlayers = 10,
            MinSkill = SkillLevel.Intermediate,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 6.25m
        };
    }

    // ---- MatchDetailsRowProjection

    /// <summary>Verifies Match Details Row Projection Maps Match Organiser Sport Court And Venue Fields.</summary>
    [TestMethod]
    public void MatchDetailsRowProjection_MapsMatchOrganiserSportCourtAndVenueFields()
    {
        var organiser = ModelFactory.CreateUser(100, "Olivia Organiser", "Plovdiv", reliability: 95);
        var match = ModelFactory.CreateMatch(3, MatchStatus.Confirmed, organiser);
        match.CancelReason = "none";

        var result = MatchDataBuilder.MatchDetailsRowProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Casual five-a-side game.", result.Description);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
        Assert.AreEqual("none", result.CancelReason);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
        Assert.AreEqual(organiser.Id, result.OrganiserId);
        Assert.AreEqual("Olivia Organiser", result.OrganiserName);
        Assert.AreEqual(95, result.OrganiserReliability);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Main Football Pitch", result.CourtName);
        Assert.AreEqual(Surface.Artificial, result.Surface);
        Assert.AreEqual(22, result.CourtCapacity);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
    }

    /// <summary>Verifies Match Details Row Projection Leaves Out Cancelled Participants.</summary>
    [TestMethod]
    public void MatchDetailsRowProjection_LeavesOutCancelledParticipants()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 2, ParticipantStatus.Cancelled);
        ModelFactory.AddParticipant(match, 3, ParticipantStatus.Waitlisted);

        var result = MatchDataBuilder.MatchDetailsRowProjection().Compile()(match);

        Assert.AreEqual(2, result.Participants.Count);
        Assert.IsFalse(result.Participants.Any(x => x.Status == ParticipantStatus.Cancelled));
    }

    /// <summary>Verifies Match Details Row Projection Orders Participants By Join Time Then By User Id.</summary>
    [TestMethod]
    public void MatchDetailsRowProjection_OrdersParticipantsByJoinTimeThenByUserId()
    {
        var match = ModelFactory.CreateMatch();
        var early = new DateTime(2026, 11, 1, 8, 0, 0);
        var late = new DateTime(2026, 11, 1, 9, 0, 0);
        ModelFactory.AddParticipant(match, 5, ParticipantStatus.Joined, late);
        ModelFactory.AddParticipant(match, 4, ParticipantStatus.Joined, late);
        ModelFactory.AddParticipant(match, 6, ParticipantStatus.Joined, early);

        var result = MatchDataBuilder.MatchDetailsRowProjection().Compile()(match);

        var ids = result.Participants.Select(x => x.UserId).ToList();
        CollectionAssert.AreEqual(
            new List<Guid> { ModelFactory.Id(6), ModelFactory.Id(4), ModelFactory.Id(5) },
            ids);
    }

    /// <summary>Verifies Match Details Row Projection Maps The Participant Fields.</summary>
    [TestMethod]
    public void MatchDetailsRowProjection_MapsTheParticipantFields()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 7, ParticipantStatus.Waitlisted, displayName: "Morgan Kim", city: "Varna", reliability: 85);

        var result = MatchDataBuilder.MatchDetailsRowProjection().Compile()(match);

        var participant = result.Participants.Single();
        Assert.AreEqual(ModelFactory.Id(7), participant.UserId);
        Assert.AreEqual("Morgan Kim", participant.DisplayName);
        Assert.AreEqual("Varna", participant.City);
        Assert.AreEqual(ParticipantStatus.Waitlisted, participant.Status);
        Assert.AreEqual(85, participant.Reliability);
    }

    /// <summary>Verifies Match Details Row Projection No Participants Gives An Empty List.</summary>
    [TestMethod]
    public void MatchDetailsRowProjection_NoParticipants_GivesAnEmptyList()
    {
        var match = ModelFactory.CreateMatch();

        var result = MatchDataBuilder.MatchDetailsRowProjection().Compile()(match);

        Assert.AreEqual(0, result.Participants.Count);
    }

    // ---- MatchCardProjection

    /// <summary>Verifies Match Card Projection Maps Match Sport And Venue Fields.</summary>
    [TestMethod]
    public void MatchCardProjection_MapsMatchSportAndVenueFields()
    {
        var match = ModelFactory.CreateMatch(2, MatchStatus.Confirmed);

        var result = MatchDataBuilder.MatchCardProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
    }

    /// <summary>Verifies Match Card Projection Counts Joined And Waitlisted Separately.</summary>
    [TestMethod]
    public void MatchCardProjection_CountsJoinedAndWaitlistedSeparately()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 2, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 3, ParticipantStatus.Waitlisted);
        ModelFactory.AddParticipant(match, 4, ParticipantStatus.Cancelled);
        ModelFactory.AddParticipant(match, 5, ParticipantStatus.Attended);

        var result = MatchDataBuilder.MatchCardProjection().Compile()(match);

        Assert.AreEqual(2, result.Joined);
        Assert.AreEqual(1, result.Waitlisted);
    }

    // ---- MatchDetailsRowToResponseModel

    /// <summary>Verifies Match Details Row To Response Model Maps The Match Fields.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_MapsTheMatchFields()
    {
        var row = CreateDetailsRow();
        row.CancelReason = "Venue maintenance";

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, null, false, true, false);

        Assert.AreEqual(row.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Casual five-a-side game.", result.Description);
        Assert.AreEqual(MatchStatus.Open, result.Status);
        Assert.AreEqual("Venue maintenance", result.CancelReason);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
        Assert.AreEqual("Olivia Organiser", result.OrganiserName);
        Assert.AreEqual(95, result.OrganiserReliability);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Main Football Pitch", result.CourtName);
        Assert.AreEqual(Surface.Artificial, result.Surface);
        Assert.AreEqual(22, result.CourtCapacity);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
    }

    /// <summary>Verifies Match Details Row To Response Model Joined Count Includes Joined Attended And No Show.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_JoinedCountIncludesJoinedAttendedAndNoShow()
    {
        var row = CreateDetailsRow(
            MatchStatus.Completed,
            (1, ParticipantStatus.Joined),
            (2, ParticipantStatus.Attended),
            (3, ParticipantStatus.NoShow),
            (4, ParticipantStatus.Waitlisted),
            (5, ParticipantStatus.Waitlisted),
            (6, ParticipantStatus.Cancelled));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, null, false, false, true);

        Assert.AreEqual(3, result.Joined);
        Assert.AreEqual(2, result.Waitlisted);
    }

    /// <summary>Verifies Match Details Row To Response Model Maps Participants And Marks The Organiser.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_MapsParticipantsAndMarksTheOrganiser()
    {
        var row = CreateDetailsRow(MatchStatus.Open, (1, ParticipantStatus.Joined));
        row.Participants.Add(new ParticipantRow
        {
            UserId = OrganiserId,
            DisplayName = "Olivia Organiser",
            City = "Plovdiv",
            Status = ParticipantStatus.Joined,
            Reliability = 95
        });

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, null, false, true, false);

        Assert.AreEqual(2, result.Participants.Count);
        var regular = result.Participants.Single(x => x.UserId == ModelFactory.Id(1));
        var organiser = result.Participants.Single(x => x.UserId == OrganiserId);
        Assert.IsFalse(regular.IsOrganiser);
        Assert.IsTrue(organiser.IsOrganiser);
        Assert.AreEqual("Player 1", regular.DisplayName);
        Assert.AreEqual("Sofia", regular.City);
        Assert.AreEqual(ParticipantStatus.Joined, regular.Status);
        Assert.AreEqual(81, regular.Reliability);
    }

    /// <summary>Verifies Match Details Row To Response Model Visitor Cannot Join Leave Or See Their Status.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_Visitor_CannotJoinLeaveOrSeeTheirStatus()
    {
        var row = CreateDetailsRow(MatchStatus.Open, (1, ParticipantStatus.Joined));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, null, false, true, false);

        Assert.IsNull(result.CurrentUserStatus);
        Assert.IsFalse(result.CanJoin);
        Assert.IsFalse(result.CanLeave);
        Assert.IsFalse(result.CanRate);
    }

    /// <summary>Verifies Match Details Row To Response Model Player Who Has Not Joined Can Join While Open For Changes.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_PlayerWhoHasNotJoined_CanJoinWhileOpenForChanges()
    {
        var row = CreateDetailsRow(MatchStatus.Open, (1, ParticipantStatus.Joined));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(50), false, true, false);

        Assert.IsNull(result.CurrentUserStatus);
        Assert.IsTrue(result.CanJoin);
        Assert.IsFalse(result.CanLeave);
    }

    /// <summary>Verifies Match Details Row To Response Model Player Who Has Not Joined Cannot Join When Closed For Changes.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_PlayerWhoHasNotJoined_CannotJoinWhenClosedForChanges()
    {
        var row = CreateDetailsRow(MatchStatus.Open);

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(50), false, false, false);

        Assert.IsFalse(result.CanJoin);
        Assert.IsFalse(result.CanLeave);
    }

    /// <summary>Verifies Match Details Row To Response Model Active Player Can Leave But Not Join.</summary>
    [TestMethod]
    [DataRow(ParticipantStatus.Joined)]
    [DataRow(ParticipantStatus.Waitlisted)]
    public void MatchDetailsRowToResponseModel_ActivePlayer_CanLeaveButNotJoin(ParticipantStatus status)
    {
        var row = CreateDetailsRow(MatchStatus.Open, (1, status));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(1), false, true, false);

        Assert.AreEqual(status, result.CurrentUserStatus);
        Assert.IsTrue(result.CanLeave);
        Assert.IsFalse(result.CanJoin);
    }

    /// <summary>Verifies Match Details Row To Response Model Active Player Cannot Leave When Closed For Changes.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_ActivePlayer_CannotLeaveWhenClosedForChanges()
    {
        var row = CreateDetailsRow(MatchStatus.Open, (1, ParticipantStatus.Joined));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(1), false, false, false);

        Assert.IsFalse(result.CanLeave);
    }

    /// <summary>Verifies Match Details Row To Response Model Organiser Cannot Leave Their Own Match.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_Organiser_CannotLeaveTheirOwnMatch()
    {
        var row = CreateDetailsRow(MatchStatus.Open);
        row.Participants.Add(new ParticipantRow
        {
            UserId = OrganiserId,
            DisplayName = "Olivia Organiser",
            City = "Plovdiv",
            Status = ParticipantStatus.Joined
        });

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, OrganiserId, true, true, false);

        Assert.AreEqual(ParticipantStatus.Joined, result.CurrentUserStatus);
        Assert.IsFalse(result.CanLeave);
    }

    /// <summary>Verifies Match Details Row To Response Model Player With AFinal Status Can Neither Join Nor Leave.</summary>
    [TestMethod]
    [DataRow(ParticipantStatus.Cancelled)]
    [DataRow(ParticipantStatus.Attended)]
    [DataRow(ParticipantStatus.NoShow)]
    public void MatchDetailsRowToResponseModel_PlayerWithAFinalStatus_CanNeitherJoinNorLeave(ParticipantStatus status)
    {
        var row = CreateDetailsRow(MatchStatus.Open, (1, status));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(1), false, true, false);

        Assert.AreEqual(status, result.CurrentUserStatus);
        Assert.IsFalse(result.CanJoin);
        Assert.IsFalse(result.CanLeave);
    }

    /// <summary>Verifies Match Details Row To Response Model Can Manage Needs AManager And AMatch Open For Changes.</summary>
    [TestMethod]
    [DataRow(true, true, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(false, false, false)]
    public void MatchDetailsRowToResponseModel_CanManage_NeedsAManagerAndAMatchOpenForChanges(
        bool isManager,
        bool isOpenForChanges,
        bool expected)
    {
        var row = CreateDetailsRow();

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(50), isManager, isOpenForChanges, false);

        Assert.AreEqual(expected, result.CanManage);
    }

    /// <summary>Verifies Match Details Row To Response Model Can Take Attendance Needs AManager An Ended And Active Match.</summary>
    [TestMethod]
    [DataRow(MatchStatus.Open, true, true, true)]
    [DataRow(MatchStatus.Confirmed, true, true, true)]
    [DataRow(MatchStatus.Completed, true, true, false)]
    [DataRow(MatchStatus.Cancelled, true, true, false)]
    [DataRow(MatchStatus.Open, false, true, false)]
    [DataRow(MatchStatus.Open, true, false, false)]
    [DataRow(MatchStatus.Confirmed, false, false, false)]
    public void MatchDetailsRowToResponseModel_CanTakeAttendance_NeedsAManagerAnEndedAndActiveMatch(
        MatchStatus status,
        bool isManager,
        bool hasEnded,
        bool expected)
    {
        var row = CreateDetailsRow(status);

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(50), isManager, false, hasEnded);

        Assert.AreEqual(expected, result.CanTakeAttendance);
    }

    /// <summary>Verifies Match Details Row To Response Model Can Rate Only For Attended Players Of ACompleted Match.</summary>
    [TestMethod]
    [DataRow(MatchStatus.Completed, ParticipantStatus.Attended, true)]
    [DataRow(MatchStatus.Completed, ParticipantStatus.NoShow, false)]
    [DataRow(MatchStatus.Completed, ParticipantStatus.Joined, false)]
    [DataRow(MatchStatus.Open, ParticipantStatus.Attended, false)]
    [DataRow(MatchStatus.Cancelled, ParticipantStatus.Attended, false)]
    public void MatchDetailsRowToResponseModel_CanRate_OnlyForAttendedPlayersOfACompletedMatch(
        MatchStatus status,
        ParticipantStatus participantStatus,
        bool expected)
    {
        var row = CreateDetailsRow(status, (1, participantStatus));

        var result = MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(1), false, false, true);

        Assert.AreEqual(expected, result.CanRate);
    }

    /// <summary>Verifies Match Details Row To Response Model User Listed Twice Throws.</summary>
    [TestMethod]
    public void MatchDetailsRowToResponseModel_UserListedTwice_Throws()
    {
        var row = CreateDetailsRow(
            MatchStatus.Open,
            (1, ParticipantStatus.Joined),
            (1, ParticipantStatus.Waitlisted));

        AssertEx.Throws<InvalidOperationException>(() =>
            MatchDataBuilder.MatchDetailsRowToResponseModel(row, ModelFactory.Id(1), false, true, false));
    }

    // ---- Edit display data and edit row

    /// <summary>Verifies Match Edit Display Data Projection Maps Fields And Counts Only Joined Players.</summary>
    [TestMethod]
    public void MatchEditDisplayDataProjection_MapsFieldsAndCountsOnlyJoinedPlayers()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 2, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 3, ParticipantStatus.Waitlisted);
        ModelFactory.AddParticipant(match, 4, ParticipantStatus.Cancelled);

        var result = MatchDataBuilder.MatchEditDisplayDataProjection().Compile()(match);

        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Main Football Pitch", result.CourtName);
        Assert.AreEqual(22, result.CourtCapacity);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.AreEqual(2, result.JoinedCount);
    }

    /// <summary>Verifies Match Edit Row Projection Maps Match Fields And The Row Version.</summary>
    [TestMethod]
    public void MatchEditRowProjection_MapsMatchFieldsAndTheRowVersion()
    {
        var match = ModelFactory.CreateMatch(4, MatchStatus.Confirmed);
        match.IsDeleted = true;

        var result = MatchDataBuilder.MatchEditRowProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual(match.OrganiserId, result.OrganiserId);
        Assert.IsTrue(result.IsDeleted);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Casual five-a-side game.", result.Description);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
        Assert.AreSame(match.RowVersion, result.RowVersion);
    }

    /// <summary>Verifies Match Edit Row Projection Maps The Nested Display Data.</summary>
    [TestMethod]
    public void MatchEditRowProjection_MapsTheNestedDisplayData()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 2, ParticipantStatus.Waitlisted);

        var result = MatchDataBuilder.MatchEditRowProjection().Compile()(match);

        var display = result.EditRowDisplayData;
        Assert.AreEqual("Football", display.SportName);
        Assert.AreEqual(SportIcon.Football, display.SportIcon);
        Assert.AreEqual(match.Event!.CourtId, display.CourtId);
        Assert.AreEqual("Main Football Pitch", display.CourtName);
        Assert.AreEqual(22, display.CourtCapacity);
        Assert.AreEqual("Central Sports Park", display.VenueName);
        Assert.AreEqual("Sofia", display.City);
        Assert.AreEqual(ModelFactory.SampleDate, display.Date);
        Assert.AreEqual(ModelFactory.SampleStart, display.StartsAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, display.ClosesAt);
        Assert.AreEqual(1, display.JoinedCount);
    }

    /// <summary>Verifies Match Edit Row To Display Data Response Model Maps The Nested Display Data.</summary>
    [TestMethod]
    public void MatchEditRowToDisplayDataResponseModel_MapsTheNestedDisplayData()
    {
        var row = CreateEditRow();

        var result = MatchDataBuilder.MatchEditRowToDisplayDataResponseModel(row);

        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Main Football Pitch", result.CourtName);
        Assert.AreEqual(22, result.CourtCapacity);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.AreEqual(5, result.JoinedCount);
    }

    /// <summary>Verifies Match Edit Row To Response Model Maps Editable Fields Row Version And Display Data.</summary>
    [TestMethod]
    public void MatchEditRowToResponseModel_MapsEditableFieldsRowVersionAndDisplayData()
    {
        var row = CreateEditRow();

        var result = MatchDataBuilder.MatchEditRowToResponseModel(row);

        Assert.AreEqual(row.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Casual five-a-side game.", result.Description);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(6, result.MinPlayers);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
        Assert.AreSame(row.RowVersion, result.RowVersion);
        Assert.AreEqual("Football", result.EditDisplayDataResponseModel.SportName);
        Assert.AreEqual(5, result.EditDisplayDataResponseModel.JoinedCount);
    }

    // ---- Options

    /// <summary>Verifies Match Court Option Projection Maps Court And Its Sport Ids.</summary>
    [TestMethod]
    public void MatchCourtOptionProjection_MapsCourtAndItsSportIds()
    {
        var court = ModelFactory.CreateCourt(3, "Padel Court 1", Surface.Concrete, 4);
        court.Sports.Add(new CourtSport { CourtId = court.Id, SportId = ModelFactory.Id(11) });
        court.Sports.Add(new CourtSport { CourtId = court.Id, SportId = ModelFactory.Id(12) });

        var result = MatchDataBuilder.MatchCourtOptionProjection().Compile()(court);

        Assert.AreEqual(court.Id, result.CourtId);
        Assert.AreEqual("Padel Court 1", result.Name);
        Assert.AreEqual(Surface.Concrete, result.Surface);
        Assert.AreEqual(4, result.Capacity);
        CollectionAssert.AreEquivalent(
            new List<Guid> { ModelFactory.Id(11), ModelFactory.Id(12) },
            result.SportIds.ToList());
    }

    /// <summary>Verifies Court To Court Option Projection Maps Court And Its Sport Ids.</summary>
    [TestMethod]
    public void CourtToCourtOptionProjection_MapsCourtAndItsSportIds()
    {
        var court = ModelFactory.CreateCourt(3, "Padel Court 1", Surface.Concrete, 4);
        court.Sports.Add(new CourtSport { CourtId = court.Id, SportId = ModelFactory.Id(11) });

        var result = MatchDataBuilder.CourtToCourtOptionProjection().Compile()(court);

        Assert.AreEqual(court.Id, result.CourtId);
        Assert.AreEqual("Padel Court 1", result.Name);
        Assert.AreEqual(Surface.Concrete, result.Surface);
        Assert.AreEqual(4, result.Capacity);
        CollectionAssert.AreEqual(new List<Guid> { ModelFactory.Id(11) }, result.SportIds.ToList());
    }

    /// <summary>Verifies Match Court Option Projection Court Without Sports Has No Sport Ids.</summary>
    [TestMethod]
    public void MatchCourtOptionProjection_CourtWithoutSports_HasNoSportIds()
    {
        var court = ModelFactory.CreateCourt();

        var result = MatchDataBuilder.MatchCourtOptionProjection().Compile()(court);

        Assert.AreEqual(0, result.SportIds.Count);
    }

    /// <summary>Verifies Match Options To Response Model Keeps The Three Lists.</summary>
    [TestMethod]
    public void MatchOptionsToResponseModel_KeepsTheThreeLists()
    {
        var sports = new List<SportOptionResponseModel>();
        var courts = new List<CourtOptionResponseModel>();
        var venues = new List<VenueOptionResponseModel>();

        var result = MatchDataBuilder.MatchOptionsToResponseModel(sports, courts, venues);

        Assert.AreSame(sports, result.SportOptions);
        Assert.AreSame(courts, result.CourtOptions);
        Assert.AreSame(venues, result.VenueOptions);
    }

    /// <summary>Verifies To Match Response Model Keeps The Page And The Options.</summary>
    [TestMethod]
    public void ToMatchResponseModel_KeepsThePageAndTheOptions()
    {
        var page = new PageResult<MatchCardResponseModel>(
            Array.Empty<MatchCardResponseModel>(),
            new PageInfo(1, 6, 0));
        var options = MatchDataBuilder.MatchOptionsToResponseModel(
            new List<SportOptionResponseModel>(),
            new List<CourtOptionResponseModel>(),
            new List<VenueOptionResponseModel>());

        var result = MatchDataBuilder.ToMatchResponseModel(page, options);

        Assert.AreSame(page, result.Page);
        Assert.AreSame(options, result.Options);
    }

    /// <summary>Verifies Venue To Venue Option Projection Maps The Venue Fields.</summary>
    [TestMethod]
    public void VenueToVenueOptionProjection_MapsTheVenueFields()
    {
        var venue = ModelFactory.CreateVenue(5, "Harbour Courts", "4 Sea Road", "Varna");

        var result = MatchDataBuilder.VenueToVenueOptionProjection().Compile()(venue);

        Assert.AreEqual(venue.Id, result.Id);
        Assert.AreEqual("Harbour Courts", result.Name);
        Assert.AreEqual("Varna", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
    }

    /// <summary>Verifies Slot Row Projection Free Slot Is Not Taken.</summary>
    [TestMethod]
    public void SlotRowProjection_FreeSlot_IsNotTaken()
    {
        var venue = ModelFactory.CreateVenue(5);

        var result = MatchDataBuilder.SlotRowProjection().Compile()(venue);

        Assert.AreEqual(venue.Id, result.Id);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleOpensAt, result.OpensAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.IsFalse(result.IsTaken);
        Assert.IsFalse(result.IsDeleted);
    }

    /// <summary>Verifies Slot Row Projection Slot With AMatch Is Taken.</summary>
    [TestMethod]
    public void SlotRowProjection_SlotWithAMatch_IsTaken()
    {
        var venue = ModelFactory.CreateMatch().Event!.Venue;

        var result = MatchDataBuilder.SlotRowProjection().Compile()(venue);

        Assert.IsTrue(result.IsTaken);
    }

    /// <summary>Verifies Slot Row Projection Deleted Slot Keeps The Deleted Flag.</summary>
    [TestMethod]
    public void SlotRowProjection_DeletedSlot_KeepsTheDeletedFlag()
    {
        var venue = ModelFactory.CreateVenue();
        venue.IsDeleted = true;

        var result = MatchDataBuilder.SlotRowProjection().Compile()(venue);

        Assert.IsTrue(result.IsDeleted);
    }

    /// <summary>Verifies Sport To Sport Option Projection Maps Id And Name.</summary>
    [TestMethod]
    public void SportToSportOptionProjection_MapsIdAndName()
    {
        var sport = ModelFactory.CreateSport(8, "Rugby", SportIcon.Rugby);

        var result = MatchDataBuilder.SportToSportOptionProjection().Compile()(sport);

        Assert.AreEqual(sport.Id, result.Id);
        Assert.AreEqual("Rugby", result.Name);
    }

    // ---- MatchCreateToEntity

    /// <summary>Verifies Match Create To Entity Maps The Request And Trims The Title.</summary>
    [TestMethod]
    public void MatchCreateToEntity_MapsTheRequestAndTrimsTheTitle()
    {
        var request = CreateCreateRequest();

        var result = MatchDataBuilder.MatchCreateToEntity(request, ModelFactory.SampleNow);

        Assert.AreEqual(request.OrganiserId, result.OrganiserId);
        Assert.AreEqual("Thursday 5-a-side", result.Title);
        Assert.AreEqual("Bring both shirts.", result.Description);
        Assert.AreEqual(60, result.DurationMinutes);
        Assert.AreEqual(8, result.MinPlayers);
        Assert.AreEqual(10, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, result.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, result.MaxSkill);
        Assert.AreEqual(6.25m, result.PricePerPlayer);
    }

    /// <summary>Verifies Match Create To Entity New Match Is Open And Not Deleted.</summary>
    [TestMethod]
    public void MatchCreateToEntity_NewMatchIsOpenAndNotDeleted()
    {
        var result = MatchDataBuilder.MatchCreateToEntity(CreateCreateRequest(), ModelFactory.SampleNow);

        Assert.AreEqual(MatchStatus.Open, result.Status);
        Assert.IsFalse(result.IsDeleted);
        Assert.IsNull(result.CancelReason);
        Assert.AreNotEqual(Guid.Empty, result.Id);
    }

    /// <summary>Verifies Match Create To Entity Creates The Event With The Sport Court And Venue.</summary>
    [TestMethod]
    public void MatchCreateToEntity_CreatesTheEventWithTheSportCourtAndVenue()
    {
        var request = CreateCreateRequest();

        var result = MatchDataBuilder.MatchCreateToEntity(request, ModelFactory.SampleNow);

        Assert.IsNotNull(result.Event);
        Assert.AreEqual(request.SportId, result.Event.SportId);
        Assert.AreEqual(request.CourtId, result.Event.CourtId);
        Assert.AreEqual(request.VenueId, result.Event.VenueId);
    }

    /// <summary>Verifies Match Create To Entity Adds The Organiser As The Only Joined Participant.</summary>
    [TestMethod]
    public void MatchCreateToEntity_AddsTheOrganiserAsTheOnlyJoinedParticipant()
    {
        var request = CreateCreateRequest();
        var now = new DateTime(2026, 11, 4, 12, 0, 0);

        var result = MatchDataBuilder.MatchCreateToEntity(request, now);

        var participant = result.Participants.Single();
        Assert.AreEqual(request.OrganiserId, participant.UserId);
        Assert.AreEqual(ParticipantStatus.Joined, participant.Status);
        Assert.AreEqual(now, participant.JoinedOn);
        Assert.AreEqual(now, participant.StatusChangedOn);
        Assert.IsFalse(participant.IsLateCancel);
    }

    // ---- MatchUpdateApplyToEntity

    /// <summary>Verifies Match Update Apply To Entity Overwrites The Editable Fields And Trims The Title.</summary>
    [TestMethod]
    public void MatchUpdateApplyToEntity_OverwritesTheEditableFieldsAndTrimsTheTitle()
    {
        var target = ModelFactory.CreateMatch();
        var request = new MatchUpdateRequestData
        {
            MatchId = target.Id,
            UserId = ModelFactory.Id(100),
            Title = "  Renamed match ",
            Description = "New description",
            DurationMinutes = 120,
            MinPlayers = 10,
            MaxPlayers = 12,
            MinSkill = SkillLevel.Advanced,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 9m,
            RowVersion = new byte[] { 1 }
        };

        MatchDataBuilder.MatchUpdateApplyToEntity(target, request);

        Assert.AreEqual("Renamed match", target.Title);
        Assert.AreEqual("New description", target.Description);
        Assert.AreEqual(120, target.DurationMinutes);
        Assert.AreEqual(10, target.MinPlayers);
        Assert.AreEqual(12, target.MaxPlayers);
        Assert.AreEqual(SkillLevel.Advanced, target.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, target.MaxSkill);
        Assert.AreEqual(9m, target.PricePerPlayer);
    }

    /// <summary>Verifies Match Update Apply To Entity Does Not Change Identity Status Or Row Version.</summary>
    [TestMethod]
    public void MatchUpdateApplyToEntity_DoesNotChangeIdentityStatusOrRowVersion()
    {
        var target = ModelFactory.CreateMatch(7, MatchStatus.Confirmed);
        var originalRowVersion = target.RowVersion;
        var originalOrganiserId = target.OrganiserId;
        var request = new MatchUpdateRequestData
        {
            MatchId = target.Id,
            UserId = ModelFactory.Id(999),
            Title = "Renamed",
            RowVersion = new byte[] { 42 }
        };

        MatchDataBuilder.MatchUpdateApplyToEntity(target, request);

        Assert.AreEqual(ModelFactory.Id(7), target.Id);
        Assert.AreEqual(originalOrganiserId, target.OrganiserId);
        Assert.AreEqual(MatchStatus.Confirmed, target.Status);
        Assert.IsFalse(target.IsDeleted);
        Assert.AreSame(originalRowVersion, target.RowVersion);
    }

    // ---- MatchCancelApplyToEntity

    /// <summary>Verifies Match Cancel Apply To Entity Sets The Status To Cancelled And Trims The Reason.</summary>
    [TestMethod]
    [DataRow(MatchStatus.Open)]
    [DataRow(MatchStatus.Confirmed)]
    public void MatchCancelApplyToEntity_SetsTheStatusToCancelledAndTrimsTheReason(MatchStatus originalStatus)
    {
        var target = ModelFactory.CreateMatch(2, originalStatus);
        var request = new MatchCancelRequestData
        {
            MatchId = target.Id,
            UserId = ModelFactory.Id(100),
            Reason = "  Venue maintenance  "
        };

        MatchDataBuilder.MatchCancelApplyToEntity(target, request);

        Assert.AreEqual(MatchStatus.Cancelled, target.Status);
        Assert.AreEqual("Venue maintenance", target.CancelReason);
    }

    /// <summary>Verifies Match Cancel Apply To Entity Keeps The Other Fields Unchanged.</summary>
    [TestMethod]
    public void MatchCancelApplyToEntity_KeepsTheOtherFieldsUnchanged()
    {
        var target = ModelFactory.CreateMatch();
        var request = new MatchCancelRequestData { MatchId = target.Id, Reason = "Rain" };

        MatchDataBuilder.MatchCancelApplyToEntity(target, request);

        Assert.AreEqual("Saturday Morning Football", target.Title);
        Assert.AreEqual(22, target.MaxPlayers);
        Assert.IsFalse(target.IsDeleted);
    }
}
