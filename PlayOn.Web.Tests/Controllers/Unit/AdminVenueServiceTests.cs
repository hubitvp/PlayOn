using Moq;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Common.EntityConstants;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminVenues.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class AdminVenueServiceTests
{
    private sealed class Fixture
    {
        public Fixture(params Venue[] venues)
        {
            Venues = new RepositoryMock<Venue>(venues);
            Sut = new AdminVenueService(Venues.Object, Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public RepositoryMock<Venue> Venues { get; }

        public AdminVenueService Sut { get; }
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    private static void Fill(AdminVenueRequestDataBase request, DateOnly date, string name = "Central Hall", string city = "Sofia")
    {
        request.Name = name;
        request.Address = "12 Main Street";
        request.City = city;
        request.Latitude = 42.6977m;
        request.Longitude = 23.3219m;
        request.Date = date;
        request.StartsAt = new TimeOnly(18, 0);
        request.OpensAt = new TimeOnly(8, 0);
        request.ClosesAt = new TimeOnly(23, 0);
    }

    private static AdminVenueCreateRequestData CreateRequest(DateOnly date, string name = "Central Hall", string city = "Sofia")
    {
        var request = new AdminVenueCreateRequestData();
        Fill(request, date, name, city);
        return request;
    }

    private static AdminVenueUpdateRequestData UpdateRequest(Guid venueId, DateOnly date, string name = "Central Hall", string city = "Sofia")
    {
        var request = new AdminVenueUpdateRequestData { VenueId = venueId };
        Fill(request, date, name, city);
        return request;
    }

    // ---------- GetVenuesAsync ----------

    [TestMethod]
    public async Task GetVenuesAsync_NullQuery_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.GetVenuesAsync(null!, Page()));
    }

    [TestMethod]
    public async Task GetVenuesAsync_SearchTermTooLong_ReturnsInvalidInputWithoutQuerying()
    {
        var f = new Fixture(TestData.NewVenue(Today()));
        var query = new AdminVenueQueryRequestData { Search = new string('x', MatchRules.SearchTermMaxLength + 1) };

        var response = await f.Sut.GetVenuesAsync(query, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        f.Venues.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetVenuesAsync_UndefinedStatusFilter_ReturnsInvalidInput()
    {
        var f = new Fixture(TestData.NewVenue(Today()));
        var query = new AdminVenueQueryRequestData { Status = (VenueStatusFilter)999 };

        var response = await f.Sut.GetVenuesAsync(query, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task GetVenuesAsync_OrdersByDateThenStartTimeThenName()
    {
        var today = Today();
        var late = TestData.NewVenue(today.AddDays(2), "A", startsAt: new TimeOnly(9, 0));
        var eveningB = TestData.NewVenue(today.AddDays(1), "B", startsAt: new TimeOnly(20, 0));
        var morningZ = TestData.NewVenue(today.AddDays(1), "Z", startsAt: new TimeOnly(8, 0));
        var morningA = TestData.NewVenue(today.AddDays(1), "A", startsAt: new TimeOnly(8, 0));
        var f = new Fixture(late, eveningB, morningZ, morningA);

        var response = await f.Sut.GetVenuesAsync(new AdminVenueQueryRequestData(), Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(
            new[] { morningA.Id, morningZ.Id, eveningB.Id, late.Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
    }

    [TestMethod]
    public async Task GetVenuesAsync_MapsBookingInformation()
    {
        var today = Today();
        var booked = new MatchScenario(today.AddDays(1), title: "Friday game", venueName: "Booked Hall");
        var free = TestData.NewVenue(today.AddDays(2), "Free Hall");
        var f = new Fixture(booked.Venue, free);

        var response = await f.Sut.GetVenuesAsync(new AdminVenueQueryRequestData(), Page());

        var items = response.ResponseData.PageItems.ToDictionary(x => x.Name);
        Assert.IsTrue(items["Booked Hall"].IsBooked);
        Assert.AreEqual("Friday game", items["Booked Hall"].MatchTitle);
        Assert.IsFalse(items["Free Hall"].IsBooked);
        Assert.IsNull(items["Free Hall"].MatchTitle);
        Assert.AreEqual(free.Address, items["Free Hall"].Address);
        Assert.AreEqual(free.OpensAt, items["Free Hall"].OpensAt);
        Assert.AreEqual(free.ClosesAt, items["Free Hall"].ClosesAt);
    }

    [TestMethod]
    public async Task GetVenuesAsync_FreeFilter_ReturnsUndeletedVenuesWithoutAMatch()
    {
        var today = Today();
        var free = TestData.NewVenue(today.AddDays(1), "Free");
        var booked = new MatchScenario(today.AddDays(1), venueName: "Booked").Venue;
        var deletedFree = TestData.NewVenue(today.AddDays(1), "Deleted free", isDeleted: true);
        var f = new Fixture(free, booked, deletedFree);

        var response = await f.Sut.GetVenuesAsync(
            new AdminVenueQueryRequestData { Status = VenueStatusFilter.Free }, Page());

        CollectionAssert.AreEqual(new[] { "Free" }, response.ResponseData.PageItems.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetVenuesAsync_BookedFilter_ReturnsUndeletedVenuesWithAMatch()
    {
        var today = Today();
        var free = TestData.NewVenue(today.AddDays(1), "Free");
        var booked = new MatchScenario(today.AddDays(1), venueName: "Booked").Venue;
        var deletedBooked = new MatchScenario(today.AddDays(1), venueName: "Deleted booked").Venue;
        deletedBooked.IsDeleted = true;
        var f = new Fixture(free, booked, deletedBooked);

        var response = await f.Sut.GetVenuesAsync(
            new AdminVenueQueryRequestData { Status = VenueStatusFilter.Booked }, Page());

        CollectionAssert.AreEqual(new[] { "Booked" }, response.ResponseData.PageItems.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetVenuesAsync_DeletedFilter_ReturnsOnlyDeletedVenues()
    {
        var today = Today();
        var free = TestData.NewVenue(today.AddDays(1), "Free");
        var deleted = TestData.NewVenue(today.AddDays(1), "Deleted", isDeleted: true);
        var f = new Fixture(free, deleted);

        var response = await f.Sut.GetVenuesAsync(
            new AdminVenueQueryRequestData { Status = VenueStatusFilter.Deleted }, Page());

        CollectionAssert.AreEqual(new[] { "Deleted" }, response.ResponseData.PageItems.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetVenuesAsync_AllFilter_ReturnsEveryVenueIncludingDeletedOnes()
    {
        var today = Today();
        var f = new Fixture(
            TestData.NewVenue(today.AddDays(1), "Free"),
            TestData.NewVenue(today.AddDays(2), "Deleted", isDeleted: true),
            new MatchScenario(today.AddDays(3), venueName: "Booked").Venue);

        var response = await f.Sut.GetVenuesAsync(
            new AdminVenueQueryRequestData { Status = VenueStatusFilter.All }, Page());

        Assert.AreEqual(3, response.ResponseData.PageItems.Count);
    }

    [TestMethod]
    [DataRow("Gym")]
    [DataRow("Plovdiv")]
    [DataRow("Elm")]
    public async Task GetVenuesAsync_SearchMatchesNameCityOrAddress(string term)
    {
        var today = Today();
        var target = TestData.NewVenue(today.AddDays(1), "City Gym", "Plovdiv");
        target.Address = "5 Elm Road";
        var other = TestData.NewVenue(today.AddDays(1), "Stadium", "Varna");
        other.Address = "9 Oak Road";
        var f = new Fixture(target, other);

        var response = await f.Sut.GetVenuesAsync(
            new AdminVenueQueryRequestData { Search = $" {term} " }, Page());

        CollectionAssert.AreEqual(new[] { target.Id }, response.ResponseData.PageItems.Select(x => x.Id).ToList());
    }

    [TestMethod]
    public async Task GetVenuesAsync_SecondPage_ReturnsTheRemainingVenues()
    {
        var today = Today();
        var venues = Enumerable.Range(1, 5)
            .Select(i => TestData.NewVenue(today.AddDays(i), $"Venue {i}"))
            .ToArray();
        var f = new Fixture(venues);

        var response = await f.Sut.GetVenuesAsync(new AdminVenueQueryRequestData(), Page(number: 2, size: 3));

        CollectionAssert.AreEqual(
            new[] { "Venue 4", "Venue 5" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------- GetForEditAsync ----------

    [TestMethod]
    public async Task GetForEditAsync_EmptyId_ReturnsNotFound()
    {
        var f = new Fixture();

        var response = await f.Sut.GetForEditAsync(Guid.Empty);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
        f.Venues.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetForEditAsync_UnknownVenue_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewVenue(Today()));

        var response = await f.Sut.GetForEditAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetForEditAsync_FreeVenue_ReturnsItsDataAsNotBooked()
    {
        var venue = TestData.NewVenue(Today().AddDays(1), "Free Hall", "Burgas", new TimeOnly(17, 30));
        venue.Latitude = 42.5m;
        venue.Longitude = 27.4m;
        var f = new Fixture(venue);

        var response = await f.Sut.GetForEditAsync(venue.Id);

        ResponseAssert.Succeeded(response);
        var model = response.ResponseData;
        Assert.AreEqual(venue.Id, model.Id);
        Assert.AreEqual("Free Hall", model.Name);
        Assert.AreEqual("Burgas", model.City);
        Assert.AreEqual(42.5m, model.Latitude);
        Assert.AreEqual(27.4m, model.Longitude);
        Assert.AreEqual(new TimeOnly(17, 30), model.StartsAt);
        Assert.IsFalse(model.IsBooked);
        Assert.IsFalse(model.IsDeleted);
    }

    [TestMethod]
    public async Task GetForEditAsync_BookedVenue_IsReportedAsBooked()
    {
        var booked = new MatchScenario(Today().AddDays(1)).Venue;
        var f = new Fixture(booked);

        var response = await f.Sut.GetForEditAsync(booked.Id);

        Assert.IsTrue(response.ResponseData.IsBooked);
    }

    // ---------- CreateAsync ----------

    [TestMethod]
    public async Task CreateAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.CreateAsync(null!));
    }

    [TestMethod]
    public async Task CreateAsync_OpeningAfterClosing_ReturnsInvalidInputAndSavesNothing()
    {
        var f = new Fixture();
        var request = CreateRequest(f.Clock.Today.AddDays(1));
        request.OpensAt = new TimeOnly(22, 0);
        request.ClosesAt = new TimeOnly(9, 0);

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_StartOutsideOpeningHours_ReturnsInvalidInput()
    {
        var f = new Fixture();
        var request = CreateRequest(f.Clock.Today.AddDays(1));
        request.StartsAt = new TimeOnly(23, 30);

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task CreateAsync_NameLongerThanAllowed_ReturnsInvalidInput()
    {
        var f = new Fixture();
        var request = CreateRequest(f.Clock.Today.AddDays(1), name: new string('x', VenueConstants.NameMaxLength + 1));

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task CreateAsync_DateInThePast_ReturnsFailureOnTheDateMember()
    {
        var f = new Fixture();
        var request = CreateRequest(f.Clock.Today.AddDays(-1));

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.DateInPast, response);
        ResponseAssert.HasErrorOnMember(nameof(AdminVenueCreateRequestData.Date), response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_SlotAlreadyExists_ReturnsFailureOnTheStartTimeMember()
    {
        var date = new TestClock().Today.AddDays(2);
        var existing = TestData.NewVenue(date, "Central Hall", "Sofia", new TimeOnly(18, 0));
        var f = new Fixture(existing);

        var response = await f.Sut.CreateAsync(CreateRequest(date, "  Central Hall ", " Sofia "));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(AdminVenueMessages.SlotExists, response);
        ResponseAssert.HasErrorOnMember(nameof(AdminVenueCreateRequestData.StartsAt), response);
        Assert.AreEqual(0, f.Venues.Added.Count);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_SameVenueAtADifferentStartTime_IsAllowed()
    {
        var date = new TestClock().Today.AddDays(2);
        var existing = TestData.NewVenue(date, "Central Hall", "Sofia", new TimeOnly(10, 0));
        var f = new Fixture(existing);

        var response = await f.Sut.CreateAsync(CreateRequest(date));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(1, f.Venues.Added.Count);
    }

    [TestMethod]
    public async Task CreateAsync_ValidRequest_AddsTheVenueWithTrimmedTextAndSavesOnce()
    {
        var f = new Fixture();
        var date = f.Clock.Today.AddDays(2);
        var request = CreateRequest(date, "  Central Hall  ", "  Sofia ");

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.Succeeded(response);
        var venue = f.Venues.Added.Single();
        Assert.AreEqual(response.ResponseData, venue.Id);
        Assert.AreEqual("Central Hall", venue.Name);
        Assert.AreEqual("Sofia", venue.City);
        Assert.AreEqual(date, venue.Date);
        Assert.AreEqual(request.StartsAt, venue.StartsAt);
        Assert.AreEqual(request.OpensAt, venue.OpensAt);
        Assert.AreEqual(request.ClosesAt, venue.ClosesAt);
        Assert.AreEqual(request.Latitude, venue.Latitude);
        Assert.AreEqual(1, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_DateOfToday_IsAllowed()
    {
        var f = new Fixture();

        var response = await f.Sut.CreateAsync(CreateRequest(f.Clock.Today));

        ResponseAssert.Succeeded(response);
    }

    // ---------- UpdateAsync ----------

    [TestMethod]
    public async Task UpdateAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.UpdateAsync(null!));
    }

    [TestMethod]
    public async Task UpdateAsync_EmptyVenueId_ReturnsInvalidInput()
    {
        var f = new Fixture();

        var response = await f.Sut.UpdateAsync(UpdateRequest(Guid.Empty, f.Clock.Today.AddDays(1)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task UpdateAsync_UnknownVenue_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewVenue(Today().AddDays(1)));

        var response = await f.Sut.UpdateAsync(UpdateRequest(Guid.NewGuid(), f.Clock.Today.AddDays(1)));

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task UpdateAsync_DeletedVenue_ReturnsConflictAskingToRestoreFirst()
    {
        var venue = TestData.NewVenue(Today().AddDays(1), isDeleted: true);
        var f = new Fixture(venue);

        var response = await f.Sut.UpdateAsync(UpdateRequest(venue.Id, venue.Date));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminVenueMessages.RestoreBeforeEditing, response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_MovingTheDateIntoThePast_ReturnsFailureOnTheDateMember()
    {
        var venue = TestData.NewVenue(Today().AddDays(3));
        var f = new Fixture(venue);

        var response = await f.Sut.UpdateAsync(UpdateRequest(venue.Id, f.Clock.Today.AddDays(-1)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.DateInPast, response);
        ResponseAssert.HasErrorOnMember(nameof(AdminVenueUpdateRequestData.Date), response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_KeepingAnAlreadyPastDate_IsNotRejectedAsPast()
    {
        var pastDate = Today().AddDays(-5);
        var venue = TestData.NewVenue(pastDate, "Old Hall");
        var f = new Fixture(venue);

        var response = await f.Sut.UpdateAsync(UpdateRequest(venue.Id, pastDate, "Renamed Hall"));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual("Renamed Hall", venue.Name);
    }

    [TestMethod]
    public async Task UpdateAsync_ChangingTheDateOfABookedVenue_ReturnsConflict()
    {
        var booked = new MatchScenario(Today().AddDays(2)).Venue;
        var f = new Fixture(booked);

        var response = await f.Sut.UpdateAsync(UpdateRequest(booked.Id, booked.Date.AddDays(1)));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminVenueMessages.BookedCannotChange, response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_ChangingTheStartTimeOfABookedVenue_ReturnsConflict()
    {
        var booked = new MatchScenario(Today().AddDays(2), new TimeOnly(18, 0)).Venue;
        var f = new Fixture(booked);
        var request = UpdateRequest(booked.Id, booked.Date);
        request.StartsAt = new TimeOnly(19, 0);

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminVenueMessages.BookedCannotChange, response);
    }

    [TestMethod]
    public async Task UpdateAsync_ChangingOnlyTheNameOfABookedVenue_IsAllowed()
    {
        var booked = new MatchScenario(Today().AddDays(2), new TimeOnly(18, 0), venueName: "Old name").Venue;
        var f = new Fixture(booked);

        var response = await f.Sut.UpdateAsync(UpdateRequest(booked.Id, booked.Date, "New name"));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual("New name", booked.Name);
        Assert.AreEqual(1, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_SlotTakenByAnotherVenue_ReturnsFailureOnTheStartTimeMember()
    {
        var date = Today().AddDays(3);
        var target = TestData.NewVenue(date.AddDays(1), "Central Hall", "Sofia", new TimeOnly(18, 0));
        var other = TestData.NewVenue(date, "Central Hall", "Sofia", new TimeOnly(18, 0));
        var f = new Fixture(target, other);

        var response = await f.Sut.UpdateAsync(UpdateRequest(target.Id, date));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(AdminVenueMessages.SlotExists, response);
        ResponseAssert.HasErrorOnMember(nameof(AdminVenueUpdateRequestData.StartsAt), response);
        Assert.AreEqual(date.AddDays(1), target.Date);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_ValidRequest_AppliesTheChangesWithTrimmedTextAndSavesOnce()
    {
        var venue = TestData.NewVenue(Today().AddDays(3), "Old", "Varna", new TimeOnly(10, 0));
        var f = new Fixture(venue);
        var newDate = f.Clock.Today.AddDays(5);
        var request = UpdateRequest(venue.Id, newDate, "  Central Hall ", "  Sofia ");

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(venue.Id, response.ResponseData);
        Assert.AreEqual("Central Hall", venue.Name);
        Assert.AreEqual("Sofia", venue.City);
        Assert.AreEqual(newDate, venue.Date);
        Assert.AreEqual(request.StartsAt, venue.StartsAt);
        Assert.AreEqual(1, f.Venues.SaveCount);
    }

    // ---------- DeleteAsync ----------

    [TestMethod]
    public async Task DeleteAsync_EmptyId_ReturnsNotFound()
    {
        var f = new Fixture();

        var response = await f.Sut.DeleteAsync(Guid.Empty);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task DeleteAsync_UnknownVenue_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewVenue(Today()));

        var response = await f.Sut.DeleteAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task DeleteAsync_AlreadyDeletedVenue_SucceedsWithoutSaving()
    {
        var venue = TestData.NewVenue(Today(), isDeleted: true);
        var f = new Fixture(venue);

        var response = await f.Sut.DeleteAsync(venue.Id);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task DeleteAsync_BookedVenue_ReturnsConflictAndKeepsTheVenue()
    {
        var booked = new MatchScenario(Today().AddDays(2)).Venue;
        var f = new Fixture(booked);

        var response = await f.Sut.DeleteAsync(booked.Id);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminVenueMessages.BookedCannotDelete, response);
        Assert.IsFalse(booked.IsDeleted);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task DeleteAsync_FreeVenue_SoftDeletesItAndSavesOnce()
    {
        var venue = TestData.NewVenue(Today().AddDays(1));
        var f = new Fixture(venue);

        var response = await f.Sut.DeleteAsync(venue.Id);

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(venue.IsDeleted);
        Assert.AreEqual(0, f.Venues.Removed.Count, "A venue is soft-deleted, never removed.");
        Assert.AreEqual(1, f.Venues.SaveCount);
    }

    // ---------- RestoreAsync ----------

    [TestMethod]
    public async Task RestoreAsync_EmptyId_ReturnsNotFound()
    {
        var f = new Fixture();

        var response = await f.Sut.RestoreAsync(Guid.Empty);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task RestoreAsync_UnknownVenue_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewVenue(Today()));

        var response = await f.Sut.RestoreAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task RestoreAsync_VenueThatIsNotDeleted_SucceedsWithoutSaving()
    {
        var venue = TestData.NewVenue(Today(), isDeleted: false);
        var f = new Fixture(venue);

        var response = await f.Sut.RestoreAsync(venue.Id);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Venues.SaveCount);
    }

    [TestMethod]
    public async Task RestoreAsync_DeletedVenue_RestoresItAndSavesOnce()
    {
        var venue = TestData.NewVenue(Today(), isDeleted: true);
        var f = new Fixture(venue);

        var response = await f.Sut.RestoreAsync(venue.Id);

        ResponseAssert.Succeeded(response);
        Assert.IsFalse(venue.IsDeleted);
        Assert.AreEqual(1, f.Venues.SaveCount);
    }

    /// <summary>Today's date according to the frozen test clock.</summary>
    private static DateOnly Today() => new TestClock().Today;
}
