using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminVenues.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for AdminVenueServiceTests.</summary>
[TestClass]
public sealed class AdminVenueServiceTests : PlayOnServiceTest
{
    private static async Task<(PlayOnDbContext DbContext, IAdminVenueService AdminVenueService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var adminVenueService = serviceProvider.GetRequiredService<IAdminVenueService>();
        return (dbContext, adminVenueService);
    }

    private static AdminVenueCreateRequestData ValidCreate() => new()
    {
        Name = "Sports Hall",
        Address = "10 Park Road",
        City = "Sofia",
        Latitude = 42.69m,
        Longitude = 23.32m,
        Date = TestData.Today.AddDays(10),
        StartsAt = new TimeOnly(18, 0),
        OpensAt = new TimeOnly(8, 0),
        ClosesAt = new TimeOnly(23, 0)
    };

    private static AdminVenueUpdateRequestData ValidUpdate(Venue venue) => new()
    {
        VenueId = venue.Id,
        Name = venue.Name,
        Address = venue.Address,
        City = venue.City,
        Latitude = venue.Latitude,
        Longitude = venue.Longitude,
        Date = venue.Date,
        StartsAt = venue.StartsAt,
        OpensAt = venue.OpensAt,
        ClosesAt = venue.ClosesAt
    };

    private Venue AddVenue(
        PlayOnDbContext dbContext,
        DateOnly? date = null,
        string? name = null,
        string city = "Sofia",
        string? address = null,
        bool isDeleted = false,
        TimeOnly? startsAt = null)
    {
        var venue = TestData.NewVenue(date, startsAt, name, city, address, isDeleted);
        dbContext.Venues.Add(venue);
        dbContext.SaveChanges();
        return venue;
    }

