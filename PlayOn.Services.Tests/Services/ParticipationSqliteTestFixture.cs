using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Data.RepositoryContract;
using PlayOn.Data.RepositoryImplementation;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.ResponseModels;
using PlayOn.Services.Tests.Substitutes;
using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using Match = PlayOn.Data.Models.Match;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides test support for ParticipationSqliteTestFixture.</summary>
public sealed class ParticipationSqliteTestFixture : IDisposable
{
    private readonly IServiceScope scope;
    private readonly Mock<IRepository<Match>> matchRepository;

    /// <summary>Gets or sets DbContext.</summary>
    public PlayOnDbContext DbContext { get; }
    /// <summary>Gets or sets Database.</summary>
    public SqliteParticipationDatabase Database { get; }
    /// <summary>Gets or sets Clock.</summary>
    public TestTimeProvider Clock { get; }
    /// <summary>Gets or sets Organiser.</summary>
    public ApplicationUser Organiser { get; } = TestData.NewUser("Organiser");
    /// <summary>Gets or sets Player.</summary>
    public ApplicationUser Player { get; } = TestData.NewUser("Player");
    /// <summary>Provides AddDays behavior.</summary>
    public static DateOnly FutureDate => TestData.Today.AddDays(10);

    /// <summary>Initializes a new instance of ParticipationSqliteTestFixture.</summary>
    public ParticipationSqliteTestFixture(IServiceProvider serviceProvider, Mock<IRepository<Match>> matchRepository)
    {
        scope = serviceProvider.CreateScope();
        DbContext = scope.ServiceProvider.GetRequiredService<PlayOnDbContext>();
        DbContext.Database.EnsureCreated();
        Clock = scope.ServiceProvider.GetRequiredService<TestTimeProvider>();
        Database = new SqliteParticipationDatabase(DbContext);
        DbContext.Users.AddRange(Organiser, Player);
        DbContext.SaveChanges();
        this.matchRepository = matchRepository;
        ConfigureMatchRepository(new Repository<Match>(DbContext));
    }

