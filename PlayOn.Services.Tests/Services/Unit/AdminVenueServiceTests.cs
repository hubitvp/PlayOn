using Moq;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminVenues.RequestData;
using PlayOn.Services.Tests.Substitutes;
using System.Data;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class AdminVenueServiceTests
{
    [TestMethod]
    public async Task GetForEditAsync_WhenIdIsEmpty_ReturnsNotFoundWithoutQueryingRepository()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 12, 4, 10, 0, 0)));

        var result = await service.GetForEditAsync(Guid.Empty);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetVenuesAsync_WhenRepositoryIsEmpty_ReturnsSuccessfulEmptyPage()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 12, 4, 10, 0, 0)));

        var result = await service.GetVenuesAsync(
            new AdminVenueQueryRequestData(),
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenIdIsEmpty_ReturnsNotFoundWithoutQueryingRepository()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.DeleteAsync(Guid.Empty);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task RestoreAsync_WhenIdIsEmpty_ReturnsNotFoundWithoutQueryingRepository()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.RestoreAsync(Guid.Empty);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetVenuesAsync_WhenRepositoryReturnsFreeBookedAndDeletedRows_AppliesSearchAndFreeFilter()
    {
        var freeVenue = ModelFactory.CreateVenue(51, name: "North Hall", city: "Plovdiv");
        var bookedVenue = ModelFactory.CreateMatch(52).Event!.Venue;
        bookedVenue.City = "Plovdiv";
        var deletedVenue = ModelFactory.CreateVenue(53, name: "Deleted Hall", city: "Plovdiv");
        deletedVenue.IsDeleted = true;

        var repository = new RepositoryMock<Venue>();
        repository.Returns(freeVenue, bookedVenue, deletedVenue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetVenuesAsync(
            new AdminVenueQueryRequestData
            {
                Search = "Plovdiv",
                Status = PlayOn.Common.Enums.VenueStatusFilter.Free
            },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.ResponseData.PageInfo.TotalItemsCount);
        var item = result.ResponseData.PageItems.Single();
        Assert.AreEqual(freeVenue.Id, item.Id);
        Assert.IsFalse(item.IsBooked);
        Assert.IsFalse(item.IsDeleted);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenRepositoryReturnsFreeVenue_ReturnsEditData()
    {
        var venue = ModelFactory.CreateVenue(54);
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetForEditAsync(venue.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(venue.Id, result.ResponseData.Id);
        Assert.IsFalse(result.ResponseData.IsBooked);
    }

    [TestMethod]
    public async Task CreateAsync_WhenSlotIsAvailable_AddsAndSavesVenue()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.CreateAsync(new AdminVenueCreateRequestData
        {
            Name = "North Hall",
            Address = "12 Main Street",
            City = "Sofia",
            Latitude = 42,
            Longitude = 23,
            Date = ModelFactory.SampleDate,
            OpensAt = new TimeOnly(7, 0),
            StartsAt = new TimeOnly(10, 0),
            ClosesAt = new TimeOnly(23, 0)
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreNotEqual(Guid.Empty, result.ResponseData);
        repository.Mock.Verify(x => x.AddAsync(
            It.Is<Venue>(venue => venue.Name == "North Hall" && venue.Date == ModelFactory.SampleDate),
            It.IsAny<CancellationToken>()), Times.Once);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenVenueExistsAndSlotIsAvailable_UpdatesAndSavesVenue()
    {
        var venue = ModelFactory.CreateVenue(55, name: "Old Hall");
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            VenueId = venue.Id,
            Name = "New Hall",
            Address = "12 Main Street",
            City = "Sofia",
            Latitude = 42,
            Longitude = 23,
            Date = venue.Date,
            OpensAt = venue.OpensAt,
            StartsAt = venue.StartsAt,
            ClosesAt = venue.ClosesAt
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("New Hall", venue.Name);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenRepositoryReturnsFreeVenue_SoftDeletesAndSavesVenue()
    {
        var venue = ModelFactory.CreateVenue(56);
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.DeleteAsync(venue.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.IsTrue(venue.IsDeleted);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task RestoreAsync_WhenRepositoryReturnsDeletedVenue_RestoresAndSavesVenue()
    {
        var venue = ModelFactory.CreateVenue(57);
        venue.IsDeleted = true;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.RestoreAsync(venue.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.IsFalse(venue.IsDeleted);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task CreateAsync_WhenRepositoryReturnsDuplicateSlot_ReturnsValidationFailure()
    {
        var existing = ModelFactory.CreateVenue(58, name: "North Hall", city: "Sofia");
        var repository = new RepositoryMock<Venue>();
        repository.Returns(existing);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.CreateAsync(new AdminVenueCreateRequestData
        {
            Name = existing.Name,
            Address = existing.Address,
            City = existing.City,
            Latitude = existing.Latitude,
            Longitude = existing.Longitude,
            Date = existing.Date,
            OpensAt = existing.OpensAt,
            StartsAt = existing.StartsAt,
            ClosesAt = existing.ClosesAt
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Venue>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenRepositoryReturnsBookedVenue_ReturnsConflict()
    {
        var venue = ModelFactory.CreateMatch(59).Event!.Venue;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.DeleteAsync(venue.Id);

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        Assert.IsFalse(venue.IsDeleted);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutAddingVenue()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.CreateAsync(new AdminVenueCreateRequestData { Name = string.Empty, Address = string.Empty, City = string.Empty });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Venue>(), It.IsAny<CancellationToken>()), Times.Never);
    }


    [TestMethod]
    public async Task UpdateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutSaving()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            Name = string.Empty,
            Address = string.Empty,
            City = string.Empty
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("latitude")]
    [DataRow("longitude")]
    [DataRow("opening-hours")]
    [DataRow("slot-outside-hours")]
    public async Task CreateAsync_WhenVenueConstraintsAreViolated_ReturnsInvalidInput(string scenario)
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 12, 4, 10, 0, 0)));
        var request = new AdminVenueCreateRequestData
        {
            Name = "Sports Hall",
            Address = "12 Main Street",
            City = "Svishtov",
            Latitude = 43,
            Longitude = 25,
            Date = new DateOnly(2026, 12, 5),
            OpensAt = new TimeOnly(8, 0),
            StartsAt = new TimeOnly(9, 0),
            ClosesAt = new TimeOnly(22, 0)
        };
        switch (scenario)
        {
            case "latitude": request.Latitude = 91; break;
            case "longitude": request.Longitude = -181; break;
            case "opening-hours": request.OpensAt = new TimeOnly(22, 0); break;
            case "slot-outside-hours": request.StartsAt = new TimeOnly(7, 0); break;
        }

        var result = await service.CreateAsync(request);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, scenario);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Venue>(), It.IsAny<CancellationToken>()), Times.Never);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetVenuesAsync_WhenSearchExceedsLimit_ReturnsValidationFailureWithoutQuerying()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.GetVenuesAsync(
            new AdminVenueQueryRequestData { Search = new string('x', 61) },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenVenueDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.GetForEditAsync(ModelFactory.Id(60));

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task CreateAsync_WhenDateIsInThePast_ReturnsValidationFailureWithoutAddingVenue()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.CreateAsync(new AdminVenueCreateRequestData
        {
            Name = "Sports Hall",
            Address = "12 Main Street",
            City = "Svishtov",
            Latitude = 43,
            Longitude = 25,
            Date = new DateOnly(2026, 10, 31),
            OpensAt = new TimeOnly(8, 0),
            StartsAt = new TimeOnly(9, 0),
            ClosesAt = new TimeOnly(22, 0)
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.AddAsync(It.IsAny<Venue>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenVenueDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            VenueId = ModelFactory.Id(61),
            Name = "Sports Hall",
            Address = "12 Main Street",
            City = "Svishtov",
            Latitude = 43,
            Longitude = 25,
            Date = ModelFactory.SampleDate,
            OpensAt = new TimeOnly(8, 0),
            StartsAt = new TimeOnly(9, 0),
            ClosesAt = new TimeOnly(22, 0)
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenVenueIsDeleted_ReturnsConflictWithoutSaving()
    {
        var venue = ModelFactory.CreateVenue(62);
        venue.IsDeleted = true;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            VenueId = venue.Id,
            Name = venue.Name,
            Address = venue.Address,
            City = venue.City,
            Latitude = venue.Latitude,
            Longitude = venue.Longitude,
            Date = venue.Date,
            OpensAt = venue.OpensAt,
            StartsAt = venue.StartsAt,
            ClosesAt = venue.ClosesAt
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenMovingVenueToPastDate_ReturnsValidationFailureWithoutSaving()
    {
        var venue = ModelFactory.CreateVenue(63);
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            VenueId = venue.Id,
            Name = venue.Name,
            Address = venue.Address,
            City = venue.City,
            Latitude = venue.Latitude,
            Longitude = venue.Longitude,
            Date = new DateOnly(2026, 10, 31),
            OpensAt = venue.OpensAt,
            StartsAt = venue.StartsAt,
            ClosesAt = venue.ClosesAt
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenChangingDateOfBookedVenue_ReturnsConflictWithoutSaving()
    {
        var venue = ModelFactory.CreateMatch(64).Event!.Venue;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            VenueId = venue.Id,
            Name = venue.Name,
            Address = venue.Address,
            City = venue.City,
            Latitude = venue.Latitude,
            Longitude = venue.Longitude,
            Date = venue.Date.AddDays(1),
            OpensAt = venue.OpensAt,
            StartsAt = venue.StartsAt,
            ClosesAt = venue.ClosesAt
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenVenueDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.DeleteAsync(ModelFactory.Id(65));

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenVenueIsAlreadyDeleted_ReturnsSuccessWithoutSaving()
    {
        var venue = ModelFactory.CreateVenue(66);
        venue.IsDeleted = true;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.DeleteAsync(venue.Id);

        Assert.IsTrue(result.IsSuccess);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task RestoreAsync_WhenVenueDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.RestoreAsync(ModelFactory.Id(67));

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task RestoreAsync_WhenVenueIsNotDeleted_ReturnsSuccessWithoutSaving()
    {
        var venue = ModelFactory.CreateVenue(68);
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new AdminVenueService(repository.Mock.Object, TimeProvider.System);

        var result = await service.RestoreAsync(venue.Id);

        Assert.IsTrue(result.IsSuccess);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(PlayOn.Common.Enums.VenueStatusFilter.Booked)]
    [DataRow(PlayOn.Common.Enums.VenueStatusFilter.Deleted)]
    public async Task GetVenuesAsync_WhenFilteringBookedOrDeleted_ReturnsOnlyMatchingRows(PlayOn.Common.Enums.VenueStatusFilter status)
    {
        var freeVenue = ModelFactory.CreateVenue(69, name: "Free Hall");
        var bookedVenue = ModelFactory.CreateMatch(70).Event!.Venue;
        var deletedVenue = ModelFactory.CreateVenue(71, name: "Deleted Hall");
        deletedVenue.IsDeleted = true;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(freeVenue, bookedVenue, deletedVenue);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetVenuesAsync(
            new AdminVenueQueryRequestData { Status = status },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        var item = result.ResponseData.PageItems.Single();
        Assert.AreEqual(status == PlayOn.Common.Enums.VenueStatusFilter.Booked ? bookedVenue.Id : deletedVenue.Id, item.Id);
        Assert.AreEqual(status == PlayOn.Common.Enums.VenueStatusFilter.Booked, item.IsBooked);
        Assert.AreEqual(status == PlayOn.Common.Enums.VenueStatusFilter.Deleted, item.IsDeleted);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenAnotherVenueHasSameSlot_ReturnsValidationFailureWithoutSaving()
    {
        var venue = ModelFactory.CreateVenue(72, name: "Sports Hall");
        var duplicate = ModelFactory.CreateVenue(73, name: venue.Name);
        duplicate.City = venue.City;
        duplicate.Date = venue.Date;
        duplicate.StartsAt = venue.StartsAt;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue, duplicate);
        var service = new AdminVenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.UpdateAsync(new AdminVenueUpdateRequestData
        {
            VenueId = venue.Id,
            Name = venue.Name,
            Address = venue.Address,
            City = venue.City,
            Latitude = venue.Latitude,
            Longitude = venue.Longitude,
            Date = venue.Date,
            OpensAt = venue.OpensAt,
            StartsAt = venue.StartsAt,
            ClosesAt = venue.ClosesAt
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
