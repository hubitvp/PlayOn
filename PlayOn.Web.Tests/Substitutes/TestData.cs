using PlayOn.Common.Enums;
using PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Infrastructure;

/// <summary>
/// Pure factory methods that build fully-linked entity graphs in memory.
/// There is no shared mutable state: every call returns brand-new objects.
/// </summary>
internal static class TestData
{
    public static readonly SkillLevel LowestSkill = Enum.GetValues<SkillLevel>().Min();

    public static readonly SkillLevel HighestSkill = Enum.GetValues<SkillLevel>().Max();

    public static ApplicationUser NewUser(
        string displayName = "Alex",
        string city = "Sofia",
        bool isActive = true,
        string? email = null)
    {
        return new ApplicationUser
        {
            FullName = displayName,
            DisplayName = displayName,
            City = city,
            IsActive = isActive,
            Email = email ?? $"{displayName.Replace(" ", string.Empty).ToLowerInvariant()}@example.com"
        };
    }

    public static Sport NewSport(string name = "Football", int minPlayers = 2, int maxPlayers = 22)
    {
        return new Sport
        {
            Name = name,
            DefaultMinPlayers = minPlayers,
            DefaultMaxPlayers = maxPlayers
        };
    }

    public static Court NewCourt(string name = "Court 1", int capacity = 22, params Sport[] sports)
    {
        var court = new Court
        {
            Name = name,
            Capacity = capacity,
            HourlyPrice = 40m
        };

        foreach (var sport in sports)
        {
            var link = new CourtSport
            {
                Court = court,
                CourtId = court.Id,
                Sport = sport,
                SportId = sport.Id
            };

            court.Sports.Add(link);
            sport.Courts.Add(link);
        }

        return court;
    }

    public static Venue NewVenue(
        DateOnly date,
        string name = "Arena",
        string city = "Sofia",
        TimeOnly? startsAt = null,
        bool isDeleted = false)
    {
        return new Venue
        {
            Name = name,
            Address = "1 Main Street",
            City = city,
            Date = date,
            StartsAt = startsAt ?? new TimeOnly(18, 0),
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(23, 0),
            IsDeleted = isDeleted
        };
    }

    public static Notification NewNotification(
        Guid userId,
        bool isRead = false,
        DateTime? createdOn = null,
        string message = "Hello")
    {
        return new Notification
        {
            UserId = userId,
            Type = default,
            Message = message,
            IsRead = isRead,
            CreatedOn = createdOn ?? new DateTime(2026, 12, 1, 12, 0, 0)
        };
    }

    public static SportPreference NewPreference(ApplicationUser user, Sport sport, SkillLevel skill)
    {
        return new SportPreference
        {
            User = user,
            UserId = user.Id,
            Sport = sport,
            SportId = sport.Id,
            SkillLevel = skill
        };
    }

    public static PlayerRating NewRating(
        Match match,
        ApplicationUser rater,
        ApplicationUser rated,
        int score = 5,
        string? comment = null,
        bool isHidden = false)
    {
        return new PlayerRating
        {
            Match = match,
            MatchId = match.Id,
            Rater = rater,
            RaterId = rater.Id,
            RatedUser = rated,
            RatedUserId = rated.Id,
            Score = score,
            Comment = comment,
            IsHidden = isHidden
        };
    }
}

/// <summary>
/// One match with its sport, court, venue slot and organiser already linked together,
/// plus helpers to add participants. Mirrors how EF Core would materialise the graph.
/// </summary>
internal sealed class MatchScenario
{
    public MatchScenario(
        DateOnly date,
        TimeOnly? startsAt = null,
        MatchStatus status = MatchStatus.Open,
        string title = "Friday five-a-side",
        int minPlayers = 4,
        int maxPlayers = 10,
        int durationMinutes = 60,
        SkillLevel? minSkill = null,
        SkillLevel? maxSkill = null,
        string venueName = "Arena",
        string city = "Sofia",
        string sportName = "Football",
        int courtCapacity = 22,
        decimal pricePerPlayer = 5m)
    {
        Organiser = TestData.NewUser("Organiser");
        Sport = TestData.NewSport(sportName);
        Court = TestData.NewCourt("Court 1", courtCapacity, Sport);
        Venue = TestData.NewVenue(date, venueName, city, startsAt);

        Match = new Match
        {
            OrganiserId = Organiser.Id,
            Organiser = Organiser,
            Title = title,
            DurationMinutes = durationMinutes,
            MinPlayers = minPlayers,
            MaxPlayers = maxPlayers,
            MinSkill = minSkill ?? TestData.LowestSkill,
            MaxSkill = maxSkill ?? TestData.HighestSkill,
            PricePerPlayer = pricePerPlayer,
            Status = status,
            RowVersion = new byte[] { 1, 2, 3, 4 }
        };

        var courtSport = Court.Sports.Single();

        Event = new Event
        {
            MatchId = Match.Id,
            Match = Match,
            SportId = Sport.Id,
            Sport = Sport,
            CourtId = Court.Id,
            Court = Court,
            VenueId = Venue.Id,
            Venue = Venue,
            CourtSport = courtSport
        };

        Match.Event = Event;
        Venue.Event = Event;
        Sport.Events.Add(Event);
        Court.Events.Add(Event);
        courtSport.Events.Add(Event);

        Users.Add(Organiser);
    }

    public ApplicationUser Organiser { get; }

    public Sport Sport { get; }

    public Court Court { get; }

    public Venue Venue { get; }

    public Event Event { get; }

    public Match Match { get; }

    public List<ApplicationUser> Users { get; } = new();

    public List<MatchParticipant> Participants { get; } = new();

    public MatchParticipant AddParticipant(
        ParticipantStatus status,
        ApplicationUser? user = null,
        DateTime? joinedOn = null,
        DateTime? statusChangedOn = null,
        bool isLateCancel = false)
    {
        user ??= TestData.NewUser($"Player {Users.Count}");

        if (!Users.Contains(user))
        {
            Users.Add(user);
        }

        var joined = joinedOn ?? new DateTime(2026, 11, 1, 9, 0, 0).AddMinutes(Participants.Count);

        var participant = new MatchParticipant
        {
            Match = Match,
            MatchId = Match.Id,
            User = user,
            UserId = user.Id,
            Status = status,
            JoinedOn = joined,
            StatusChangedOn = statusChangedOn ?? joined,
            IsLateCancel = isLateCancel
        };

        Match.Participants.Add(participant);
        Participants.Add(participant);

        return participant;
    }

    /// <summary>Adds several participants with the same status and returns them.</summary>
    public List<MatchParticipant> AddParticipants(int count, ParticipantStatus status)
    {
        var added = new List<MatchParticipant>();

        for (var i = 0; i < count; i++)
        {
            added.Add(AddParticipant(status));
        }

        return added;
    }
}
