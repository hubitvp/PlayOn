using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using PlayOn.Common.Enums;
using PlayOn.Data;
using System.Net;
using System.Text.RegularExpressions;
using DataModels = PlayOn.Data.Models;
using RegexMatch = System.Text.RegularExpressions.Match;

namespace PlayOn.Web.Tests.Substitutes;

[TestClass]
public abstract class IntegrationTestBase
{
    protected static readonly Guid RegularUserId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    protected static readonly Guid AdministratorUserId =
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    protected static readonly Guid ThirdUserId =
        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    protected PlayOnWebApplicationFactory Factory { get; private set; } = null!;
    protected HttpClient AnonymousClient { get; private set; } = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        Factory = new PlayOnWebApplicationFactory();
        await Factory.EnsureDatabaseCreatedAsync();
        AnonymousClient = CreateClient();

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlayOnDbContext>();

        db.Users.AddRange(
            CreateUser(RegularUserId, "player@example.test", "Player"),
            CreateUser(AdministratorUserId, "admin@example.test", "Administrator"),
            CreateUser(ThirdUserId, "third@example.test", "Third Player"));
        await db.SaveChangesAsync();
    }

    [TestCleanup]
    public void Cleanup()
    {
        AnonymousClient.Dispose();
        Factory.Dispose();
    }

    protected HttpClient CreateAuthenticatedClient(Guid? userId = null, string? role = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", (userId ?? RegularUserId).ToString());
        if (!string.IsNullOrWhiteSpace(role))
        {
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
        }
        return client;
    }

    private HttpClient CreateClient() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    protected async Task<T> WithDbAsync<T>(Func<PlayOnDbContext, Task<T>> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<PlayOnDbContext>());
    }

    protected async Task WithDbAsync(Func<PlayOnDbContext, Task> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<PlayOnDbContext>());
    }

    protected static DataModels.ApplicationUser CreateUser(Guid id, string email, string displayName) => new()
    {
        Id = id,
        UserName = email,
        NormalizedUserName = email.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        EmailConfirmed = true,
        SecurityStamp = id.ToString(),
        FullName = displayName,
        DisplayName = displayName,
        City = "Svishtov",
        JoinDate = new DateOnly(2026, 1, 1),
        IsActive = true,
        MatchesPlayed = 0
    };

    protected async Task<Guid> SeedMatchAsync(
        Guid organiserId,
        int minPlayers = 2,
        int maxPlayers = 4,
        MatchStatus status = MatchStatus.Open,
        bool addOrganiserAsParticipant = true,
        int daysFromToday = 10,
        bool addRegularParticipant = false,
        ParticipantStatus organiserParticipantStatus = ParticipantStatus.Joined,
        ParticipantStatus regularParticipantStatus = ParticipantStatus.Joined)
    {
        var matchId = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            var sport = new DataModels.Sport
            {
                Id = Guid.NewGuid(),
                Name = $"Football-{Guid.NewGuid():N}"[..18],
                Icon = SportIcon.TrophyDefault,
                DefaultMinPlayers = 2,
                DefaultMaxPlayers = 10
            };
            var court = new DataModels.Court
            {
                Id = Guid.NewGuid(),
                Name = "Court A",
                Surface = Surface.Grass,
                Capacity = 12,
                HourlyPrice = 20m
            };
            var venue = new DataModels.Venue
            {
                Id = Guid.NewGuid(),
                Name = "PlayOn Arena",
                Address = "1 Sports Street",
                City = "Svishtov",
                Latitude = 43.6188m,
                Longitude = 25.3500m,
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(daysFromToday)),
                StartsAt = new TimeOnly(18, 0),
                OpensAt = new TimeOnly(8, 0),
                ClosesAt = new TimeOnly(23, 0),
                IsDeleted = false
            };
            var courtSport = new DataModels.CourtSport
            {
                CourtId = court.Id,
                SportId = sport.Id,
                Court = court,
                Sport = sport
            };
            var match = new DataModels.Match
            {
                Id = matchId,
                OrganiserId = organiserId,
                Title = "Integration test football match",
                Description = "Seeded for an integration test",
                DurationMinutes = 60,
                MinPlayers = minPlayers,
                MaxPlayers = maxPlayers,
                MinSkill = SkillLevel.Beginner,
                MaxSkill = SkillLevel.Advanced,
                PricePerPlayer = 5m,
                Status = status,
                IsDeleted = false,
                RowVersion = [1]
            };
            var gameEvent = new DataModels.Event
            {
                MatchId = match.Id,
                Match = match,
                SportId = sport.Id,
                Sport = sport,
                CourtId = court.Id,
                Court = court,
                VenueId = venue.Id,
                Venue = venue,
                CourtSport = courtSport
            };
            match.Event = gameEvent;
            venue.Event = gameEvent;
            courtSport.Events.Add(gameEvent);

            db.Sports.Add(sport);
            db.Courts.Add(court);
            db.Venues.Add(venue);
            db.CourtSports.Add(courtSport);
            db.Matches.Add(match);

            if (addOrganiserAsParticipant)
            {
                db.MatchParticipants.Add(new DataModels.MatchParticipant
                {
                    MatchId = match.Id,
                    UserId = organiserId,
                    Status = organiserParticipantStatus,
                    JoinedOn = DateTime.Now,
                    StatusChangedOn = DateTime.Now,
                    IsLateCancel = false
                });
            }

            if (addRegularParticipant)
            {
                db.MatchParticipants.Add(new DataModels.MatchParticipant
                {
                    MatchId = match.Id,
                    UserId = RegularUserId,
                    Status = regularParticipantStatus,
                    JoinedOn = DateTime.Now,
                    StatusChangedOn = DateTime.Now,
                    IsLateCancel = false
                });
            }

            await db.SaveChangesAsync();
        });
        return matchId;
    }

    protected static async Task<string> GetAntiForgeryTokenAsync(HttpClient client, string getPath)
    {
        var response = await client.GetAsync(getPath);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var input = Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase)
            .Cast<RegexMatch>()
            .FirstOrDefault(match => Regex.IsMatch(match.Value,
                "name\\s*=\\s*['\\\"]__RequestVerificationToken['\\\"]", RegexOptions.IgnoreCase));
        Assert.IsNotNull(input, "The page did not render an anti-forgery token.");
        var value = Regex.Match(input.Value, "value\\s*=\\s*['\\\"]([^'\\\"]+)['\\\"]", RegexOptions.IgnoreCase);
        Assert.IsTrue(value.Success, "The anti-forgery input did not contain a value.");
        return WebUtility.HtmlDecode(value.Groups[1].Value);
    }

    protected static async Task<HttpResponseMessage> PostFormWithTokenAsync(
        HttpClient client, string getPath, string postPath, IDictionary<string, string> values)
    {
        var token = await GetAntiForgeryTokenAsync(client, getPath);
        var form = new Dictionary<string, string>(values)
        {
            ["__RequestVerificationToken"] = token
        };
        return await client.PostAsync(postPath, new FormUrlEncodedContent(form));
    }

    protected static DataModels.Sport CreateSport(string name = "Football") => new()
    {
        Name = name,
        Icon = SportIcon.TrophyDefault,
        DefaultMinPlayers = 2,
        DefaultMaxPlayers = 10
    };

    protected static DataModels.Notification CreateNotification(Guid userId, string message, bool isRead = false) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Type = NotificationType.MatchConfirmed,
        Message = message,
        IsRead = isRead,
        CreatedOn = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc)
    };
}
