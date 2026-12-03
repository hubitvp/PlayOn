using PlayOn.Common.Enums;
using PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Substitutes;

/// <summary>
/// Creates small in-memory object graphs (entities with their navigation properties)
/// that the data builder projections and mappers can be executed against.
/// </summary>
internal static class ModelFactory
{
    internal static readonly DateOnly SampleDate = new(2026, 11, 7);

    internal static readonly TimeOnly SampleStart = new(10, 0);

    internal static readonly TimeOnly SampleOpensAt = new(7, 0);

    internal static readonly TimeOnly SampleClosesAt = new(23, 0);

    internal static readonly DateTime SampleNow = new(2026, 11, 1, 9, 30, 0);

    /// <summary>
    /// Returns a predictable Guid so that ordering and equality are easy to reason about.
    /// </summary>
    internal static Guid Id(int number)
    {
        return Guid.Parse($"00000000-0000-0000-0000-{number:D12}");
    }

    internal static ApplicationUser CreateUser(
        int number = 1,
        string displayName = "Alex Morgan",
        string city = "Sofia",
        string? email = "alex@example.com",
        bool isActive = true,
        int matchesPlayed = 24,
        int? reliability = 100)
    {
        return new ApplicationUser
        {
            Id = Id(number),
            DisplayName = displayName,
            City = city,
            Email = email,
            IsActive = isActive,
            MatchesPlayed = matchesPlayed,
            ReliabilityScore = reliability
        };
    }

    internal static Sport CreateSport(
        int number = 1,
        string name = "Football",
        SportIcon icon = SportIcon.Football,
        int defaultMinPlayers = 6,
        int defaultMaxPlayers = 22)
    {
        return new Sport
        {
            Id = Id(number),
            Name = name,
            Icon = icon,
            DefaultMinPlayers = defaultMinPlayers,
            DefaultMaxPlayers = defaultMaxPlayers
        };
    }

    internal static Court CreateCourt(
        int number = 1,
        string name = "Main Football Pitch",
        Surface surface = Surface.Artificial,
        int capacity = 22,
        decimal hourlyPrice = 80m)
    {
        return new Court
        {
            Id = Id(number),
            Name = name,
            Surface = surface,
            Capacity = capacity,
            HourlyPrice = hourlyPrice
        };
    }

    internal static Venue CreateVenue(
        int number = 1,
        string name = "Central Sports Park",
        string address = "1 Main Street",
        string city = "Sofia")
    {
        return new Venue
        {
            Id = Id(number),
            Name = name,
            Address = address,
            City = city,
            Latitude = 42.6977m,
            Longitude = 23.3219m,
            Date = SampleDate,
            StartsAt = SampleStart,
            OpensAt = SampleOpensAt,
            ClosesAt = SampleClosesAt,
            IsDeleted = false
        };
    }

    /// <summary>
    /// Creates a match that is linked to an organiser, an event, a sport, a court and a venue.
    /// The match has no participants; add them with <see cref="AddParticipant"/>.
    /// </summary>
    internal static Match CreateMatch(
        int number = 1,
        MatchStatus status = MatchStatus.Open,
        ApplicationUser? organiser = null)
    {
        organiser ??= CreateUser(100, "Olivia Organiser", "Plovdiv", "olivia@example.com", reliability: 95);

        var sport = CreateSport();
        var court = CreateCourt();
        var venue = CreateVenue();

        var match = new Match
        {
            Id = Id(number),
            OrganiserId = organiser.Id,
            Organiser = organiser,
            Title = "Saturday Morning Football",
            Description = "Casual five-a-side game.",
            DurationMinutes = 90,
            MinPlayers = 6,
            MaxPlayers = 22,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 7.5m,
            Status = status,
            CancelReason = null,
            IsDeleted = false,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }
        };

        var matchEvent = new Event
        {
            Match = match,
            MatchId = match.Id,
            Sport = sport,
            SportId = sport.Id,
            Court = court,
            CourtId = court.Id,
            Venue = venue,
            VenueId = venue.Id
        };

        match.Event = matchEvent;
        venue.Event = matchEvent;

        return match;
    }

    /// <summary>
    /// Adds a new participant (with a new user) to the match and returns it.
    /// </summary>
    internal static MatchParticipant AddParticipant(
        Match match,
        int userNumber,
        ParticipantStatus status,
        DateTime? joinedOn = null,
        string displayName = "Player",
        string city = "Sofia",
        int? reliability = null)
    {
        var user = CreateUser(userNumber, displayName, city, reliability: reliability);
        var moment = joinedOn ?? SampleNow;

        var participant = new MatchParticipant
        {
            MatchId = match.Id,
            Match = match,
            UserId = user.Id,
            User = user,
            Status = status,
            JoinedOn = moment,
            StatusChangedOn = moment,
            IsLateCancel = false
        };

        match.Participants.Add(participant);

        return participant;
    }
}
