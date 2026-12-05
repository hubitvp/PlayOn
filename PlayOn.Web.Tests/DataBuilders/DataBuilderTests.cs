using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;

namespace PlayOn.Web.Tests.DataBuilders;

/// <summary>
/// Tests for the members of the abstract <see cref="DataBuilder"/> base class.
/// </summary>
[TestClass]
public class DataBuilderTests
{
    private sealed class TestDataBuilder : DataBuilder
    {
    }

    private readonly TestDataBuilder builder = new();

    // ---- PageInputToPageRequestData

    [TestMethod]
    public void PageInputToPageRequestData_CopiesPageNumberAndPageSize()
    {
        var input = new PageInputModel { PageNumber = 3, PageSize = 20 };

        var result = builder.PageInputToPageRequestData(input);

        Assert.AreEqual(3, result.PageNumber);
        Assert.AreEqual(20, result.PageSize);
    }

    [TestMethod]
    public void PageInputToPageRequestData_DefaultInput_GivesTheDefaults()
    {
        var result = builder.PageInputToPageRequestData(new PageInputModel());

        Assert.AreEqual(1, result.PageNumber);
        Assert.AreEqual(PlayOn.Common.ApplicationConstants.PaginationConstants.DefaultPageSize, result.PageSize);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(int.MinValue)]
    public void PageInputToPageRequestData_PageNumberBelowOne_IsCorrectedToTheFirstPage(int requested)
    {
        var input = new PageInputModel { PageNumber = requested };

        var result = builder.PageInputToPageRequestData(input);

        Assert.AreEqual(1, result.PageNumber);
    }

    // ---- PageInfoToViewModel

    [TestMethod]
    public void PageInfoToViewModel_CopiesEveryValue()
    {
        var source = new PageInfo(2, 6, 20);

        var result = builder.PageInfoToViewModel(source);

        Assert.AreEqual(2, result.PageNumber);
        Assert.AreEqual(6, result.PageSize);
        Assert.AreEqual(20, result.TotalItemsCount);
        Assert.AreEqual(4, result.TotalPages);
    }

    [TestMethod]
    public void PageInfoToViewModel_DefaultPageInfo_IsCopiedAsIs()
    {
        var result = builder.PageInfoToViewModel(new PageInfo());

        Assert.AreEqual(1, result.PageNumber);
        Assert.AreEqual(0, result.PageSize);
        Assert.AreEqual(0, result.TotalItemsCount);
        Assert.AreEqual(1, result.TotalPages);
    }

    // ---- PageResultToViewModel

    [TestMethod]
    public void PageResultToViewModel_MapsEveryItemInOrder()
    {
        var source = Samples.PageOf("a", "b", "c");

        var result = builder.PageResultToViewModel(source, x => x.ToUpperInvariant());

        CollectionAssert.AreEqual(new[] { "A", "B", "C" }, result.PageItems.ToArray());
    }

    [TestMethod]
    public void PageResultToViewModel_CallsTheMapperExactlyOncePerItem()
    {
        var source = Samples.PageOf(1, 2, 3, 4);
        var calls = 0;

        var result = builder.PageResultToViewModel(source, x =>
        {
            calls++;
            return x * 10;
        });

        Assert.AreEqual(4, calls);
        CollectionAssert.AreEqual(new[] { 10, 20, 30, 40 }, result.PageItems.ToArray());
    }

    [TestMethod]
    public void PageResultToViewModel_CopiesThePageInformation()
    {
        var source = new PageResult<string>(new[] { "a", "b" }, new PageInfo(2, 2, 5));

        var result = builder.PageResultToViewModel(source, x => x);

        Assert.AreEqual(2, result.PageInfo.PageNumber);
        Assert.AreEqual(2, result.PageInfo.PageSize);
        Assert.AreEqual(5, result.PageInfo.TotalItemsCount);
        Assert.AreEqual(3, result.PageInfo.TotalPages);
    }

    [TestMethod]
    public void PageResultToViewModel_EmptyPage_HasNoItemsAndNeverCallsTheMapper()
    {
        var calls = 0;

        var result = builder.PageResultToViewModel(PageResult<string>.EmptyPage(), x =>
        {
            calls++;
            return x;
        });

        Assert.AreEqual(0, calls);
        Assert.AreEqual(0, result.PageItems.Count);
        Assert.IsNotNull(result.PageInfo);
    }

    [TestMethod]
    public void PageResultToViewModel_ItemsAreMappedToANewTypeAndLeaveTheSourceUntouched()
    {
        var source = Samples.PageOf("x", "yy");

        var result = builder.PageResultToViewModel(source, x => x.Length);

        CollectionAssert.AreEqual(new[] { 1, 2 }, result.PageItems.ToArray());
        CollectionAssert.AreEqual(new[] { "x", "yy" }, source.PageItems.ToArray());
    }

    // ---- ServiceStatusToErrorViewModel

    [TestMethod]
    [DataRow(ServiceStatus.Forbidden, 403, "Access Denied")]
    [DataRow(ServiceStatus.NotFound, 404, "Not Found")]
    [DataRow(ServiceStatus.Conflict, 409, "Conflict")]
    [DataRow(ServiceStatus.TimeLocked, 423, "Time Locked")]
    [DataRow(ServiceStatus.InvalidInput, 500, "Unexpected Error")]
    public void ServiceStatusToErrorViewModel_MapsTheStatusToACodeAndTitle(
        ServiceStatus status,
        int expectedCode,
        string expectedTitle)
    {
        var result = builder.ServiceStatusToErrorViewModel(status);

        Assert.AreEqual(expectedCode, result.Code);
        Assert.AreEqual(expectedTitle, result.Title);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Message));
    }

    [TestMethod]
    public void ServiceStatusToErrorViewModel_UndefinedStatus_GivesTheGenericServerError()
    {
        var result = builder.ServiceStatusToErrorViewModel((ServiceStatus)99);

        Assert.AreEqual(500, result.Code);
        Assert.AreEqual("Unexpected Error", result.Title);
    }

    [TestMethod]
    public void ServiceStatusToErrorViewModel_Success_Throws()
    {
        AssertEx.Throws<InvalidOperationException>(() =>
            builder.ServiceStatusToErrorViewModel(ServiceStatus.Success));
    }

    [TestMethod]
    public void ServiceStatusToErrorViewModel_EveryErrorStatusGetsADifferentMessage()
    {
        var statuses = new[]
        {
            ServiceStatus.Forbidden,
            ServiceStatus.NotFound,
            ServiceStatus.Conflict,
            ServiceStatus.TimeLocked,
            ServiceStatus.InvalidInput
        };

        var messages = statuses
            .Select(x => builder.ServiceStatusToErrorViewModel(x).Message)
            .Distinct()
            .ToList();

        Assert.AreEqual(statuses.Length, messages.Count);
    }
}
