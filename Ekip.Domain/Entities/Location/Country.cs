using Ekip.Domain.Base;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Location;

public class Country : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public string NativeName { get; private set; } = null!;
    public string EnglishName { get; private set; } = null!;
    public string IsoCode { get; private set; } = null!;
    public string PhonePrefix { get; private set; } = null!;
    public string CurrencyCode { get; private set; } = null!;
    public string DefaultTimeZoneId { get; private set; } = null!;
    public int DisplayOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<Province> _provinces = [];
    public IReadOnlyCollection<Province> Provinces => _provinces.AsReadOnly();

    private Country() { }

    private Country(
        string nativeName,
        string englishName,
        string isoCode,
        string phonePrefix,
        string currencyCode,
        string defaultTimeZoneId,
        int displayOrder,
        bool isActive,
        DateTime createdAtUtc)
    {
        NativeName = nativeName;
        EnglishName = englishName;
        IsoCode = isoCode;
        PhonePrefix = phonePrefix;
        CurrencyCode = currencyCode;
        DefaultTimeZoneId = defaultTimeZoneId;
        DisplayOrder = displayOrder;
        IsActive = isActive;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<Country> Create(
        string nativeName,
        string englishName,
        string isoCode,
        string phonePrefix,
        string currencyCode,
        string defaultTimeZoneId,
        DateTime utcNow,
        int displayOrder = 0,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(nativeName) || nativeName.Trim().Length > 100)
            return LocationErrors.InvalidNativeName;

        if (string.IsNullOrWhiteSpace(englishName) || englishName.Trim().Length > 100)
            return LocationErrors.InvalidEnglishName;

        if (!isoCode.TryNormalizeIsoCountryCode(out var normalizedIso))
            return LocationErrors.InvalidIsoCode;

        if (!phonePrefix.TryNormalizePhonePrefix(out var normalizedPrefix))
            return LocationErrors.InvalidPhonePrefix;

        if (!currencyCode.TryNormalizeCurrencyCode(out var normalizedCurrency))
            return LocationErrors.InvalidCurrencyCode;

        if (string.IsNullOrWhiteSpace(defaultTimeZoneId) || defaultTimeZoneId.Trim().Length > 100)
            return LocationErrors.InvalidTimeZoneId;

        if (displayOrder < 0)
            return LocationErrors.InvalidDisplayOrder;

        return new Country(
            nativeName.Trim(),
            englishName.Trim(),
            normalizedIso,
            normalizedPrefix,
            normalizedCurrency,
            defaultTimeZoneId.Trim(),
            displayOrder,
            isActive,
            utcNow);
    }

    public Result Update(
        string nativeName,
        string englishName,
        string isoCode,
        string phonePrefix,
        string currencyCode,
        string defaultTimeZoneId,
        int displayOrder,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(nativeName) || nativeName.Trim().Length > 100)
            return LocationErrors.InvalidNativeName;

        if (string.IsNullOrWhiteSpace(englishName) || englishName.Trim().Length > 100)
            return LocationErrors.InvalidEnglishName;

        if (!isoCode.TryNormalizeIsoCountryCode(out var normalizedIso))
            return LocationErrors.InvalidIsoCode;

        if (!phonePrefix.TryNormalizePhonePrefix(out var normalizedPrefix))
            return LocationErrors.InvalidPhonePrefix;

        if (!currencyCode.TryNormalizeCurrencyCode(out var normalizedCurrency))
            return LocationErrors.InvalidCurrencyCode;

        if (string.IsNullOrWhiteSpace(defaultTimeZoneId) || defaultTimeZoneId.Trim().Length > 100)
            return LocationErrors.InvalidTimeZoneId;

        if (displayOrder < 0)
            return LocationErrors.InvalidDisplayOrder;

        NativeName = nativeName.Trim();
        EnglishName = englishName.Trim();
        IsoCode = normalizedIso;
        PhonePrefix = normalizedPrefix;
        CurrencyCode = normalizedCurrency;
        DefaultTimeZoneId = defaultTimeZoneId.Trim();
        DisplayOrder = displayOrder;
        IsActive = isActive;

        return Result.Success();
    }

    public void SetActiveStatus(bool isActive) => IsActive = isActive;
}