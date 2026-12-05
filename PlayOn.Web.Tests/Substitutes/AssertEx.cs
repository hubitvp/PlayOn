using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PlayOn.Web.Tests.Helpers;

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

    /// <summary>
    /// Runs the action with the given culture as the current culture and restores the old one.
    /// </summary>
    internal static void WithCulture(string cultureName, Action action)
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(cultureName);
            action();
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }
}
