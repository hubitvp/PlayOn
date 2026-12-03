using PlayOn.Common.Enums;
using PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Substitutes;

/// <summary>
/// Builds entities with their navigation properties wired up. The services run their queries against
/// in-memory collections, where (unlike with EF Core) nothing joins related entities automatically.
/// </summary>
internal static class TestData
{
    private static int counter;

    /// <summary>The fixed local "now" of <see cref="TestTimeProvider"/>.</summary>
    public static DateTime Now => TestTimeProvider.DefaultLocalNow;

    /// <summary>The fixed local "today" of <see cref="FakeTimeProvider"/>.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(Now);

    public static string Unique(string prefix) => $"{prefix} {Interlocked.Increment(ref counter)}";

    public static ApplicationUser NewUser(
        string? displayName = null,
        string city = "Sofia",
        bool isActive = true,
        string? email = null,
        int matchesPlayed = 0,
        int? reliabilityScore = null)
    {
        displayName ??= Unique("Player");

        return new ApplicationUser
        {
            Id = Guid.NewGuid(),
            DisplayName = displayName,
            FullName = displayName,
            City = city,
            Email = email,
            UserName = email ?? displayName,
            IsActive = isActive,
            MatchesPlayed = matchesPlayed,
            ReliabilityScore = reliabilityScore,
            JoinDate = Today
        };
    }

    /// <summary>Provides NewSport behavior.</summary>
    public static Sport NewSport(
        string? name = null,
        SportIcon icon = SportIcon.Football,
        int defaultMinPlayers = 2,
        int defaultMaxPlayers = 10)
    {
        return new Sport
        {
            Id = Guid.NewGuid(),
            Name = name ?? Unique("Sport"),
            Icon = icon,
            DefaultMinPlayers = defaultMinPlayers,
            DefaultMaxPlayers = defaultMaxPlayers
        };
    }

    /// <summary>Creates a court that can be used for the given sports.</summary>
    public static Court NewCourt(
        string? name = null,
        int capacity = 20,
        decimal hourlyPrice = 50m,
        Surface surface = Surface.Grass,
        params IEnumerable<Sport> sports)
    {
        var court = new Court
        {
            Id = Guid.NewGuid(),
            Name = name ?? Unique("Court"),
            Capacity = capacity,
            HourlyPrice = hourlyPrice,
            Surface = surface
        };

        foreach (var sport in sports)
        {
            LinkCourtToSport(court, sport);
        }

        return court;
    }

    /// <summary>Provides LinkCourtToSport behavior.</summary>
    public static CourtSport LinkCourtToSport(Court court, Sport sport)
    {
        var link = new CourtSport
        {
            CourtId = court.Id,
            Court = court,
            SportId = sport.Id,
            Sport = sport
        };

        court.Sports.Add(link);
        sport.Courts.Add(link);

        return link;
    }

    /// <summary>Provides NewVenue behavior.</summary>
    public static Venue NewVenue(
        DateOnly? date = null,
        TimeOnly? startsAt = null,
        string? name = null,
        string city = "Sofia",
        string? address = null,
        bool isDeleted = false)
    {
        return new Venue
        {
            Id = Guid.NewGuid(),
            Name = name ?? Unique("Venue"),
            Address = address ?? "1 Main Street",
            City = city,
            Latitude = 42.7m,
            Longitude = 23.3m,
            Date = date ?? Today.AddDays(10),
            StartsAt = startsAt ?? new TimeOnly(18, 0),
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(23, 0),
            IsDeleted = isDeleted
        };
    }

    /// <summary>
    /// Creates a match with its event, so that it is booked on <paramref name="venue"/>
    /// and played on <paramref name="court"/>.
    /// </summary>
    public static Match NewMatch(
        ApplicationUser organiser,
        Sport sport,
        Court court,
        Venue venue,
        string? title = null,
        MatchStatus status = MatchStatus.Open,
        int minPlayers = 2,
        int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner,
        SkillLevel maxSkill = SkillLevel.Advanced,
        int durationMinutes = 60,
        decimal pricePerPlayer = 10m,
        bool isDeleted = false)
    {
        var match = new Match
        {
            Id = Guid.NewGuid(),
            OrganiserId = organiser.Id,
            Organiser = organiser,
            Title = title ?? Unique("Match"),
            Status = status,
            MinPlayers = minPlayers,
            MaxPlayers = maxPlayers,
            MinSkill = minSkill,
            MaxSkill = maxSkill,
            DurationMinutes = durationMinutes,
            PricePerPlayer = pricePerPlayer,
            IsDeleted = isDeleted,
            RowVersion = [1, 2, 3, 4, 5, 6, 7, 8]
        };

        var link = court.Sports.FirstOrDefault(x => x.SportId == sport.Id) ?? LinkCourtToSport(court, sport);

        var matchEvent = new Event
        {
            MatchId = match.Id,
            Match = match,
            SportId = sport.Id,
            Sport = sport,
            CourtId = court.Id,
            Court = court,
            VenueId = venue.Id,
            Venue = venue,
            CourtSport = link
        };

        match.Event = matchEvent;
        venue.Event = matchEvent;
        sport.Events.Add(matchEvent);
        court.Events.Add(matchEvent);
        link.Events.Add(matchEvent);

        return match;
    }

    /// <summary>Provides AddParticipant behavior.</summary>
    public static MatchParticipant AddParticipant(
        Match match,
        ApplicationUser user,
        ParticipantStatus status = ParticipantStatus.Joined,
        DateTime? joinedOn = null,
        DateTime? statusChangedOn = null,
        bool isLateCancel = false)
    {
        var joined = joinedOn ?? Now.AddDays(-5);

        var participant = new MatchParticipant
        {
            MatchId = match.Id,
            Match = match,
            UserId = user.Id,
            User = user,
            Status = status,
            JoinedOn = joined,
            StatusChangedOn = statusChangedOn ?? joined,
            IsLateCancel = isLateCancel
        };

        match.Participants.Add(participant);

        return participant;
    }

    /// <summary>Provides NewRating behavior.</summary>
    public static PlayerRating NewRating(
        Match match,
        ApplicationUser rater,
        ApplicationUser rated,
        int score = 5,
        string? comment = null,
        bool isHidden = false)
    {
        var rating = new PlayerRating
        {
            MatchId = match.Id,
            Match = match,
            RaterId = rater.Id,
            Rater = rater,
            RatedUserId = rated.Id,
            RatedUser = rated,
            Score = score,
            Comment = comment,
            IsHidden = isHidden
        };

        match.Ratings.Add(rating);

        return rating;
    }

    /// <summary>Provides NewNotification behavior.</summary>
    public static Notification NewNotification(
        ApplicationUser user,
        DateTime? createdOn = null,
        bool isRead = false,
        NotificationType type = NotificationType.MatchConfirmed,
        string? message = null,
        Guid? matchId = null)
    {
        return new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            User = user,
            Type = type,
            Message = message ?? Unique("Message"),
            MatchId = matchId,
            IsRead = isRead,
            CreatedOn = createdOn ?? Now.AddHours(-1)
        };
    }

    /// <summary>Provides NewPreference behavior.</summary>
    public static SportPreference NewPreference(ApplicationUser user, Sport sport, SkillLevel level)
    {
        var preference = new SportPreference
        {
            UserId = user.Id,
            User = user,
            SportId = sport.Id,
            Sport = sport,
            SkillLevel = level
        };

        sport.Preferences.Add(preference);

        return preference;
    }
}

