using PlayOn.Common.Enums;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for SportDataBuilderTests.</summary>
[TestClass]
public class SportDataBuilderTests
{
    /// <summary>Verifies Sport Projection Maps Id And Name.</summary>
    [TestMethod]
    public void SportProjection_MapsIdAndName()
    {
        var sport = ModelFactory.CreateSport(12, "Volleyball", SportIcon.Volleyball);

        var result = SportDataBuilder.SportProjection().Compile()(sport);

        Assert.AreEqual(sport.Id, result.Id);
        Assert.AreEqual("Volleyball", result.Name);
    }
}
