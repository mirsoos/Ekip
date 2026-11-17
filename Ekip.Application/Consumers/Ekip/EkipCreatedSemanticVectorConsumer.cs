using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Events.Ekip;
using MassTransit;

namespace Ekip.Application.Consumers.Ekip;

public sealed class EkipCreatedSemanticVectorConsumer(
    IEkipSemanticVectorRepository vectorRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IConsumer<EkipCreatedDomainEvent>
{
    public async Task Consume(ConsumeContext<EkipCreatedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        if (await vectorRepository.ExistsAsync(message.EkipId, ct))
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var initialVector = new float[EkipSemanticVector.VectorDimensions];

        var vectorResult = EkipSemanticVector.Create(
            ekipId: message.EkipId,
            cityId: message.CityId,
            contentVector: initialVector,
            utcNow: utcNow,
            isAvailable: true);

        if (vectorResult.IsFailure)
            throw new InvalidOperationException(vectorResult.Error.Message);

        vectorRepository.Add(vectorResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}