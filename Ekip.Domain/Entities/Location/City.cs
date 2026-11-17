using Ekip.Domain.Base;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Domain.Entities.Location;

public class City : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid CountryId { get; private set; }
    public Guid ProvinceId { get; private set; }
    public string NativeName { get; private set; } = null!;
    public string EnglishName { get; private set; } = null!;
    public GeoLocation CenterPoint { get; private set; } = null!;
    public double DefaultZoomLevel { get; private set; } = 12.0;
    public int DisplayOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private City() { }

    private City(
        Guid countryId,
        Guid provinceId,
        string nativeName,
        string englishName,
        GeoLocation centerPoint,
        double defaultZoomLevel,
        int displayOrder,
        bool isActive,
        DateTime createdAtUtc)
    {
        CountryId = countryId;
        ProvinceId = provinceId;
        NativeName = nativeName;
        EnglishName = englishName;
        CenterPoint = centerPoint;
        DefaultZoomLevel = defaultZoomLevel;
        DisplayOrder = displayOrder;
        IsActive = isActive;
        CreatedAtUtc = createdAtUtc;
    }

    public static City Create(
        Guid countryId,
        Guid provinceId,
        string nativeName,
        string englishName,
        GeoLocation centerPoint,
        DateTime utcNow,
        double defaultZoomLevel = 12.0,
        int displayOrder = 0,
        bool isActive = true)
    {
        if (countryId == Guid.Empty) throw new ArgumentException("CountryId cannot be empty.", nameof(countryId));
        if (provinceId == Guid.Empty) throw new ArgumentException("ProvinceId cannot be empty.", nameof(provinceId));
        ArgumentException.ThrowIfNullOrWhiteSpace(nativeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(englishName);
        ArgumentNullException.ThrowIfNull(centerPoint);

        return new City(
            countryId,
            provinceId,
            nativeName.Trim(),
            englishName.Trim(),
            centerPoint,
            defaultZoomLevel,
            displayOrder,
            isActive,
            utcNow);
    }
}