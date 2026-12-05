using PlayOn.Services.Data;

namespace PlayOn.Services.Tests.Substitutes;

internal static class ResponseAssert
{
    public static void Succeeded<TData>(ServiceResponse<TData> response)
    {
        Assert.IsTrue(response.IsSuccess, $"Expected success but the status was {response.Status}.");
        Assert.AreEqual(ServiceStatus.Success, response.Status);
    }

    public static void HasStatus<TData>(ServiceStatus status, ServiceResponse<TData> response)
    {
        Assert.IsFalse(response.IsSuccess, "Expected a failed response.");
        Assert.AreEqual(status, response.Status);
    }

    public static void HasError<TData>(string message, ServiceResponse<TData> response)
    {
        Assert.IsTrue(response.Errors.Any(error => error.ErrorMessage == message),
            $"Expected error '{message}'.");
    }

    public static void HasErrorOnMember<TData>(string memberName, ServiceResponse<TData> response)
    {
        Assert.IsTrue(response.Errors.Any(error => error.MemberNames.Contains(memberName)),
            $"Expected an error on member '{memberName}'.");
    }
}
