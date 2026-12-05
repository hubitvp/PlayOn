using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminDashboard.ResponseModels;
using PlayOn.Services.Data.AdminSports.ResponseModels;
using PlayOn.Services.Data.AdminUsers.ResponseModels;
using PlayOn.Services.Data.AdminVenues.ResponseModels;
using PlayOn.Services.Data.Attendance.ResponseModels;
using PlayOn.Services.Data.Home.ResponseModels;
using PlayOn.Services.Data.Match.ResponseModels;
using PlayOn.Services.Data.Notifications.ResponseModels;
using PlayOn.Services.Data.Participation.ResponseModels;
using PlayOn.Services.Data.Players.ResponseModels;
using PlayOn.Services.Data.Ratings.ResponseModels;
using PlayOn.Services.Data.Venue.ResponseModels;

namespace PlayOn.Web.Tests.Helpers;

/// <summary>
/// Creates fully populated service response models (many of their members are
/// <c>required</c>) so each test only states the values it cares about.
/// </summary>
internal static class Samples
{
    internal static readonly DateOnly Date = new(2026, 11, 7);

    internal static readonly TimeOnly Start = new(10, 0);

    internal static readonly TimeOnly OpensAt = new(7, 0);

    internal static readonly TimeOnly ClosesAt = new(23, 0);

    internal static Guid Id(int number)
    {
        return Guid.Parse($"00000000-0000-0000-0000-{number:D12}");
    }

    /// <summary>
    /// Builds a page that holds all the given items on a single page.
    /// </summary>
    internal static PageResult<T> PageOf<T>(params T[] items)
    {
        return new PageResult<T>(items, new PageInfo(1, Math.Max(6, items.Length), items.Length));
    }

    internal static AdminUpcomingMatchResponseModel AdminUpcomingMatch(
        int id = 1,
        MatchStatus status = MatchStatus.Confirmed)
    {
        return new AdminUpcomingMatchResponseModel
        {
            Id = Id(id),
            Title = "Saturday Morning Football",
            SportName = "Football",
            VenueName = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            Joined = 14,
            MaxPlayers = 22,
            Status = status
        };
    }

    internal static AdminDashboardResponseModel AdminDashboard(
        params AdminUpcomingMatchResponseModel[] upcoming)
    {
        return new AdminDashboardResponseModel
        {
            UsersCount = 1,
            ActiveUsersCount = 2,
            MatchesCount = 3,
            UpcomingMatchesCount = 4,
            CancelledMatchesCount = 5,
            SportsCount = 6,
            VenuesCount = 7,
            FreeVenuesCount = 8,
            RatingsCount = 9,
            UpcomingMatches = upcoming
        };
    }

    internal static AdminSportResponseModel AdminSport(
        int id = 1,
        int courts = 0,
        int matches = 0,
        int preferences = 0,
        SportIcon icon = SportIcon.Basketball)
    {
        return new AdminSportResponseModel
        {
            Id = Id(id),
            Name = "Basketball",
            Icon = icon,
            DefaultMinPlayers = 4,
            DefaultMaxPlayers = 10,
            CourtsCount = courts,
            MatchesCount = matches,
            PreferencesCount = preferences
        };
    }

    internal static AdminUserResponseModel AdminUser(
        int id = 1,
        string? email = "alex@example.com",
        int? reliability = 92,
        bool isActive = true,
        bool isAdministrator = false)
    {
        return new AdminUserResponseModel
        {
            Id = Id(id),
            DisplayName = "Alex Morgan",
            Email = email,
            City = "Sofia",
            IsActive = isActive,
            IsAdministrator = isAdministrator,
            MatchesPlayed = 24,
            ReliabilityScore = reliability
        };
    }

    internal static AdminVenueResponseModel AdminVenue(int id = 1, string? matchTitle = "Saturday Morning Football")
    {
        return new AdminVenueResponseModel
        {
            Id = Id(id),
            Name = "Central Sports Park",
            Address = "1 Main Street",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            OpensAt = OpensAt,
            ClosesAt = ClosesAt,
            IsDeleted = true,
            IsBooked = true,
            MatchTitle = matchTitle
        };
    }

    internal static AdminVenueEditResponseModel AdminVenueEdit(int id = 1)
    {
        return new AdminVenueEditResponseModel
        {
            Id = Id(id),
            Name = "Central Sports Park",
            Address = "1 Main Street",
            City = "Sofia",
            Latitude = 42.6977m,
            Longitude = 23.3219m,
            Date = Date,
            StartsAt = Start,
            OpensAt = OpensAt,
            ClosesAt = ClosesAt,
            IsDeleted = false,
            IsBooked = true
        };
    }

