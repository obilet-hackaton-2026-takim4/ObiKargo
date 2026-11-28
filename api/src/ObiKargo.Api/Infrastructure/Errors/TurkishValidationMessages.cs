using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ObiKargo.Api.Infrastructure.Errors;

/// <summary>
/// Replaces the English DataAnnotations messages with Turkish ones, because every text the API returns must be
/// Turkish and showable to a user. A message that is set explicitly on an attribute is left alone.
/// </summary>
public sealed class TurkishValidationMessages : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (HasOwnMessage(attribute))
            {
                continue;
            }

            attribute.ErrorMessage = attribute switch
            {
                RequiredAttribute => "{0} alanı zorunludur.",
                EmailAddressAttribute => "{0} geçerli bir e-posta adresi değil.",
                PhoneAttribute => "{0} geçerli bir telefon numarası değil.",
                UrlAttribute => "{0} geçerli bir adres değil.",
                CreditCardAttribute => "{0} geçerli bir kart numarası değil.",
                RegularExpressionAttribute => "{0} istenen biçimde değil.",
                MinLengthAttribute => "{0} en az {1} karakter olmalıdır.",
                MaxLengthAttribute => "{0} en fazla {1} karakter olmalıdır.",
                StringLengthAttribute { MinimumLength: > 0 } => "{0} en az {2}, en fazla {1} karakter olmalıdır.",
                StringLengthAttribute => "{0} en fazla {1} karakter olmalıdır.",
                RangeAttribute => "{0} {1} ile {2} arasında olmalıdır.",
                CompareAttribute => "{0} ile {1} eşleşmiyor.",
                _ => attribute.ErrorMessage,
            };
        }
    }

    /// <summary>
    /// Whether the developer wrote a message for this attribute. Since .NET 10 the <see cref="ValidationAttribute.ErrorMessage"/>
    /// getter falls back to the framework's own English text for some attribute types, so a non-null value alone does
    /// not mean it was set. For those types the value is compared with a fresh attribute's default.
    /// </summary>
    private static bool HasOwnMessage(ValidationAttribute attribute)
    {
        if (attribute.ErrorMessage is not { } message)
        {
            return false;
        }

        if (attribute is not DataTypeAttribute)
        {
            return true;
        }

        var fresh = (ValidationAttribute)(Activator.CreateInstance(attribute.GetType())
            ?? throw new InvalidOperationException($"{attribute.GetType().Name} cannot be created."));
        return !string.Equals(message, fresh.ErrorMessage, StringComparison.Ordinal);
    }
}
