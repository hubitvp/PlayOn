using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Data.Models;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Admin;

[TestClass]
public sealed class AdminLifecycleIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task VenuesDelete_BookedVenue_ReturnsConflictAndKeepsVenueActive()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        var venueId = await WithDbAsync(db => db.Events
            .Where(item => item.MatchId == matchId)
            .Select(item => item.VenueId)
            .SingleAsync());

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Venues",
            $"/Admin/Venues/Delete?id={venueId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");

        var isDeleted = await WithDbAsync(db => db.Venues
            .Where(item => item.Id == venueId)
            .Select(item => item.IsDeleted)
            .SingleAsync());
        Assert.IsFalse(isDeleted);
    }

    [TestMethod]
    public async Task VenuesDelete_UnbookedVenue_SoftDeletesVenue()
    {
        var venueId = await SeedUnbookedVenueAsync(isDeleted: false);

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Venues",
            $"/Admin/Venues/Delete?id={venueId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var isDeleted = await WithDbAsync(db => db.Venues
            .Where(item => item.Id == venueId)
            .Select(item => item.IsDeleted)
            .SingleAsync());
        Assert.IsTrue(isDeleted);
    }

    [TestMethod]
    public async Task VenuesRestore_DeletedUnbookedVenue_RestoresVenue()
    {
        var venueId = await SeedUnbookedVenueAsync(isDeleted: true);

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Venues",
            $"/Admin/Venues/Restore?id={venueId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var isDeleted = await WithDbAsync(db => db.Venues
            .Where(item => item.Id == venueId)
            .Select(item => item.IsDeleted)
            .SingleAsync());
        Assert.IsFalse(isDeleted);
    }

    [TestMethod]
    public async Task UsersSetAdministrator_GrantingRole_AddsIdentityRoleMembership()
    {
        var roleId = await EnsureAdministratorRoleAsync();

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Users",
            $"/Admin/Users/SetAdministrator?id={RegularUserId}&isAdministrator=true",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var membershipExists = await WithDbAsync(db => db.UserRoles.AnyAsync(item =>
            item.UserId == RegularUserId && item.RoleId == roleId));
        Assert.IsTrue(membershipExists);
    }

    [TestMethod]
    public async Task UsersSetActive_AdminCannotDeactivateOwnAccount()
    {
        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Users",
            $"/Admin/Users/SetActive?id={AdministratorUserId}&isActive=false",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");

        var isActive = await WithDbAsync(db => db.Users
            .Where(item => item.Id == AdministratorUserId)
            .Select(item => item.IsActive)
            .SingleAsync());
        Assert.IsTrue(isActive);
    }

    [TestMethod]
    public async Task UsersSetAdministrator_AdminCannotRemoveOwnAdministratorRole()
    {
        var roleId = await EnsureAdministratorRoleAsync();
        await WithDbAsync(async db =>
        {
            db.UserRoles.Add(new IdentityUserRole<Guid>
            {
                UserId = AdministratorUserId,
                RoleId = roleId
            });
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Users",
            $"/Admin/Users/SetAdministrator?id={AdministratorUserId}&isAdministrator=false",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");

        var membershipExists = await WithDbAsync(db => db.UserRoles.AnyAsync(item =>
            item.UserId == AdministratorUserId && item.RoleId == roleId));
        Assert.IsTrue(membershipExists);
    }

    private async Task<Guid> EnsureAdministratorRoleAsync()
    {
        var existingId = await WithDbAsync(db => db.Roles
            .Where(role => role.Name == RoleNames.Administrator)
            .Select(role => (Guid?)role.Id)
            .SingleOrDefaultAsync());

        if (existingId.HasValue)
        {
            return existingId.Value;
        }

        var roleId = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            db.Roles.Add(new ApplicationRole(RoleNames.Administrator)
            {
                Id = roleId,
                NormalizedName = RoleNames.Administrator.ToUpperInvariant()
            });
            await db.SaveChangesAsync();
        });

        return roleId;
    }

    private Task<Guid> SeedUnbookedVenueAsync(bool isDeleted)
    {
        var venueId = Guid.NewGuid();

        return WithDbAsync(async db =>
        {
            db.Venues.Add(new Venue
            {
                Id = venueId,
                Name = "Unbooked Integration Venue",
                Address = "10 Test Street",
                City = "Svishtov",
                Latitude = 43.6188m,
                Longitude = 25.3500m,
                Date = DateOnly.FromDateTime(DateTime.Today.AddDays(20)),
                StartsAt = new TimeOnly(19, 0),
                OpensAt = new TimeOnly(8, 0),
                ClosesAt = new TimeOnly(23, 0),
                IsDeleted = isDeleted
            });
            await db.SaveChangesAsync();
            return venueId;
        });
    }
}