    internal static HomeMatchCardResponseModel HomeCard(
        int id = 1,
        string title = "Saturday Morning Football",
        SkillLevel? minSkill = SkillLevel.Beginner,
        SportIcon icon = SportIcon.Football)
    {
        return new HomeMatchCardResponseModel
        {
            Id = Id(id),
            Title = title,
            SportName = "Football",
            SportIcon = icon,
            VenueName = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            DurationMinutes = 90,
            Joined = 14,
            MaxPlayers = 22,
            Waitlisted = 3,
            MinSkill = minSkill,
            PricePerPlayer = 7.5m,
            Status = MatchStatus.Open
        };
    }

    internal static MatchCardResponseModel MatchCard(
        int id = 1,
        string title = "Saturday Morning Football",
        SkillLevel? minSkill = SkillLevel.Beginner,
        SportIcon icon = SportIcon.Football)
    {
        return new MatchCardResponseModel
        {
            Id = Id(id),
            Title = title,
            SportName = "Football",
            SportIcon = icon,
            VenueName = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            DurationMinutes = 90,
            Joined = 14,
            MaxPlayers = 22,
            Waitlisted = 3,
            MinSkill = minSkill,
            PricePerPlayer = 7.5m,
            Status = MatchStatus.Confirmed
        };
    }

    internal static MatchParticipantResponseModel Participant(int id = 1, bool isOrganiser = false)
    {
        return new MatchParticipantResponseModel
        {
            UserId = Id(id),
            DisplayName = "Player " + id,
            City = "Sofia",
            Status = ParticipantStatus.Joined,
            IsOrganiser = isOrganiser,
            Reliability = 88
        };
    }

    internal static MatchDetailsResponseModel MatchDetails(
        TimeOnly? startsAt = null,
        int durationMinutes = 90,
        params MatchParticipantResponseModel[] participants)
    {
        return new MatchDetailsResponseModel
        {
            Id = Id(1),
            Title = "Saturday Morning Football",
            Description = "Casual five-a-side game.",
            Status = MatchStatus.Confirmed,
            CancelReason = "Rain",
            DurationMinutes = durationMinutes,
            MinPlayers = 6,
            MaxPlayers = 22,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 7.5m,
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
            Date = Date,
            StartsAt = startsAt ?? Start,
            ClosesAt = ClosesAt,
            Joined = 14,
            Waitlisted = 3,
            CanManage = true,
            CurrentUserStatus = ParticipantStatus.Waitlisted,
            CanJoin = true,
            CanLeave = true,
            CanTakeAttendance = true,
            CanRate = true,
            Participants = participants
        };
    }

    internal static MatchEditDisplayDataResponseModel MatchEditDisplay()
    {
        return new MatchEditDisplayDataResponseModel
        {
            SportName = "Football",
            SportIcon = SportIcon.Football,
            CourtName = "Main Football Pitch",
            CourtCapacity = 22,
            VenueName = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            ClosesAt = ClosesAt,
            JoinedCount = 5
        };
    }

    internal static MatchEditResponseModel MatchEdit(byte[]? rowVersion = null)
    {
        return new MatchEditResponseModel
        {
            Id = Id(1),
            Title = "Saturday Morning Football",
            Description = "Casual five-a-side game.",
            DurationMinutes = 90,
            MinPlayers = 6,
            MaxPlayers = 22,
            MinSkill = SkillLevel.Intermediate,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 7.5m,
            RowVersion = rowVersion ?? new byte[] { 1, 2, 3 },
            EditDisplayDataResponseModel = MatchEditDisplay()
        };
    }

    internal static CourtOptionResponseModel CourtOption(int id = 1, params Guid[] sportIds)
    {
        return new CourtOptionResponseModel
        {
            CourtId = Id(id),
            Name = "Padel Court 1",
            Surface = Surface.Concrete,
            Capacity = 4,
            SportIds = sportIds
        };
    }

    internal static VenueOptionResponseModel VenueOption(int id = 1, TimeOnly? startsAt = null, TimeOnly? closesAt = null)
    {
        return new VenueOptionResponseModel
        {
            Id = Id(id),
            Name = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = startsAt ?? Start,
            ClosesAt = closesAt ?? ClosesAt
        };
    }

    internal static MatchOptionsResponseModel MatchOptions(
        SportOptionResponseModel[]? sports = null,
        CourtOptionResponseModel[]? courts = null,
        VenueOptionResponseModel[]? venues = null)
    {
        return new MatchOptionsResponseModel
        {
            SportOptions = sports ?? Array.Empty<SportOptionResponseModel>(),
            CourtOptions = courts ?? Array.Empty<CourtOptionResponseModel>(),
            VenueOptions = venues ?? Array.Empty<VenueOptionResponseModel>()
        };
    }

    internal static MatchCancelResponseModel MatchCancel()
    {
        return new MatchCancelResponseModel
        {
            Title = "Friday Night Basketball",
            StartsAt = new TimeOnly(20, 0),
            Date = Date,
            VenueName = "Harbour Courts",
            JoinedCount = 6
        };
    }

