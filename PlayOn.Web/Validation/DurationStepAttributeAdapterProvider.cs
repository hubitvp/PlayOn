
using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.Extensions.Localization;
using PlayOn.Common.Validation;
using System.ComponentModel.DataAnnotations;

namespace PlayOn.Web.Validation
{
    /// <summary>
    /// Supplies <see cref="DurationStepAttributeAdapter"/> for <see cref="DurationStepAttribute"/>
    /// and defers to the default provider for every other validation attribute.
    /// </summary>
    public sealed class DurationStepAttributeAdapterProvider
        : IValidationAttributeAdapterProvider
    {
        private readonly IValidationAttributeAdapterProvider defaultProvider =
            new ValidationAttributeAdapterProvider();

        /// <summary>
        /// Returns the client-side validation adapter for the given attribute, or <c>null</c> when
        /// the attribute has no adapter.
        /// </summary>
        public IAttributeAdapter? GetAttributeAdapter(
            ValidationAttribute attribute,
            IStringLocalizer? stringLocalizer)
        {
            if (attribute is DurationStepAttribute durationStepAttribute)
            {
                return new DurationStepAttributeAdapter(
                    durationStepAttribute,
                    stringLocalizer);
            }

            return defaultProvider.GetAttributeAdapter(
                attribute,
                stringLocalizer);
        }
    }
}
