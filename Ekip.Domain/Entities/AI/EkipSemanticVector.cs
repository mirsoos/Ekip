using Ekip.Domain.Base;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.AI;

public class EkipSemanticVector : Entity, IAggregateRoot, IAuditableEntity
{
    public const int VectorDimensions = 1536;

    public Guid EkipId { get; private set; }
    public float[] ContentVector { get; private set; } = null!;
    public Guid CityId { get; private set; }
    public bool IsAvailable { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private EkipSemanticVector() { }

    private EkipSemanticVector(
        Guid ekipId,
        Guid cityId,
        float[] contentVector,
        bool isAvailable,
        DateTime createdAtUtc)
    {
        EkipId = ekipId;
        CityId = cityId;
        ContentVector = contentVector;
        IsAvailable = isAvailable;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<EkipSemanticVector> Create(
        Guid ekipId,
        Guid cityId,
        float[] contentVector,
        DateTime utcNow,
        bool isAvailable = true)
    {
        if (ekipId == Guid.Empty) throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));
        if (cityId == Guid.Empty) throw new ArgumentException("CityId cannot be empty.", nameof(cityId));

        if (contentVector is null || contentVector.Length != VectorDimensions)
            return EkipErrors.InvalidEmbeddingVector;

        return new EkipSemanticVector(
            ekipId,
            cityId,
            contentVector,
            isAvailable,
            utcNow);
    }

    public Result UpdateVector(float[] newVector, DateTime utcNow)
    {
        if (newVector is null || newVector.Length != VectorDimensions)
            return EkipErrors.InvalidEmbeddingVector;

        ContentVector = newVector;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public void UpdateAvailability(bool isAvailable, DateTime utcNow)
    {
        if (IsAvailable == isAvailable)
            return;

        IsAvailable = isAvailable;
        UpdatedAtUtc = utcNow;
    }

    public void UpdateCity(Guid newCityId, DateTime utcNow)
    {
        if (newCityId == Guid.Empty) throw new ArgumentException("CityId cannot be empty.", nameof(newCityId));

        CityId = newCityId;
        UpdatedAtUtc = utcNow;
    }
}