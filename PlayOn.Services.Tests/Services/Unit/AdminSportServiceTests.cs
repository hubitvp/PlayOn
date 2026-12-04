using Moq;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminSports.RequestData;
using PlayOn.Services.Tests.Substitutes;
using System.Data;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class AdminSportServiceTests
{
    [TestMethod]
    public async Task GetForEditAsync_WhenIdIsEmpty_ReturnsNotFoundWithoutQueryingRepository()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.GetForEditAsync(Guid.Empty);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSportsAsync_WhenRepositoryIsEmpty_ReturnsSuccessfulEmptyPage()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.GetSportsAsync(new AdminSportQueryRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task CreateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutAddingSport()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.CreateAsync(new AdminSportCreateRequestData { Name = string.Empty });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Sport>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenSportDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.UpdateAsync(new AdminSportUpdateRequestData { SportId = Guid.NewGuid(), Name = "Tennis", DefaultMinPlayers = 2, DefaultMaxPlayers = 4 });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenSportDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.DeleteAsync(Guid.NewGuid());

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Remove(It.IsAny<Sport>()), Times.Never);
    }

    [TestMethod]
    [DataRow("player-count-order")]
    [DataRow("trimmed-name")]
    public async Task CreateAsync_WhenSportBusinessRuleIsViolated_ReturnsInvalidInput(string scenario)
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);
        var request = new AdminSportCreateRequestData
        {
            Name = "Tennis",
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4
        };
        if (scenario == "player-count-order") request.DefaultMinPlayers = 5;
        if (scenario == "trimmed-name") request.Name = "  x  ";

        var result = await service.CreateAsync(request);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, scenario);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Sport>(), It.IsAny<CancellationToken>()), Times.Never);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSportsAsync_WhenRepositoryReturnsSports_FiltersAndMapsResults()
    {
        var football = ModelFactory.CreateSport(111, name: "Football");
        var tennis = ModelFactory.CreateSport(112, name: "Tennis");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(football, tennis);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.GetSportsAsync(
            new AdminSportQueryRequestData { Search = "Ten" },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.ResponseData.PageInfo.TotalItemsCount);
        Assert.AreEqual(tennis.Id, result.ResponseData.PageItems.Single().Id);
        Assert.AreEqual("Tennis", result.ResponseData.PageItems.Single().Name);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenRepositoryReturnsSport_ReturnsEditData()
    {
        var sport = ModelFactory.CreateSport(113, name: "Tennis");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(sport);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.GetForEditAsync(sport.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(sport.Id, result.ResponseData.Id);
        Assert.AreEqual(sport.Name, result.ResponseData.Name);
    }

    [TestMethod]
    public async Task CreateAsync_WhenNameIsAvailable_AddsAndSavesSport()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.CreateAsync(new AdminSportCreateRequestData
        {
            Name = "  Padel  ",
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreNotEqual(Guid.Empty, result.ResponseData);
        repository.Mock.Verify(x => x.AddAsync(
            It.Is<Sport>(sport => sport.Name == "Padel"
                && sport.DefaultMinPlayers == 2
                && sport.DefaultMaxPlayers == 4),
            It.IsAny<CancellationToken>()), Times.Once);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenSportExistsAndNameIsAvailable_UpdatesAndSavesSport()
    {
        var sport = ModelFactory.CreateSport(114, name: "Tennis");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(sport);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.UpdateAsync(new AdminSportUpdateRequestData
        {
            SportId = sport.Id,
            Name = "  Padel  ",
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("Padel", sport.Name);
        Assert.AreEqual(4, sport.DefaultMaxPlayers);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenSportIsNotReferenced_RemovesAndSavesSport()
    {
        var sport = ModelFactory.CreateSport(115, name: "Unused sport");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(sport);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.DeleteAsync(sport.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(sport.Id, result.ResponseData);
        repository.Mock.Verify(x => x.Remove(sport), Times.Once);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task CreateAsync_WhenRepositoryReturnsSameName_ReturnsDuplicateFailure()
    {
        var existing = ModelFactory.CreateSport(116, name: "Tennis");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(existing);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.CreateAsync(new AdminSportCreateRequestData
        {
            Name = " Tennis ",
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Sport>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenAnotherRepositoryRowHasRequestedName_ReturnsDuplicateFailure()
    {
        var sport = ModelFactory.CreateSport(117, name: "Football");
        var otherSport = ModelFactory.CreateSport(118, name: "Tennis");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(sport, otherSport);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.UpdateAsync(new AdminSportUpdateRequestData
        {
            SportId = sport.Id,
            Name = "Tennis",
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Football", sport.Name);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenRepositoryReturnsReferencedSport_ReturnsConflict()
    {
        var sport = ModelFactory.CreateSport(119, name: "In-use sport");
        sport.Preferences.Add(new SportPreference());
        var repository = new RepositoryMock<Sport>();
        repository.Returns(sport);
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.DeleteAsync(sport.Id);

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        repository.Mock.Verify(x => x.Remove(It.IsAny<Sport>()), Times.Never);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSportsAsync_WhenSearchExceedsLimit_ReturnsValidationFailureWithoutQuerying()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.GetSportsAsync(
            new AdminSportQueryRequestData { Search = new string('x', 61) },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenSportDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.GetForEditAsync(Guid.NewGuid());

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutQuerying()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.UpdateAsync(new AdminSportUpdateRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenIdIsEmpty_ReturnsNotFoundWithoutQuerying()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new AdminSportService(repository.Mock.Object);

        var result = await service.DeleteAsync(Guid.Empty);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }
}
