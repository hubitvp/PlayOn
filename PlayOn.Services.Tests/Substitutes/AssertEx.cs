namespace PlayOn.Services.Tests.Substitutes;

/// <summary>
/// Small assertion helpers that behave the same in every MSTest version.
/// </summary>
internal static class AssertEx
{
    /// <summary>
    /// Verifies that the action throws exactly the given exception type.
    /// </summary>
    internal static TException Throws<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception.GetType() == typeof(TException))
        {
            return (TException)exception;
        }

        Assert.Fail($"Expected exception of type {typeof(TException).Name} was not thrown.");
        return null!;
    }
}