    /// <summary>Provides ConfigureDatabase behavior.</summary>
    public static void ConfigureDatabase(IServiceCollection services)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        services.AddSingleton<DbConnection>(connection);
        services.AddDbContext<PlayOnDbContextExtended>(options => options.UseSqlite(connection),
            contextLifetime: ServiceLifetime.Scoped, optionsLifetime: ServiceLifetime.Singleton);
        services.AddScoped<PlayOnDbContext>(provider => provider.GetRequiredService<PlayOnDbContextExtended>());
    }

    /// <summary>Provides RegisterRepositories behavior.</summary>
    public static void RegisterRepositories(IServiceCollection services, Mock<IRepository<Match>> matchRepository)
    {
        services.RemoveAll(typeof(IRepository<>));
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IRepository<Match>>(_ => matchRepository.Object);
    }

    /// <summary>Resolves a service from the fixture scope.</summary>
    public TService ResolveService<TService>() where TService : notnull
        => scope.ServiceProvider.GetRequiredService<TService>();

    /// <summary>Provides PersistUser behavior.</summary>
    public void PersistUser(ApplicationUser user)
    {
        if (!DbContext.Users.Local.Any(x => x.Id == user.Id) && !DbContext.Users.Any(x => x.Id == user.Id))
        {
            DbContext.Users.Add(user);
            DbContext.SaveChanges();
        }
    }

    /// <summary>Provides AddMatch behavior.</summary>
    public Match AddMatch(
        DateOnly? date = null,
        TimeOnly? startsAt = null,
        MatchStatus status = MatchStatus.Open,
        ApplicationUser? organiser = null,
        Sport? sport = null,
        Court? court = null,
        string? title = null,
        string city = "Sofia",
        string? venueName = null,
        int minPlayers = 2,
        int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner,
        SkillLevel maxSkill = SkillLevel.Advanced,
        int durationMinutes = 60,
        decimal pricePerPlayer = 10m,
        bool matchDeleted = false,
        bool venueDeleted = false)
    {
        sport ??= TestData.NewSport();
        court ??= TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date ?? TestData.Today.AddDays(10), startsAt, venueName, city, isDeleted: venueDeleted);
        var match = TestData.NewMatch(
            organiser ?? Organiser, sport, court, venue, title, status, minPlayers, maxPlayers,
            minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted);
        return Database.SeedMatch(match);
    }

    /// <summary>Provides AddParticipants behavior.</summary>
    public List<MatchParticipant> AddParticipants(Match match, ParticipantStatus status, int count)
    {
        var participants = Enumerable.Range(0, count)
            .Select(_ => TestData.AddParticipant(match, TestData.NewUser(), status))
            .ToList();
        Database.SeedMatch(match);
        return participants;
    }

    /// <summary>Verifies DbUpdateWithSqlError behavior.</summary>
    public static DbUpdateException DbUpdateWithSqlError(int errorNumber)
    {
        var sqlException = SqlExceptionFactory.TryCreate(errorNumber);
        if (sqlException == null)
        {
            Assert.Inconclusive("A SqlException cannot be created with the installed version of Microsoft.Data.SqlClient.");
        }

        return new DbUpdateException("Saving the changes failed.", sqlException);
    }

    /// <summary>Verifies ParticipantOf behavior.</summary>
    public MatchParticipant? ParticipantOf(Match match, ApplicationUser user)
        => Database.Set<MatchParticipant>().Items.SingleOrDefault(x => x.MatchId == match.Id && x.UserId == user.Id);

    /// <summary>Provides AddStrike behavior.</summary>
    public void AddStrike(ApplicationUser user, DateTime changedOn, bool noShow = true)
    {
        var other = AddMatch(TestData.Today.AddDays(-30));
        TestData.AddParticipant(other, user, noShow ? ParticipantStatus.NoShow : ParticipantStatus.Cancelled,
            joinedOn: changedOn.AddDays(-1), statusChangedOn: changedOn, isLateCancel: !noShow);
        Database.SeedMatch(other);
    }

    private void ConfigureMatchRepository(Repository<Match> repository)
    {
        matchRepository.Setup(x => x.Query(It.IsAny<bool>()))
            .Returns((bool asNoTracking) => repository.Query(asNoTracking));
        matchRepository.Setup(x => x.FindAsync(It.IsAny<object[]>()))
            .Returns((object[] keys) => repository.FindAsync(keys));
        matchRepository.Setup(x => x.AddAsync(It.IsAny<Match>(), It.IsAny<CancellationToken>()))
            .Returns((Match entity, CancellationToken token) => repository.AddAsync(entity, token));
        matchRepository.Setup(x => x.AddRangeAsync(It.IsAny<IEnumerable<Match>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<Match> entities, CancellationToken token) => repository.AddRangeAsync(entities, token));
        matchRepository.Setup(x => x.Update(It.IsAny<Match>()))
            .Callback<Match>(entity =>
            {
                Database.UpdatedEntities.Add(entity);
                repository.Update(entity);
            });
        matchRepository.Setup(x => x.Remove(It.IsAny<Match>()))
            .Callback<Match>(repository.Remove);
        matchRepository.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken token) => Database.SaveChangesAsync(repository, token));
        matchRepository.Setup(x => x.ClearChangeTracker())
            .Callback(() =>
            {
                Database.ClearChangeTrackerCallCount++;
                repository.ClearChangeTracker();
            });
        matchRepository.Setup(x => x.SetOriginalPropertyValue(
                It.IsAny<Match>(), It.IsAny<Expression<Func<Match, byte[]>>>(), It.IsAny<byte[]>()))
            .Callback((Match entity, Expression<Func<Match, byte[]>> property, byte[] value) =>
                repository.SetOriginalPropertyValue(entity, property, value));
        ConfigureTransaction<ServiceResponse<JoinMatchResponseModel>>(repository);
        ConfigureTransaction<ServiceResponse<LeaveMatchResponseModel>>(repository);
    }

    private void ConfigureTransaction<TResult>(Repository<Match> repository)
    {
        matchRepository.Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<TResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((IsolationLevel isolationLevel, Func<CancellationToken, Task<TResult>> operation, CancellationToken token) =>
            {
                Database.Transactions.Add(isolationLevel);
                return repository.ExecuteInTransactionAsync(isolationLevel, operation, token);
            });
    }

    /// <summary>Provides Dispose behavior.</summary>
    public void Dispose() => scope.Dispose();
}

