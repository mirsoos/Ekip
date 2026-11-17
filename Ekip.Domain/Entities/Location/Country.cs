using Ekip.Domain.Base;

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

    public static Country Create(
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
        ArgumentException.ThrowIfNullOrWhiteSpace(nativeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(englishName);
        ArgumentException.ThrowIfNullOrWhiteSpace(isoCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(phonePrefix);
        ArgumentException.ThrowIfNullOrWhiteSpace(currencyCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultTimeZoneId);

        return new Country(
            nativeName.Trim(),
            englishName.Trim(),
            isoCode.Trim().ToUpperInvariant(),
            phonePrefix.Trim(),
            currencyCode.Trim().ToUpperInvariant(),
            defaultTimeZoneId.Trim(),
            displayOrder,
            isActive,
            utcNow);
    }
}