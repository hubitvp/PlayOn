using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Admin;

[TestClass]
public sealed class AdminSportsIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Create_ValidForm_CreatesSportInDatabase()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Sports/Create",
            "/Admin/Sports/Create",
            new Dictionary<string, string>
            {
                ["Name"] = "Pickleball",
                ["DefaultMinPlayers"] = "2",
                ["DefaultMaxPlayers"] = "4"
            });

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var created = await WithDbAsync(db =>
            db.Sports.SingleOrDefaultAsync(sport => sport.Name == "Pickleball"));

        Assert.IsNotNull(created);
        Assert.AreEqual(2, created.DefaultMinPlayers);
        Assert.AreEqual(4, created.DefaultMaxPlayers);
    }

    [TestMethod]
    public async Task Create_InvalidPlayerRange_RedisplaysFormWithoutInserting()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Sports/Create",
            "/Admin/Sports/Create",
            new Dictionary<string, string>
            {
                ["Name"] = "Pickleball",
                ["DefaultMinPlayers"] = "8",
                ["DefaultMaxPlayers"] = "2"
            });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var count = await WithDbAsync(db =>
            db.Sports.CountAsync(sport => sport.Name == "Pickleball"));

        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public async Task Create_DuplicateName_RedisplaysFormWithoutDuplicateRow()
    {
        await WithDbAsync(async db =>
        {
            db.Sports.Add(CreateSport("Pickleball"));
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Sports/Create",
            "/Admin/Sports/Create",
            new Dictionary<string, string>
            {
                ["Name"] = "Pickleball",
                ["DefaultMinPlayers"] = "2",
                ["DefaultMaxPlayers"] = "4"
            });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var count = await WithDbAsync(db =>
            db.Sports.CountAsync(sport => sport.Name == "Pickleball"));

        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public async Task Create_PostWithoutAntiForgeryToken_ReturnsBadRequest()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await client.PostAsync(
            "/Admin/Sports/Create",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Name"] = "Pickleball",
                ["DefaultMinPlayers"] = "2",
                ["DefaultMaxPlayers"] = "4"
            }));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
