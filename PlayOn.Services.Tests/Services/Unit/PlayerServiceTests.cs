using Moq;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Players.RequestData;
using PlayOn.Services.Tests.Substitutes;
using System.Data;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class PlayerServiceTests
{
    [TestMethod]
    public async Task GetProfileAsync_WhenPlayerDoesNotExist_ReturnsNotFound()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var sports = new RepositoryMock<Sport>();
        var preferences = new RepositoryMock<SportPreference>();
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.GetProfileAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenPlayerDoesNotExist_ReturnsNotFound()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var sports = new RepositoryMock<Sport>();
        var preferences = new RepositoryMock<SportPreference>();
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.GetForEditAsync(Guid.NewGuid());

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutSaving()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var sports = new RepositoryMock<Sport>();
        var preferences = new RepositoryMock<SportPreference>();
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.UpdateAsync(new PlayerUpdateRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("display-name")]
    [DataRow("city")]
    public async Task UpdateAsync_WhenARequiredProfileFieldIsTooShort_ReturnsInvalidInput(string field)
    {
        var users = new RepositoryMock<ApplicationUser>();
        var sports = new RepositoryMock<Sport>();
        var preferences = new RepositoryMock<SportPreference>();
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);
        var request = new PlayerUpdateRequestData
        {
            UserId = Guid.NewGuid(),
            DisplayName = "Valid player",
            City = "Svishtov"
        };
        if (field == "display-name") request.DisplayName = "x";
        if (field == "city") request.City = "x";

        var result = await service.UpdateAsync(request);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, field);
        users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenRepositoriesReturnPlayerAndSports_ReturnsSkillOptions()
    {
        var player = ModelFactory.CreateUser(81);
        var sport = ModelFactory.CreateSport(82, name: "Tennis");
        var preference = new SportPreference
        {
            UserId = player.Id,
            User = player,
            SportId = sport.Id,
            Sport = sport,
            SkillLevel = PlayOn.Common.Enums.SkillLevel.Intermediate
        };
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(player);
        var sports = new RepositoryMock<Sport>();
        sports.Returns(sport);
        var preferences = new RepositoryMock<SportPreference>();
        preferences.Returns(preference);
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.GetForEditAsync(player.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(player.Id, result.ResponseData.UserId);
        var skill = result.ResponseData.Skills.Single();
        Assert.AreEqual(sport.Id, skill.SportId);
        Assert.AreEqual(PlayOn.Common.Enums.SkillLevel.Intermediate, skill.SkillLevel);
    }

    [TestMethod]
    public async Task GetProfileAsync_WhenRepositoryReturnsPlayerHistoryAndRating_MapsProfileData()
    {
        var player = ModelFactory.CreateUser(83);
        var rater = ModelFactory.CreateUser(84, displayName: "Reviewer");
        var sport = ModelFactory.CreateSport(85, name: "Tennis");
        var preference = new SportPreference
        {
            UserId = player.Id,
            SportId = sport.Id,
            Sport = sport,
            SkillLevel = PlayOn.Common.Enums.SkillLevel.Advanced
        };
        var participants = new RepositoryMock<MatchParticipant>();
        participants.Returns(
            new MatchParticipant { UserId = player.Id, Status = PlayOn.Common.Enums.ParticipantStatus.Attended },
            new MatchParticipant { UserId = player.Id, Status = PlayOn.Common.Enums.ParticipantStatus.NoShow },
            new MatchParticipant
            {
                UserId = player.Id,
                Status = PlayOn.Common.Enums.ParticipantStatus.Cancelled,
                IsLateCancel = true
            });
        var ratedMatch = ModelFactory.CreateMatch(86, PlayOn.Common.Enums.MatchStatus.Completed);
        var ratings = new RepositoryMock<PlayerRating>();
        ratings.Returns(new PlayerRating
        {
            MatchId = ratedMatch.Id,
            Match = ratedMatch,
            RaterId = rater.Id,
            Rater = rater,
            RatedUserId = player.Id,
            Score = 4,
            Comment = "Good teammate",
            IsHidden = false
        });
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(player);
        var sports = new RepositoryMock<Sport>();
        sports.Returns(sport);
        var preferences = new RepositoryMock<SportPreference>();
        preferences.Returns(preference);
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.GetProfileAsync(player.Id, player.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.ResponseData.AttendedCount);
        Assert.AreEqual(1, result.ResponseData.NoShowCount);
        Assert.AreEqual(1, result.ResponseData.LateCancelCount);
        Assert.AreEqual(1, result.ResponseData.RatingCount);
        Assert.AreEqual(4d, result.ResponseData.AverageRating);
        Assert.IsTrue(result.ResponseData.IsOwnProfile);
        Assert.AreEqual("Good teammate", result.ResponseData.RecentRatings.Single().Comment);
        Assert.AreEqual(PlayOn.Common.Enums.SkillLevel.Advanced, result.ResponseData.Skills.Single().SkillLevel);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenValidPlayerAndSportsAreReturned_UpdatesAddsAndRemovesPreferences()
    {
        var player = ModelFactory.CreateUser(87, displayName: "Old Name", city: "Old City");
        var updatedSport = ModelFactory.CreateSport(88, name: "Basketball");
        var removedSport = ModelFactory.CreateSport(89, name: "Football");
        var addedSport = ModelFactory.CreateSport(90, name: "Tennis");
        var existingPreference = new SportPreference
        {
            UserId = player.Id,
            SportId = updatedSport.Id,
            SkillLevel = PlayOn.Common.Enums.SkillLevel.Beginner
        };
        var removedPreference = new SportPreference
        {
            UserId = player.Id,
            SportId = removedSport.Id,
            SkillLevel = PlayOn.Common.Enums.SkillLevel.Intermediate
        };
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(player);
        var sports = new RepositoryMock<Sport>();
        sports.Returns(updatedSport, removedSport, addedSport);
        var preferences = new RepositoryMock<SportPreference>();
        preferences.Returns(existingPreference, removedPreference);
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.UpdateAsync(new PlayerUpdateRequestData
        {
            UserId = player.Id,
            DisplayName = "  New Name  ",
            City = "  Varna  ",
            Skills =
            [
                new PlayerSkillRequestData { SportId = updatedSport.Id, SkillLevel = PlayOn.Common.Enums.SkillLevel.Advanced },
                new PlayerSkillRequestData { SportId = removedSport.Id, SkillLevel = null },
                new PlayerSkillRequestData { SportId = addedSport.Id, SkillLevel = PlayOn.Common.Enums.SkillLevel.Beginner }
            ]
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("New Name", player.DisplayName);
        Assert.AreEqual("Varna", player.City);
        Assert.AreEqual(PlayOn.Common.Enums.SkillLevel.Advanced, existingPreference.SkillLevel);
        preferences.Mock.Verify(x => x.Remove(removedPreference), Times.Once);
        preferences.Mock.Verify(x => x.AddAsync(
            It.Is<SportPreference>(preference => preference.UserId == player.Id
                && preference.SportId == addedSport.Id
                && preference.SkillLevel == PlayOn.Common.Enums.SkillLevel.Beginner),
            It.IsAny<CancellationToken>()), Times.Once);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenPlayerDoesNotExist_ReturnsNotFound()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var sports = new RepositoryMock<Sport>();
        var preferences = new RepositoryMock<SportPreference>();
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);

        var result = await service.UpdateAsync(new PlayerUpdateRequestData
        {
            UserId = ModelFactory.Id(91),
            DisplayName = "Valid player",
            City = "Svishtov"
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("unknown-sport")]
    [DataRow("duplicate-sport")]
    [DataRow("undefined-skill")]
    public async Task UpdateAsync_WhenSkillSelectionIsInvalid_ReturnsValidationFailure(string scenario)
    {
        var player = ModelFactory.CreateUser(92);
        var sport = ModelFactory.CreateSport(93, name: "Tennis");
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(player);
        var sports = new RepositoryMock<Sport>();
        if (scenario != "unknown-sport")
        {
            sports.Returns(sport);
        }
        var preferences = new RepositoryMock<SportPreference>();
        var participants = new RepositoryMock<MatchParticipant>();
        var ratings = new RepositoryMock<PlayerRating>();
        var service = new PlayerService(users.Mock.Object, sports.Mock.Object,
            preferences.Mock.Object, participants.Mock.Object, ratings.Mock.Object);
        var requestedSkills = (scenario switch
        {
            "unknown-sport" => new[]
            {
                new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = PlayOn.Common.Enums.SkillLevel.Beginner }
            },
            "duplicate-sport" => new[]
            {
                new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = PlayOn.Common.Enums.SkillLevel.Beginner },
                new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = PlayOn.Common.Enums.SkillLevel.Advanced }
            },
            _ => new[]
            {
                new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = (PlayOn.Common.Enums.SkillLevel)999 }
            }
        }).ToList();

        var result = await service.UpdateAsync(new PlayerUpdateRequestData
        {
            UserId = player.Id,
            DisplayName = "Valid player",
            City = "Svishtov",
            Skills = requestedSkills
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, scenario);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        preferences.Mock.Verify(x => x.AddAsync(It.IsAny<SportPreference>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
