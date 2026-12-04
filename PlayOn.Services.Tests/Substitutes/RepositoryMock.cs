using MockQueryable;
using Moq;
using PlayOn.Data.RepositoryContract;

namespace PlayOn.Services.Tests.Substitutes;

/// <summary>
/// Creates a fresh, fully mocked repository for an individual test.
/// Query results are backed by MockQueryable's asynchronous in-memory provider;
/// no EF Core context or database provider is created.
/// </summary>
internal sealed class RepositoryMock<TEntity> where TEntity : class
{
    public Mock<IRepository<TEntity>> Mock { get; } = new();

    public RepositoryMock()
    {
        Mock.Setup(x => x.Query(It.IsAny<bool>()))
            .Returns(Array.Empty<TEntity>().BuildMock());

        Mock.Setup(x => x.FindAsync(It.IsAny<object[]>()))
            .Returns((object[] _) => new ValueTask<TEntity?>((TEntity?)null));

        Mock.Setup(x => x.AddAsync(It.IsAny<TEntity>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        Mock.Setup(x => x.AddRangeAsync(It.IsAny<IEnumerable<TEntity>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        Mock.Setup(x => x.Update(It.IsAny<TEntity>()));
        Mock.Setup(x => x.Remove(It.IsAny<TEntity>()));
        Mock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        Mock.Setup(x => x.ClearChangeTracker());
    }

    public void Returns(params TEntity[] entities)
    {
        var query = entities.BuildMock();
        Mock.Setup(x => x.Query(It.IsAny<bool>())).Returns(query);
    }

    public void ReturnsQuery(IQueryable<TEntity> query)
    {
        Mock.Setup(x => x.Query(It.IsAny<bool>())).Returns(query.ToList().BuildMock());
    }

    public void ReturnsFind(TEntity? entity)
    {
        Mock.Setup(x => x.FindAsync(It.IsAny<object[]>()))
            .Returns((object[] _) => new ValueTask<TEntity?>(entity));
    }
}