/// <summary>Provides test support for SqliteParticipationDatabase.</summary>
public sealed class SqliteParticipationDatabase(PlayOnDbContext dbContext)
{
    private int saveChangesCallCount;

    /// <summary>Gets or sets public.</summary>
    public int SaveChangesCallCount => saveChangesCallCount;
    /// <summary>Gets or sets ClearChangeTrackerCallCount.</summary>
    public int ClearChangeTrackerCallCount { get; set; }
    /// <summary>Gets or sets Transactions.</summary>
    public List<IsolationLevel> Transactions { get; } = [];
    /// <summary>Gets or sets UpdatedEntities.</summary>
    public List<object> UpdatedEntities { get; } = [];
    /// <summary>Gets or sets SaveChangesFailure.</summary>
    public Func<int, Exception?>? SaveChangesFailure { get; set; }

    /// <summary>Creates an entity set backed by the test database context.</summary>
    public SqliteParticipationSet<TEntity> Set<TEntity>() where TEntity : class => new(dbContext);

    /// <summary>Seeds entities and returns the participation database wrapper.</summary>
    public SqliteParticipationDatabase Seed<TEntity>(params TEntity[] entities) where TEntity : class
    {
        var autoDetectChanges = dbContext.ChangeTracker.AutoDetectChangesEnabled;
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var entity in entities)
            {
                if (dbContext.Entry(entity).State == EntityState.Detached)
                {
                    PrepareMatch(entity as Match);
                    dbContext.Add(entity);
                }
            }
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = autoDetectChanges;
        }

        dbContext.ChangeTracker.DetectChanges();
        dbContext.SaveChanges();
        return this;
    }

    /// <summary>Verifies SeedMatch behavior.</summary>
    public Match SeedMatch(Match match)
    {
        var autoDetectChanges = dbContext.ChangeTracker.AutoDetectChangesEnabled;
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            PrepareMatch(match);
            if (dbContext.Entry(match).State == EntityState.Detached)
            {
                dbContext.Matches.Add(match);
            }
            else
            {
                foreach (var participant in match.Participants)
                {
                    if (dbContext.Entry(participant).State == EntityState.Detached)
                    {
                        TrackUser(participant.User);
                        dbContext.MatchParticipants.Add(participant);
                    }
                }

                foreach (var rating in match.Ratings)
                {
                    if (dbContext.Entry(rating).State == EntityState.Detached)
                    {
                        TrackUser(rating.Rater);
                        TrackUser(rating.RatedUser);
                        dbContext.PlayerRatings.Add(rating);
                    }
                }
            }
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = autoDetectChanges;
        }

        dbContext.ChangeTracker.DetectChanges();
        dbContext.SaveChanges();
        return match;
    }

    private void TrackUser(ApplicationUser user)
    {
        if (dbContext.Entry(user).State != EntityState.Detached)
        {
            return;
        }

        if (dbContext.Users.Local.Any(x => x.Id == user.Id) || dbContext.Users.Any(x => x.Id == user.Id))
        {
            dbContext.Users.Attach(user);
        }
        else
        {
            dbContext.Users.Add(user);
        }
    }

    private void PrepareMatch(Match? match)
    {
        if (match == null)
        {
            return;
        }

        match.RowVersion ??= [1, 2, 3, 4, 5, 6, 7, 8];
        if (match.Organiser == null && match.OrganiserId == Guid.Empty)
        {
            match.Organiser = TestData.NewUser("Organiser");
            match.OrganiserId = match.Organiser.Id;
        }
    }

    /// <summary>Provides FailNextSaves behavior.</summary>
    public void FailNextSaves(int count, Func<Exception> create)
    {
        var startAfter = SaveChangesCallCount;
        SaveChangesFailure = call => call - startAfter <= count ? create() : null;
    }

    internal async Task<int> SaveChangesAsync(IRepository<Match> repository, CancellationToken cancellationToken)
    {
        var call = ++saveChangesCallCount;
        var failure = SaveChangesFailure?.Invoke(call);
        if (failure != null)
        {
            throw failure;
        }

        return await repository.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Provides test support for SqliteParticipationSet.</summary>
public sealed class SqliteParticipationSet<TEntity>(PlayOnDbContext dbContext) where TEntity : class
{
    /// <summary>Verifies ToList behavior.</summary>
    public List<TEntity> Items => dbContext.Set<TEntity>().ToList();
}
