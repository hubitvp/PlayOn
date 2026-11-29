
using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.Localization;
using PlayOn.Common.Validation;
using System.Globalization;

namespace PlayOn.Web.Validation
{
    /// <summary>
    /// Adds client-side validation for <see cref="DurationStepAttribute"/> by emitting the
    /// <c>data-val-durationstep</c> attributes that the validation rule in <c>match-form.js</c>
    /// reads.
    /// </summary>
    public sealed class DurationStepAttributeAdapter
        : AttributeAdapterBase<DurationStepAttribute>
    {
        /// <summary>
        /// Initializes a new instance for the given attribute and optional string localizer.
        /// </summary>
        public DurationStepAttributeAdapter(
            DurationStepAttribute attribute,
            IStringLocalizer? stringLocalizer)
            : base(attribute, stringLocalizer)
        {
        }

        /// <summary>
        /// Writes the <c>data-val</c>, <c>data-val-durationstep</c> (error message) and
        /// <c>data-val-durationstep-step</c> (allowed step) attributes for the validated field.
        /// </summary>
        public override void AddValidation(ClientModelValidationContext context)
        {
            MergeAttribute(context.Attributes, "data-val", "true");

            MergeAttribute(
                context.Attributes,
                "data-val-durationstep",
                GetErrorMessage(context));

            MergeAttribute(
                context.Attributes,
                "data-val-durationstep-step",
                Attribute.Step.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Gets the validation error message, formatted with the display name of the validated
        /// property.
        /// </summary>
        public override string GetErrorMessage(
            ModelValidationContextBase validationContext)
        {
            return Attribute.FormatErrorMessage(
                validationContext.ModelMetadata.GetDisplayName());
        }
    }
}
