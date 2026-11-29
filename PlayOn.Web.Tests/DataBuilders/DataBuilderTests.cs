using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;

namespace PlayOn.Web.Tests.DataBuilders;

/// <summary>
/// Unit tests for <see cref="DataBuilder"/> verifying service status error mapping and paging input conversion.
/// </summary>
[TestClass]
public class DataBuilderTests
{
    /// <summary>
    /// Concrete test subclass used to expose protected/inherited members of <see cref="DataBuilder"/>.
    /// </summary>
    private sealed class TestBuilder : DataBuilder { }

    /// <summary>
    /// Builder instance under test.
    /// </summary>
    private readonly TestBuilder builder = new();

    // ---------- ServiceStatusToErrorViewModel ----------

    /// <summary>
    /// Verifies that <see cref="DataBuilder.ServiceStatusToErrorViewModel(ServiceStatus)"/> maps non-success statuses to expected HTTP codes, titles, and messages.
    /// </summary>
    /// <param name="status">The service status being mapped.</param>
    /// <param name="code">Expected HTTP status code.</param>
    /// <param name="title">Expected error title.</param>
    [TestMethod]
    [DataRow(ServiceStatus.Forbidden, 403, "Access Denied")]
    [DataRow(ServiceStatus.NotFound, 404, "Not Found")]
    [DataRow(ServiceStatus.Conflict, 409, "Conflict")]
    [DataRow(ServiceStatus.TimeLocked, 423, "Time Locked")]
    [DataRow(ServiceStatus.InvalidInput, 500, "Unexpected Error")]
    public void ServiceStatusToErrorViewModel_MapsStatusToHttpCodeAndTitle(ServiceStatus status, int code, string title)
    {
        var model = builder.ServiceStatusToErrorViewModel(status);

        Assert.AreEqual(code, model.Code);
        Assert.AreEqual(title, model.Title);
        Assert.IsFalse(string.IsNullOrWhiteSpace(model.Message));
    }

    /// <summary>
    /// Verifies that an undefined <see cref="ServiceStatus"/> value falls back to a 500 error view model.
    /// </summary>
    [TestMethod]
    public void ServiceStatusToErrorViewModel_UnknownStatus_FallsBackTo500()
    {
        var model = builder.ServiceStatusToErrorViewModel((ServiceStatus)int.MaxValue);

        Assert.AreEqual(500, model.Code);
        Assert.AreEqual("Unexpected Error", model.Title);
    }

    /// <summary>
    /// Verifies that passing <see cref="ServiceStatus.Success"/> to <see cref="DataBuilder.ServiceStatusToErrorViewModel(ServiceStatus)"/> throws <see cref="InvalidOperationException"/>.
    /// </summary>
    [TestMethod]
    public void ServiceStatusToErrorViewModel_Success_Throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => builder.ServiceStatusToErrorViewModel(ServiceStatus.Success));
    }

    // ---------- PageInputToPageRequestData ----------

    /// <summary>
    /// Verifies that <see cref="DataBuilder.PageInputToPageRequestData(PageInputModel)"/> copies <see cref="PageInputModel.PageNumber"/> and <see cref="PageInputModel.PageSize"/> accurately.
    /// </summary>
    /// <param name="pageNumber">Requested page number on the input model.</param>
    /// <param name="pageSize">Requested page size on the input model.</param>
    [TestMethod]
    [DataRow(1, 10)]
    [DataRow(3, 25)]
    [DataRow(100, 5)]
    public void PageInputToPageRequestData_CopiesPageNumberAndSize(int pageNumber, int pageSize)
    {
        var input = new PageInputModel { PageNumber = pageNumber, PageSize = pageSize };

        var result = builder.PageInputToPageRequestData(input);

        Assert.AreEqual(pageNumber, result.PageNumber);
        Assert.AreEqual(pageSize, result.PageSize);
    }
}