    internal static AttendanceResponseModel Attendance(params AttendancePlayerResponseModel[] players)
    {
        return new AttendanceResponseModel
        {
            MatchId = Id(1),
            Title = "Saturday Morning Football",
            VenueName = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            DurationMinutes = 90,
            Players = players
        };
    }

    internal static AttendancePlayerResponseModel AttendancePlayer(int id, string name = "Player", string city = "Sofia")
    {
        return new AttendancePlayerResponseModel { UserId = Id(id), DisplayName = name, City = city };
    }

    internal static NotificationResponseModelData Notification(
        NotificationType type = NotificationType.MatchConfirmed,
        Guid? matchId = null)
    {
        return new NotificationResponseModelData
        {
            Id = Id(31),
            Type = type,
            Message = "Padel After Work has enough players.",
            MatchId = matchId,
            IsRead = true,
            CreatedOn = new DateTime(2026, 10, 30, 10, 0, 0)
        };
    }

    internal static MyMatchResponseModel MyMatch(
        bool isOrganiser = false,
        bool canRate = false,
        int waitlistPosition = 0)
    {
        return new MyMatchResponseModel
        {
            Id = Id(1),
            Title = "Saturday Morning Football",
            SportName = "Football",
            SportIcon = SportIcon.Football,
            VenueName = "Central Sports Park",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            DurationMinutes = 90,
            Status = ParticipantStatus.Joined,
            MatchStatus = MatchStatus.Confirmed,
            WaitlistPosition = waitlistPosition,
            IsOrganiser = isOrganiser,
            CanRate = canRate
        };
    }

    internal static PlayerSkillResponseModel PlayerSkill(SkillLevel level = SkillLevel.Advanced)
    {
        return new PlayerSkillResponseModel
        {
            SportName = "Tennis",
            SportIcon = SportIcon.TableTennisPaddle,
            SkillLevel = level
        };
    }

    internal static PlayerRatingResponseModel PlayerRating(string? comment = "Superb teammate.")
    {
        return new PlayerRatingResponseModel
        {
            RaterName = "Jordan Lee",
            Score = 5,
            Comment = comment,
            MatchTitle = "Saturday Morning Football"
        };
    }

    internal static PlayerProfileResponseModel PlayerProfile(
        double? averageRating = 4.5,
        int? reliability = 92,
        PlayerSkillResponseModel[]? skills = null,
        PlayerRatingResponseModel[]? ratings = null)
    {
        return new PlayerProfileResponseModel
        {
            Id = Id(14),
            DisplayName = "Casey Wilson",
            City = "Sofia",
            ReliabilityScore = reliability,
            MatchesPlayed = 9,
            AttendedCount = 7,
            NoShowCount = 1,
            LateCancelCount = 2,
            RatingCount = 4,
            AverageRating = averageRating,
            IsOwnProfile = true,
            Skills = skills ?? Array.Empty<PlayerSkillResponseModel>(),
            RecentRatings = ratings ?? Array.Empty<PlayerRatingResponseModel>()
        };
    }

    internal static PlayerSkillOptionResponseModel SkillOption(int sportId, string sportName = "Football", SkillLevel? level = SkillLevel.Intermediate)
    {
        return new PlayerSkillOptionResponseModel { SportId = Id(sportId), SportName = sportName, SkillLevel = level };
    }

    internal static PlayerEditResponseModel PlayerEdit(params PlayerSkillOptionResponseModel[] skills)
    {
        return new PlayerEditResponseModel
        {
            UserId = Id(14),
            DisplayName = "Casey Wilson",
            City = "Sofia",
            Skills = skills
        };
    }

    internal static RatingPlayerResponseModel RatingPlayer(int id, string name = "Riley Adams", string city = "Burgas")
    {
        return new RatingPlayerResponseModel { UserId = Id(id), DisplayName = name, City = city };
    }

    internal static RatingFormResponseModel RatingForm(params RatingPlayerResponseModel[] players)
    {
        return new RatingFormResponseModel
        {
            MatchId = Id(6),
            MatchTitle = "Friday Night Basketball",
            Players = players
        };
    }

    internal static VenueCourtResponseModel VenueCourt()
    {
        return new VenueCourtResponseModel
        {
            Name = "Main Football Pitch",
            SportIcon = SportIcon.Football,
            Surface = Surface.Artificial,
            Capacity = 22,
            HourlyPrice = 80m
        };
    }

    internal static VenueResponseModel Venue(int id = 1, string matchTitle = "Saturday Morning Football")
    {
        return new VenueResponseModel
        {
            Id = Id(id),
            Name = "Central Sports Park",
            Address = "1 Main Street",
            City = "Sofia",
            Date = Date,
            StartsAt = Start,
            OpensAt = OpensAt,
            ClosesAt = ClosesAt,
            Court = VenueCourt(),
            MatchId = Id(77),
            MatchTitle = matchTitle
        };
    }
}
