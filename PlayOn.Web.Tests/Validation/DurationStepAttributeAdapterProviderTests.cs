using System.ComponentModel.DataAnnotations;
using PlayOn.Web.Validation;

namespace PlayOn.Web.Tests.Validation;

/// <summary>
/// Unit tests for <see cref="DurationStepAttributeAdapterProvider"/> verifying adapter resolution for standard and custom validation attributes.
/// </summary>
[TestClass]
public class DurationStepAttributeAdapterProviderTests
{
    /// <summary>
    /// Placeholder validation attribute with no registered client-side adapter.
    /// </summary>
    private sealed class UnknownAttribute : ValidationAttribute { }

    /// <summary>
    /// Adapter provider instance under test.
    /// </summary>
    private readonly DurationStepAttributeAdapterProvider provider = new();

    /// <summary>
    /// Verifies that standard data annotation attributes delegate to the default adapter provider rather than <see cref="DurationStepAttributeAdapter"/>.
    /// </summary>
    [TestMethod]
    public void GetAttributeAdapter_StandardAttribute_DelegatesToDefaultProvider()
    {
        var adapter = provider.GetAttributeAdapter(new RequiredAttribute(), stringLocalizer: null);

        Assert.IsNotNull(adapter);
        Assert.IsNotInstanceOfType<DurationStepAttributeAdapter>(adapter);
    }

    /// <summary>
    /// Verifies that an attribute with no matching adapter returns <see langword="null"/>.
    /// </summary>
    [TestMethod]
    public void GetAttributeAdapter_AttributeWithoutAdapter_ReturnsNull()
    {
        var adapter = provider.GetAttributeAdapter(new UnknownAttribute(), stringLocalizer: null);

        Assert.IsNull(adapter);
    }
}