using Microsoft.EntityFrameworkCore;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Data.RepositoryContract;
using PlayOn.Services.Tests.Services.Integration;
using PlayOn.Services.Tests.Substitutes;
using Match = PlayOn.Data.Models.Match;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for ParticipationServiceJoinTests.</summary>
public sealed partial class ParticipationServiceJoinTests
{
    private readonly Mock<IRepository<Match>> matchRepository = new();
    private ParticipationSqliteTestFixture fixture = null!;

    /// <summary>Provides ConfigureDatabase behavior.</summary>
    protected override void ConfigureDatabase(IServiceCollection services)
        => ParticipationSqliteTestFixture.ConfigureDatabase(services);

    /// <summary>Provides RegisterServices behavior.</summary>
    protected override void RegisterServices(IServiceCollection services)
    {
        base.RegisterServices(services);
        ParticipationSqliteTestFixture.RegisterRepositories(services, matchRepository);
    }

    /// <summary>Provides Setup behavior.</summary>
    [TestInitialize]
    public override void Setup()
    {
        base.Setup();
        fixture = new ParticipationSqliteTestFixture(ServiceProvider, matchRepository);
    }

    /// <summary>Verifies Cleanup behavior.</summary>
    [TestCleanup]
    public override async Task Cleanup()
    {
        fixture?.Dispose();
        await base.Cleanup();
    }

    private SqliteParticipationDatabase Database => fixture.Database;
    private TestTimeProvider Clock => fixture.Clock;
    private ApplicationUser Organiser => fixture.Organiser;
    private ApplicationUser Player => fixture.Player;
    private static DateOnly FutureDate => ParticipationSqliteTestFixture.FutureDate;

    private Match AddMatch(
        DateOnly? date = null, TimeOnly? startsAt = null, MatchStatus status = MatchStatus.Open,
        ApplicationUser? organiser = null, Sport? sport = null, Court? court = null, string? title = null,
        string city = "Sofia", string? venueName = null, int minPlayers = 2, int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner, SkillLevel maxSkill = SkillLevel.Advanced,
        int durationMinutes = 60, decimal pricePerPlayer = 10m, bool matchDeleted = false, bool venueDeleted = false)
        => fixture.AddMatch(date, startsAt, status, organiser, sport, court, title, city, venueName,
            minPlayers, maxPlayers, minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted, venueDeleted);

    private List<MatchParticipant> AddParticipants(Match match, ParticipantStatus status, int count)
        => fixture.AddParticipants(match, status, count);

    private MatchParticipant? ParticipantOf(Match match, ApplicationUser user)
        => fixture.ParticipantOf(match, user);

    private void AddStrike(ApplicationUser user, DateTime changedOn, bool noShow = true)
        => fixture.AddStrike(user, changedOn, noShow);

    private static DbUpdateException DbUpdateWithSqlError(int errorNumber)
        => ParticipationSqliteTestFixture.DbUpdateWithSqlError(errorNumber);
}

/// <summary>Provides tests for ParticipationServiceLeaveTests.</summary>
public sealed partial class ParticipationServiceLeaveTests
{
    private readonly Mock<IRepository<Match>> matchRepository = new();
    private ParticipationSqliteTestFixture fixture = null!;

    /// <summary>Provides ConfigureDatabase behavior.</summary>
    protected override void ConfigureDatabase(IServiceCollection services)
        => ParticipationSqliteTestFixture.ConfigureDatabase(services);

    /// <summary>Provides RegisterServices behavior.</summary>
    protected override void RegisterServices(IServiceCollection services)
    {
        base.RegisterServices(services);
        ParticipationSqliteTestFixture.RegisterRepositories(services, matchRepository);
    }

    /// <summary>Provides Setup behavior.</summary>
    [TestInitialize]
    public override void Setup()
    {
        base.Setup();
        fixture = new ParticipationSqliteTestFixture(ServiceProvider, matchRepository);
    }

