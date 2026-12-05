using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using MockQueryable;
using Moq;
using PlayOn.Data.RepositoryContract;

namespace PlayOn.Services.Tests.Substitutes;

internal sealed class RepositoryMock<TEntity> where TEntity : class
{
    private readonly List<TEntity> entities;

    private List<TEntity> databaseSnapshots = new();

    private Exception? saveException;

    private bool simulateDatabaseSnapshots;

    public RepositoryMock(IEnumerable<TEntity>? entities = null)
    {
        this.entities = entities?.ToList() ?? new List<TEntity>();
        Mock.Setup(x => x.Query(It.IsAny<bool>()))
            .Returns((bool asNoTracking) => GetQuery(asNoTracking));
        Mock.Setup(x => x.FindAsync(It.IsAny<object[]>()))
            .Returns((object[] _) => new ValueTask<TEntity?>((TEntity?)null));
        Mock.Setup(x => x.AddAsync(It.IsAny<TEntity>(), It.IsAny<CancellationToken>()))
            .Callback<TEntity, CancellationToken>((entity, _) =>
            {
                Added.Add(entity);
                this.entities.Add(entity);
            })
            .Returns(Task.CompletedTask);
        Mock.Setup(x => x.AddRangeAsync(It.IsAny<IEnumerable<TEntity>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<TEntity>, CancellationToken>((items, _) =>
            {
                var added = items.ToList();
                Added.AddRange(added);
                this.entities.AddRange(added);
            })
            .Returns(Task.CompletedTask);
        Mock.Setup(x => x.Remove(It.IsAny<TEntity>()))
            .Callback<TEntity>(entity =>
            {
                Removed.Add(entity);
                this.entities.Remove(entity);
            });
        Mock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns<CancellationToken>(_ => SaveChangesAsync());
        Mock.Setup(x => x.ClearChangeTracker())
            .Callback(() => ClearChangeTrackerCount++);
    }

    public Mock<IRepository<TEntity>> Mock { get; } = new();

    public IRepository<TEntity> Object => Mock.Object;

    public List<TEntity> Added { get; } = new();

    public List<TEntity> Removed { get; } = new();

    public int SaveCount { get; private set; }

    public int TransactionCount { get; private set; }

    public int ClearChangeTrackerCount { get; private set; }

    public void Returns(params TEntity[] entities)
    {
        this.entities.Clear();
        this.entities.AddRange(entities);
        UpdateDatabaseSnapshots();
    }

    public void ReturnsQuery(IQueryable<TEntity> query)
        => Returns(query.ToArray());

    public void SimulateDatabaseSnapshots()
    {
        simulateDatabaseSnapshots = true;
        UpdateDatabaseSnapshots();
    }

    public void ReturnsFind(TEntity? entity)
        => Mock.Setup(x => x.FindAsync(It.IsAny<object[]>()))
            .Returns((object[] _) => new ValueTask<TEntity?>(entity));

    public void ThrowOnSave(Exception exception)
        => saveException = exception;

    public void PassThroughTransactions<TResult>(Func<int, Exception?>? exceptionForAttempt = null)
    {
        var attempt = 0;
        Mock.Setup(x => x.ExecuteInTransactionAsync<TResult>(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<TResult>>>(),
                It.IsAny<CancellationToken>()))
            .Returns(async (
                IsolationLevel _,
                Func<CancellationToken, Task<TResult>> operation,
                CancellationToken cancellationToken) =>
            {
                TransactionCount++;
                var exception = exceptionForAttempt?.Invoke(attempt++);
                if (exception is not null)
                {
                    throw exception;
                }

                return await operation(cancellationToken);
            });
    }

    public void VerifyOriginalValueSet(byte[] expected)
    {
        Mock.Verify(x => x.SetOriginalPropertyValue(
                It.IsAny<TEntity>(),
                It.IsAny<Expression<Func<TEntity, byte[]>>>(),
                It.Is<byte[]>(value => value.SequenceEqual(expected))),
            Times.Once);
    }

    private IQueryable<TEntity> GetQuery(bool asNoTracking)
    {
        var source = simulateDatabaseSnapshots && asNoTracking ? databaseSnapshots : entities;
        return source.ToList().BuildMock();
    }

    private void UpdateDatabaseSnapshots()
        => databaseSnapshots = entities.Select(CloneEntity).ToList();

    private static TEntity CloneEntity(TEntity entity)
        => (TEntity)typeof(object)
            .GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(entity, null)!;

    private Task<int> SaveChangesAsync()
    {
        SaveCount++;
        if (saveException is not null)
        {
            throw saveException;
        }

        UpdateDatabaseSnapshots();
        return Task.FromResult(1);
    }
}