    private Venue AddBookedVenue(PlayOnDbContext dbContext, DateOnly? date = null, string? name = null, bool isDeleted = false)
    {
        var sport = TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date, name: name, isDeleted: isDeleted);
        var match = TestData.NewMatch(TestData.NewUser(), sport, court, venue, title: "Booked match");
        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
        return venue;
    }

    // ---------------- GetVenuesAsync ----------------

    /// <summary>Verifies GetVenuesAsync NullQuery Throws behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_NullQuery_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => adminVenueService.GetVenuesAsync(null!, new PageRequestData()));
    }

    /// <summary>Verifies GetVenuesAsync TooLongSearch IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_TooLongSearch_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var query = new AdminVenueQueryRequestData { Search = new string('a', MatchRules.SearchTermMaxLength + 1) };

        var response = await adminVenueService.GetVenuesAsync(query, new PageRequestData());

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies GetVenuesAsync UndefinedStatusFilter IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_UndefinedStatusFilter_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var query = new AdminVenueQueryRequestData { Status = (VenueStatusFilter)99 };

        var response = await adminVenueService.GetVenuesAsync(query, new PageRequestData());

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies GetVenuesAsync OrdersByDateThenStartTimeThenName behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_OrdersByDateThenStartTimeThenName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var c = AddVenue(dbContext, TestData.Today.AddDays(5), "C", startsAt: new TimeOnly(10, 0));
        var b = AddVenue(dbContext, TestData.Today.AddDays(5), "B", startsAt: new TimeOnly(18, 0));
        var a = AddVenue(dbContext, TestData.Today.AddDays(5), "A", startsAt: new TimeOnly(18, 0));
        var first = AddVenue(dbContext, TestData.Today.AddDays(2), "Z");

        var response = await adminVenueService.GetVenuesAsync(new AdminVenueQueryRequestData(), new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { first.Id, c.Id, a.Id, b.Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
    }

    /// <summary>Verifies GetVenuesAsync SearchMatchesNameCityOrAddress behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_SearchMatchesNameCityOrAddress()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        AddVenue(dbContext, name: "Arena", city: "Sofia", address: "1 Main Street");
        AddVenue(dbContext, name: "Hall", city: "Arenburg", address: "2 Side Street");
        AddVenue(dbContext, name: "Court", city: "Varna", address: "3 Arena Road");
        AddVenue(dbContext, name: "Gym", city: "Plovdiv", address: "4 Park Road");

        var response = await adminVenueService.GetVenuesAsync(
            new AdminVenueQueryRequestData { Search = " Aren " }, new PageRequestData());

        CollectionAssert.AreEquivalent(
            new[] { "Arena", "Hall", "Court" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
    }

    /// <summary>Verifies GetVenuesAsync StatusFilter SelectsFreeBookedAndDeletedVenues behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_StatusFilter_SelectsFreeBookedAndDeletedVenues()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var free = AddVenue(dbContext, name: "Free");
        var booked = AddBookedVenue(dbContext, name: "Booked");
        var deletedFree = AddVenue(dbContext, name: "Deleted free", isDeleted: true);
        var deletedBooked = AddBookedVenue(dbContext, name: "Deleted booked", isDeleted: true);

        async Task<List<Guid>> Ids(VenueStatusFilter status)
        {
            var response = await adminVenueService.GetVenuesAsync(
                new AdminVenueQueryRequestData { Status = status }, new PageRequestData());
            return response.ResponseData.PageItems.Select(x => x.Id).ToList();
        }

        CollectionAssert.AreEquivalent(new[] { free.Id }, await Ids(VenueStatusFilter.Free));
        CollectionAssert.AreEquivalent(new[] { booked.Id }, await Ids(VenueStatusFilter.Booked));
        CollectionAssert.AreEquivalent(new[] { deletedFree.Id, deletedBooked.Id }, await Ids(VenueStatusFilter.Deleted));
        CollectionAssert.AreEquivalent(
            new[] { free.Id, booked.Id, deletedFree.Id, deletedBooked.Id },
            await Ids(VenueStatusFilter.All));
    }

    /// <summary>Verifies GetVenuesAsync MapsAFreeAndABookedVenue behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_MapsAFreeAndABookedVenue()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var free = AddVenue(dbContext, TestData.Today.AddDays(1), "Free hall", "Plovdiv", "9 Free Street");
        var booked = AddBookedVenue(dbContext, TestData.Today.AddDays(2), "Booked hall");

        var response = await adminVenueService.GetVenuesAsync(new AdminVenueQueryRequestData(), new PageRequestData());

        var freeItem = response.ResponseData.PageItems[0];
        Assert.AreEqual(free.Id, freeItem.Id);
        Assert.AreEqual("Free hall", freeItem.Name);
        Assert.AreEqual("9 Free Street", freeItem.Address);
        Assert.AreEqual("Plovdiv", freeItem.City);
        Assert.AreEqual(free.Date, freeItem.Date);
        Assert.AreEqual(free.StartsAt, freeItem.StartsAt);
        Assert.AreEqual(free.OpensAt, freeItem.OpensAt);
        Assert.AreEqual(free.ClosesAt, freeItem.ClosesAt);
        Assert.IsFalse(freeItem.IsBooked);
        Assert.IsFalse(freeItem.IsDeleted);
        Assert.IsNull(freeItem.MatchTitle);

        var bookedItem = response.ResponseData.PageItems[1];
        Assert.AreEqual(booked.Id, bookedItem.Id);
        Assert.IsTrue(bookedItem.IsBooked);
        Assert.AreEqual("Booked match", bookedItem.MatchTitle);
    }

    /// <summary>Verifies GetVenuesAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetVenuesAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        for (var i = 1; i <= 5; i++)
        {
            AddVenue(dbContext, TestData.Today.AddDays(i), $"Venue {i}");
        }

        var response = await adminVenueService.GetVenuesAsync(
            new AdminVenueQueryRequestData(), new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { "Venue 3", "Venue 4" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
    }

    // ---------------- GetForEditAsync ----------------

    /// <summary>Verifies GetForEditAsync EmptyOrUnknownId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_EmptyOrUnknownId_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var empty = await adminVenueService.GetForEditAsync(Guid.Empty);
        var unknown = await adminVenueService.GetForEditAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(empty, ServiceStatus.NotFound);
        ResponseAssert.HasStatus(unknown, ServiceStatus.NotFound);
    }

    /// <summary>Verifies GetForEditAsync ReturnsTheVenue behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_ReturnsTheVenue()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, TestData.Today.AddDays(3), "Arena", "Varna", "7 Sea Road");

        var response = await adminVenueService.GetForEditAsync(venue.Id);

        ResponseAssert.IsSuccess(response);
        var data = response.ResponseData;
        Assert.AreEqual(venue.Id, data.Id);
        Assert.AreEqual("Arena", data.Name);
        Assert.AreEqual("7 Sea Road", data.Address);
        Assert.AreEqual("Varna", data.City);
        Assert.AreEqual(venue.Latitude, data.Latitude);
        Assert.AreEqual(venue.Longitude, data.Longitude);
        Assert.AreEqual(venue.Date, data.Date);
        Assert.AreEqual(venue.StartsAt, data.StartsAt);
        Assert.AreEqual(venue.OpensAt, data.OpensAt);
        Assert.AreEqual(venue.ClosesAt, data.ClosesAt);
        Assert.IsFalse(data.IsBooked);
        Assert.IsFalse(data.IsDeleted);
    }

    /// <summary>Verifies GetForEditAsync ReportsWhetherTheVenueIsBookedOrDeleted behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_ReportsWhetherTheVenueIsBookedOrDeleted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var booked = AddBookedVenue(dbContext);
        var deleted = AddVenue(dbContext, isDeleted: true);

        var bookedResponse = await adminVenueService.GetForEditAsync(booked.Id);
        var deletedResponse = await adminVenueService.GetForEditAsync(deleted.Id);

        Assert.IsTrue(bookedResponse.ResponseData.IsBooked);
        Assert.IsTrue(deletedResponse.ResponseData.IsDeleted);
    }

    // ---------------- CreateAsync ----------------

    /// <summary>Provides CreateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => adminVenueService.CreateAsync(null!));
    }

    /// <summary>Provides CreateAsync OpeningAfterClosing IsInvalid behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_OpeningAfterClosing_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.OpensAt = new TimeOnly(22, 0);
        request.ClosesAt = new TimeOnly(10, 0);

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.ContainsError(response, "The venue must open before it closes.");
        Assert.AreEqual(0, await dbContext.Venues.CountAsync());
    }

    [TestMethod]
    [DataRow(7, 30)]  // before opening
    [DataRow(23, 0)]  // exactly at closing time
    /// <summary>Provides CreateAsync SlotOutsideTheOpeningHours IsInvalid behavior.</summary>
    [DataRow(23, 45)] // after closing
    public async Task CreateAsync_SlotOutsideTheOpeningHours_IsInvalid(int hour, int minute)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.StartsAt = new TimeOnly(hour, minute);

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, "The slot must start within the opening hours.", nameof(request.StartsAt));
    }

    /// <summary>Provides CreateAsync SlotAtTheOpeningTime IsValid behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_SlotAtTheOpeningTime_IsValid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.StartsAt = request.OpensAt;

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsSuccess(response);
    }

    [TestMethod]
    [DataRow("  ")]
    /// <summary>Provides CreateAsync NameTooShort IsInvalid behavior.</summary>
    [DataRow("ab")]
    public async Task CreateAsync_NameTooShort_IsInvalid(string name)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Name = name;

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Provides CreateAsync AddressAndCityTooShortAfterTrimming AreInvalid behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_AddressAndCityTooShortAfterTrimming_AreInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Address = "  1  ";
        request.City = "  S  ";

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    [TestMethod]
    [DataRow(91, 23)]
    [DataRow(-91, 23)]
    [DataRow(42, 181)]
    /// <summary>Provides CreateAsync CoordinatesOutOfRange AreInvalid behavior.</summary>
    [DataRow(42, -181)]
    public async Task CreateAsync_CoordinatesOutOfRange_AreInvalid(int latitude, int longitude)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Latitude = latitude;
        request.Longitude = longitude;

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Provides CreateAsync DateInThePast IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_DateInThePast_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Date = TestData.Today.AddDays(-1);

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, ValidationMessages.DateInPast, nameof(request.Date));
        Assert.AreEqual(0, await dbContext.Venues.CountAsync());
    }

    /// <summary>Provides CreateAsync DateToday IsAllowed behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_DateToday_IsAllowed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Date = TestData.Today;

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsSuccess(response);
    }

    /// <summary>Provides CreateAsync UsesTheDateOfTheClock behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_UsesTheDateOfTheClock()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Date = TestData.Today;
        scope.ServiceProvider.GetRequiredService<TestTimeProvider>().Advance(TimeSpan.FromDays(1));

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, ValidationMessages.DateInPast);
    }

    /// <summary>Provides CreateAsync SameSlotAlreadyExists IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_SameSlotAlreadyExists_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        AddVenue(dbContext, request.Date, request.Name, request.City, startsAt: request.StartsAt);

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, AdminVenueMessages.SlotExists, nameof(request.StartsAt));
        Assert.AreEqual(1, await dbContext.Venues.CountAsync());
    }

    /// <summary>Provides CreateAsync SlotComparisonIgnoresSurroundingSpaces behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_SlotComparisonIgnoresSurroundingSpaces()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        AddVenue(dbContext, request.Date, "Sports Hall", "Sofia", startsAt: request.StartsAt);
        request.Name = "  Sports Hall  ";
        request.City = " Sofia ";

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, AdminVenueMessages.SlotExists);
    }

    /// <summary>Provides CreateAsync SameVenueAtAnotherTimeOrDate IsAllowed behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_SameVenueAtAnotherTimeOrDate_IsAllowed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        AddVenue(dbContext, request.Date, request.Name, request.City, startsAt: new TimeOnly(10, 0));
        AddVenue(dbContext, request.Date.AddDays(1), request.Name, request.City, startsAt: request.StartsAt);

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsSuccess(response);
    }

    /// <summary>Provides CreateAsync ValidRequest SavesTheVenueTrimmed behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_ValidRequest_SavesTheVenueTrimmed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidCreate();
        request.Name = "  Sports Hall ";
        request.Address = " 10 Park Road ";
        request.City = " Sofia  ";

        var response = await adminVenueService.CreateAsync(request);

        ResponseAssert.IsSuccess(response);
        var venue = await dbContext.Venues.AsNoTracking().SingleAsync();
        Assert.AreEqual(venue.Id, response.ResponseData);
        Assert.AreEqual("Sports Hall", venue.Name);
        Assert.AreEqual("10 Park Road", venue.Address);
        Assert.AreEqual("Sofia", venue.City);
        Assert.AreEqual(request.Latitude, venue.Latitude);
        Assert.AreEqual(request.Longitude, venue.Longitude);
        Assert.AreEqual(request.Date, venue.Date);
        Assert.AreEqual(request.StartsAt, venue.StartsAt);
        Assert.AreEqual(request.OpensAt, venue.OpensAt);
        Assert.AreEqual(request.ClosesAt, venue.ClosesAt);
        Assert.IsFalse(venue.IsDeleted);
    }

    // ---------------- UpdateAsync ----------------

    /// <summary>Verifies UpdateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => adminVenueService.UpdateAsync(null!));
    }

    /// <summary>Verifies UpdateAsync EmptyVenueId IsInvalid behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_EmptyVenueId_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = ValidUpdate(TestData.NewVenue());
        request.VenueId = Guid.Empty;

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsInvalid(response, "The venue is not valid.");
    }

    /// <summary>Verifies UpdateAsync InvalidFields AreRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_InvalidFields_AreRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext);
        var request = ValidUpdate(venue);
        request.OpensAt = request.ClosesAt;

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies UpdateAsync UnknownVenue ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UnknownVenue_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await adminVenueService.UpdateAsync(ValidUpdate(TestData.NewVenue()));

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies UpdateAsync DeletedVenue MustBeRestoredFirst behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_DeletedVenue_MustBeRestoredFirst()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, isDeleted: true);

        var response = await adminVenueService.UpdateAsync(ValidUpdate(venue));

        ResponseAssert.IsConflict(response, AdminVenueMessages.RestoreBeforeEditing);
    }

    /// <summary>Verifies UpdateAsync MovingTheSlotToThePast IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_MovingTheSlotToThePast_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, TestData.Today.AddDays(5));
        var request = ValidUpdate(venue);
        request.Date = TestData.Today.AddDays(-1);

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsInvalid(response, ValidationMessages.DateInPast, nameof(request.Date));
        Assert.AreEqual(venue.Date, TestData.Today.AddDays(5));
    }

    /// <summary>Verifies UpdateAsync KeepingAPastDate IsAllowed behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_KeepingAPastDate_IsAllowed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, TestData.Today.AddDays(-3), "Old name");
        var request = ValidUpdate(venue);
        request.Name = "New name";

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual("New name", venue.Name);
    }

    /// <summary>Verifies UpdateAsync ChangingTheDateOfABookedVenue IsAConflict behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ChangingTheDateOfABookedVenue_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddBookedVenue(dbContext, TestData.Today.AddDays(5));
        var request = ValidUpdate(venue);
        request.Date = TestData.Today.AddDays(6);

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsConflict(response, AdminVenueMessages.BookedCannotChange);
        Assert.AreEqual(TestData.Today.AddDays(5), venue.Date);
    }

    /// <summary>Verifies UpdateAsync ChangingTheStartTimeOfABookedVenue IsAConflict behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ChangingTheStartTimeOfABookedVenue_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddBookedVenue(dbContext);
        var request = ValidUpdate(venue);
        request.StartsAt = venue.StartsAt.AddHours(1);

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsConflict(response, AdminVenueMessages.BookedCannotChange);
    }

    /// <summary>Verifies UpdateAsync ChangingOtherDetailsOfABookedVenue IsAllowed behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ChangingOtherDetailsOfABookedVenue_IsAllowed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddBookedVenue(dbContext, name: "Old name");
        var request = ValidUpdate(venue);
        request.Name = "New name";
        request.Address = "99 New Address";

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual("New name", venue.Name);
        Assert.AreEqual("99 New Address", venue.Address);
    }

    /// <summary>Verifies UpdateAsync SlotOfAnotherVenue IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_SlotOfAnotherVenue_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var other = AddVenue(dbContext, TestData.Today.AddDays(7), "Hall", "Sofia", startsAt: new TimeOnly(19, 0));
        var venue = AddVenue(dbContext, TestData.Today.AddDays(8), "Hall", "Sofia", startsAt: new TimeOnly(19, 0));
        var request = ValidUpdate(venue);
        request.Date = other.Date;

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsInvalid(response, AdminVenueMessages.SlotExists, nameof(request.StartsAt));
        Assert.AreEqual(TestData.Today.AddDays(8), venue.Date);
    }

    /// <summary>Verifies UpdateAsync SavingTheSameSlot DoesNotConflictWithItself behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_SavingTheSameSlot_DoesNotConflictWithItself()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext);

        var response = await adminVenueService.UpdateAsync(ValidUpdate(venue));

        ResponseAssert.IsSuccess(response);
    }

    /// <summary>Verifies UpdateAsync ValidRequest UpdatesTheVenueTrimmedAndSaves behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ValidRequest_UpdatesTheVenueTrimmedAndSaves()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, TestData.Today.AddDays(5), "Old", "Sofia", "1 Old Street");
        var request = ValidUpdate(venue);
        request.Name = "  New hall ";
        request.Address = " 2 New Street ";
        request.City = " Plovdiv ";
        request.Latitude = 42.15m;
        request.Longitude = 24.75m;
        request.Date = TestData.Today.AddDays(9);
        request.StartsAt = new TimeOnly(20, 0);
        request.OpensAt = new TimeOnly(9, 0);
        request.ClosesAt = new TimeOnly(22, 0);

        var response = await adminVenueService.UpdateAsync(request);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(venue.Id, response.ResponseData);
        Assert.AreEqual("New hall", venue.Name);
        Assert.AreEqual("2 New Street", venue.Address);
        Assert.AreEqual("Plovdiv", venue.City);
        Assert.AreEqual(42.15m, venue.Latitude);
        Assert.AreEqual(24.75m, venue.Longitude);
        Assert.AreEqual(TestData.Today.AddDays(9), venue.Date);
        Assert.AreEqual(new TimeOnly(20, 0), venue.StartsAt);
        Assert.AreEqual(new TimeOnly(9, 0), venue.OpensAt);
        Assert.AreEqual(new TimeOnly(22, 0), venue.ClosesAt);
        
    }

    // ---------------- DeleteAsync / RestoreAsync ----------------

    /// <summary>Verifies DeleteAsync EmptyOrUnknownId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_EmptyOrUnknownId_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var empty = await adminVenueService.DeleteAsync(Guid.Empty);
        var unknown = await adminVenueService.DeleteAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(empty, ServiceStatus.NotFound);
        ResponseAssert.HasStatus(unknown, ServiceStatus.NotFound);
    }

    /// <summary>Verifies DeleteAsync AlreadyDeleted SucceedsWithoutSaving behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_AlreadyDeleted_SucceedsWithoutSaving()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, isDeleted: true);

        var response = await adminVenueService.DeleteAsync(venue.Id);

        ResponseAssert.IsSuccess(response);
        Assert.IsTrue(await dbContext.Venues.AsNoTracking().Where(x => x.Id == venue.Id).Select(x => x.IsDeleted).SingleAsync());
    }

    /// <summary>Verifies DeleteAsync BookedVenue IsAConflict behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_BookedVenue_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddBookedVenue(dbContext);

        var response = await adminVenueService.DeleteAsync(venue.Id);

        ResponseAssert.IsConflict(response, AdminVenueMessages.BookedCannotDelete);
        Assert.IsFalse(venue.IsDeleted);
    }

    /// <summary>Verifies DeleteAsync FreeVenue IsSoftDeleted behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_FreeVenue_IsSoftDeleted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext);

        var response = await adminVenueService.DeleteAsync(venue.Id);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(venue.Id, response.ResponseData);
        Assert.IsTrue(venue.IsDeleted);
        Assert.AreEqual(1, await dbContext.Venues.AsNoTracking().CountAsync());
        Assert.IsTrue(await dbContext.Venues.AsNoTracking().Where(x => x.Id == venue.Id).Select(x => x.IsDeleted).SingleAsync());
        
    }

    /// <summary>Verifies RestoreAsync EmptyOrUnknownId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task RestoreAsync_EmptyOrUnknownId_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var empty = await adminVenueService.RestoreAsync(Guid.Empty);
        var unknown = await adminVenueService.RestoreAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(empty, ServiceStatus.NotFound);
        ResponseAssert.HasStatus(unknown, ServiceStatus.NotFound);
    }

    /// <summary>Verifies RestoreAsync VenueThatIsNotDeleted SucceedsWithoutSaving behavior.</summary>
    [TestMethod]
    public async Task RestoreAsync_VenueThatIsNotDeleted_SucceedsWithoutSaving()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext);

        var response = await adminVenueService.RestoreAsync(venue.Id);

        ResponseAssert.IsSuccess(response);
        Assert.IsFalse(await dbContext.Venues.AsNoTracking().Where(x => x.Id == venue.Id).Select(x => x.IsDeleted).SingleAsync());
    }

    /// <summary>Verifies RestoreAsync DeletedVenue IsRestored behavior.</summary>
    [TestMethod]
    public async Task RestoreAsync_DeletedVenue_IsRestored()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminVenueService) = await CreateServicesAsync(scope.ServiceProvider);
        var venue = AddVenue(dbContext, isDeleted: true);

        var response = await adminVenueService.RestoreAsync(venue.Id);

        ResponseAssert.IsSuccess(response);
        Assert.IsFalse(await dbContext.Venues.AsNoTracking().Where(x => x.Id == venue.Id).Select(x => x.IsDeleted).SingleAsync());
        
    }
}
