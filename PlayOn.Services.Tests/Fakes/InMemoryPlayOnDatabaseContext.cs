using System.Data;
using Microsoft.EntityFrameworkCore;
using PlayOn.Data;

namespace PlayOn.Services.Tests.Fakes;

/// <summary>
/// Test helper wrapping an isolated EF Core in-memory <see cref="PlayOnDbContext"/> instance.
/// </summary>
public class InMemoryPlayOnDatabaseContext : IAsyncDisposable
{
    private readonly string databaseName;

    public string DatabaseName
    {
        get
        {
            return databaseName;
        }
    }

    /// <summary>
    /// Gets the EF Core context backed by the in-memory database for this test.
    /// </summary>
    public PlayOnDbContext Context { get; }

    /// <summary>
    /// Gets how many times <see cref="SaveChangesAsync"/> was invoked through this helper.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>
    /// Gets or sets a callback that returns an exception to throw on the 1-based save attempt,
    /// or <see langword="null"/> to allow the save to proceed.
    /// </summary>
    public Func<int, Exception?>? SaveChangesFailure { get; set; }

    /// <summary>
    /// Gets the isolation levels recorded for transactions started through this helper.
    /// </summary>
    public List<IsolationLevel> RecordedIsolationLevels { get; } = [];

    private InMemoryPlayOnDatabaseContext(PlayOnDbContext context, string databaseName)
    {
        Context = context;
        this.databaseName = databaseName;
    }

    /// <summary>
    /// Creates a new isolated <see cref="PlayOnDbContext"/> using <c>UseInMemoryDatabase</c>.
    /// </summary>
    /// <param name="seedAsync">Optional callback to populate initial test data before saving.</param>
    /// <returns>An initialized <see cref="InMemoryPlayOnDatabaseContext"/> instance.</returns>
    public static async Task<InMemoryPlayOnDatabaseContext> CreateAsync(Func<PlayOnDbContext, Task>? seedAsync = null)
    {
        string databaseName = $"PlayOnTests_{Guid.NewGuid():N}";

        var options = new DbContextOptionsBuilder<PlayOnDbContext>()
            .UseInMemoryDatabase(databaseName: databaseName)
            .Options;

        var context = new PlayOnDbContext(options);
        await context.Database.EnsureCreatedAsync();

        if (seedAsync != null)
        {
            await seedAsync(context);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
        }

        return new InMemoryPlayOnDatabaseContext(context, databaseName);
    }

    /// <summary>
    /// Configures the next <paramref name="count"/> save calls to throw the exception produced by <paramref name="create"/>.
    /// </summary>
    /// <param name="count">Number of subsequent save calls that should fail.</param>
    /// <param name="create">Factory creating the exception to throw.</param>
    public void FailNextSaves(int count, Func<Exception> create)
    {
        var startAfter = SaveChangesCallCount;
        SaveChangesFailure = call => call - startAfter <= count ? create() : null;
    }

    /// <summary>
    /// Saves changes to the in-memory context while honoring any configured <see cref="SaveChangesFailure"/>.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>The number of state entries written to the in-memory store.</returns>
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCallCount++;

        var failure = SaveChangesFailure?.Invoke(SaveChangesCallCount);
        if (failure is not null)
        {
            throw failure;
        }

        return await Context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Discards pending tracked changes in <see cref="Context"/>.
    /// </summary>
    public void ClearChangeTracker()
    {
        Context.ChangeTracker.Clear();
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return Context.DisposeAsync();
    }
}