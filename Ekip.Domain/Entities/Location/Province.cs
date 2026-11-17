using Ekip.Domain.Base;

namespace Ekip.Domain.Entities.Location;

public class Province : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public Guid CountryId { get; private set; }
    public string NativeName { get; private set; } = null!;
    public string EnglishName { get; private set; } = null!;
    public int DisplayOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<City> _cities = [];
    public IReadOnlyCollection<City> Cities => _cities.AsReadOnly();

    private Province() { }

    private Province(
        Guid countryId,
        string nativeName,
        string englishName,
        int displayOrder,
        bool isActive,
        DateTime createdAtUtc)
    {
        CountryId = countryId;
        NativeName = nativeName;
        EnglishName = englishName;
        DisplayOrder = displayOrder;
        IsActive = isActive;
        CreatedAtUtc = createdAtUtc;
    }

    public static Province Create(
        Guid countryId,
        string nativeName,
        string englishName,
        DateTime utcNow,
        int displayOrder = 0,
        bool isActive = true)
    {
        if (countryId == Guid.Empty) throw new ArgumentException("CountryId cannot be empty.", nameof(countryId));
        ArgumentException.ThrowIfNullOrWhiteSpace(nativeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(englishName);

        return new Province(
            countryId,
            nativeName.Trim(),
            englishName.Trim(),
            displayOrder,
            isActive,
            utcNow);
    }
}