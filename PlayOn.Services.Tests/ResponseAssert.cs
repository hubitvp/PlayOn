using PlayOn.Services.Data;

namespace PlayOn.Services.Tests.Builders;

/// <summary>Assertions on <see cref="ServiceResponse{TData}"/> that are shared by all service tests.</summary>
internal static class ResponseAssert
{
    public static void IsSuccess<TData>(ServiceResponse<TData> response)
    {
        Assert.IsTrue(response.IsSuccess, $"Expected success but the status was {response.Status}: {Messages(response)}");
        Assert.AreEqual(ServiceStatus.Success, response.Status);
    }

    public static void HasStatus<TData>(ServiceResponse<TData> response, ServiceStatus status)
    {
        Assert.IsFalse(response.IsSuccess, "Expected a failed response.");
        Assert.AreEqual(status, response.Status, Messages(response));
    }

    /// <summary>Asserts an invalid-input failure with exactly one error with the given message.</summary>
    public static void IsInvalid<TData>(ServiceResponse<TData> response, string message, string? memberName = null)
    {
        HasStatus(response, ServiceStatus.InvalidInput);

        var error = response.Errors.Single();
        Assert.AreEqual(message, error.ErrorMessage);

        if (memberName != null)
        {
            CollectionAssert.Contains(error.MemberNames.ToList(), memberName);
        }
    }


    private static string Messages<TData>(ServiceResponse<TData> response)
    {
        return string.Join("; ", response.Errors.Select(x => x.ErrorMessage));
    }
}