    /// <summary>Verifies Cleanup behavior.</summary>
    [TestCleanup]
    public override async Task Cleanup()
    {
        fixture?.Dispose();
        await base.Cleanup();
    }

    private SqliteParticipationDatabase Database => fixture.Database;
    private TestTimeProvider Clock => fixture.Clock;
    private ApplicationUser Organiser => fixture.Organiser;
    private ApplicationUser Player => fixture.Player;
    private static DateOnly FutureDate => ParticipationSqliteTestFixture.FutureDate;

    private Match AddMatch(
        DateOnly? date = null, TimeOnly? startsAt = null, MatchStatus status = MatchStatus.Open,
        ApplicationUser? organiser = null, Sport? sport = null, Court? court = null, string? title = null,
        string city = "Sofia", string? venueName = null, int minPlayers = 2, int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner, SkillLevel maxSkill = SkillLevel.Advanced,
        int durationMinutes = 60, decimal pricePerPlayer = 10m, bool matchDeleted = false, bool venueDeleted = false)
        => fixture.AddMatch(date, startsAt, status, organiser, sport, court, title, city, venueName,
            minPlayers, maxPlayers, minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted, venueDeleted);

    private List<MatchParticipant> AddParticipants(Match match, ParticipantStatus status, int count)
        => fixture.AddParticipants(match, status, count);

    private MatchParticipant? ParticipantOf(Match match, ApplicationUser user)
        => fixture.ParticipantOf(match, user);

    private void AddStrike(ApplicationUser user, DateTime changedOn, bool noShow = true)
        => fixture.AddStrike(user, changedOn, noShow);

    private static DbUpdateException DbUpdateWithSqlError(int errorNumber)
        => ParticipationSqliteTestFixture.DbUpdateWithSqlError(errorNumber);
}

/// <summary>Provides tests for AttendanceServiceTests.</summary>
public sealed partial class AttendanceServiceTests
{
    private readonly Mock<IRepository<Match>> matchRepository = new();
    private ParticipationSqliteTestFixture fixture = null!;

    /// <summary>Provides ConfigureDatabase behavior.</summary>
    protected override void ConfigureDatabase(IServiceCollection services)
        => ParticipationSqliteTestFixture.ConfigureDatabase(services);

    /// <summary>Provides RegisterServices behavior.</summary>
    protected override void RegisterServices(IServiceCollection services)
    {
        base.RegisterServices(services);
        ParticipationSqliteTestFixture.RegisterRepositories(services, matchRepository);
    }

    /// <summary>Provides Setup behavior.</summary>
    [TestInitialize]
    public override void Setup()
    {
        base.Setup();
        fixture = new ParticipationSqliteTestFixture(ServiceProvider, matchRepository);
    }

    /// <summary>Verifies Cleanup behavior.</summary>
    [TestCleanup]
    public override async Task Cleanup()
    {
        fixture?.Dispose();
        await base.Cleanup();
    }

    private SqliteParticipationDatabase Database => fixture.Database;
    private TestTimeProvider Clock => fixture.Clock;
    private ApplicationUser Organiser => fixture.Organiser;

    private Match AddMatch(
        DateOnly? date = null, TimeOnly? startsAt = null, MatchStatus status = MatchStatus.Open,
        ApplicationUser? organiser = null, Sport? sport = null, Court? court = null, string? title = null,
        string city = "Sofia", string? venueName = null, int minPlayers = 2, int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner, SkillLevel maxSkill = SkillLevel.Advanced,
        int durationMinutes = 60, decimal pricePerPlayer = 10m, bool matchDeleted = false, bool venueDeleted = false)
        => fixture.AddMatch(date, startsAt, status, organiser, sport, court, title, city, venueName,
            minPlayers, maxPlayers, minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted, venueDeleted);

    private List<MatchParticipant> AddParticipants(Match match, ParticipantStatus status, int count)
        => fixture.AddParticipants(match, status, count);
}
