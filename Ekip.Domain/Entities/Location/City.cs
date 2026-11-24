using Ekip.Domain.Base;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;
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

    public static Result<City> Create(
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
        if (countryId == Guid.Empty)
            throw new ArgumentException("CountryId cannot be empty.", nameof(countryId));

        if (provinceId == Guid.Empty)
            throw new ArgumentException("ProvinceId cannot be empty.", nameof(provinceId));

        ArgumentNullException.ThrowIfNull(centerPoint);

        if (string.IsNullOrWhiteSpace(nativeName) || nativeName.Trim().Length > 100)
            return LocationErrors.InvalidNativeName;

        if (string.IsNullOrWhiteSpace(englishName) || englishName.Trim().Length > 100)
            return LocationErrors.InvalidEnglishName;

        if (!double.IsFinite(defaultZoomLevel) || defaultZoomLevel is < 1.0 or > 22.0)
            return LocationErrors.InvalidZoomLevel;

        if (displayOrder < 0)
            return LocationErrors.InvalidDisplayOrder;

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

    public Result Update(
        string nativeName,
        string englishName,
        GeoLocation centerPoint,
        double defaultZoomLevel,
        int displayOrder,
        bool isActive)
    {
        ArgumentNullException.ThrowIfNull(centerPoint);

        if (string.IsNullOrWhiteSpace(nativeName) || nativeName.Trim().Length > 100)
            return LocationErrors.InvalidNativeName;

        if (string.IsNullOrWhiteSpace(englishName) || englishName.Trim().Length > 100)
            return LocationErrors.InvalidEnglishName;

        if (!double.IsFinite(defaultZoomLevel) || defaultZoomLevel is < 1.0 or > 22.0)
            return LocationErrors.InvalidZoomLevel;

        if (displayOrder < 0)
            return LocationErrors.InvalidDisplayOrder;

        NativeName = nativeName.Trim();
        EnglishName = englishName.Trim();
        CenterPoint = centerPoint;
        DefaultZoomLevel = defaultZoomLevel;
        DisplayOrder = displayOrder;
        IsActive = isActive;

        return Result.Success();
    }

    public void SetActiveStatus(bool isActive) => IsActive = isActive;
}