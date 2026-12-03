using PlayOn.Services.Data;

namespace PlayOn.Services.Tests.Substitutes;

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

    /// <summary>Asserts a conflict with the given message.</summary>
    public static void IsConflict<TData>(ServiceResponse<TData> response, string message)
    {
        HasStatus(response, ServiceStatus.Conflict);
        Assert.AreEqual(message, response.Errors.Single().ErrorMessage);
    }

    /// <summary>Asserts a validation failure that comes from the request attributes (any message).</summary>
    public static void IsInvalidInput<TData>(ServiceResponse<TData> response)
    {
        HasStatus(response, ServiceStatus.InvalidInput);
        Assert.IsTrue(response.Errors.Any(), "Expected validation errors.");
    }

    /// <summary>Asserts an invalid-input failure that contains an error with the given message (other errors may exist).</summary>
    public static void ContainsError<TData>(ServiceResponse<TData> response, string message)
    {
        HasStatus(response, ServiceStatus.InvalidInput);
        Assert.IsTrue(
            response.Errors.Any(x => x.ErrorMessage == message),
            $"Expected the error '{message}' but got: {Messages(response)}");
    }

    private static string Messages<TData>(ServiceResponse<TData> response)
        => string.Join("; ", response.Errors.Select(x => x.ErrorMessage));
}
