using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Events.Ekip;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ekip.Application.Consumers.Ekip;

public sealed class EkipCreatedSemanticVectorConsumer(
    IEkipSemanticVectorRepository vectorRepository,
    IAiQueries aiQueries,
    IEmbeddingService embeddingService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<EkipCreatedSemanticVectorConsumer> logger) : IConsumer<EkipCreatedDomainEvent>
{
    public async Task Consume(ConsumeContext<EkipCreatedDomainEvent> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        if (await vectorRepository.ExistsAsync(message.EkipId, ct))
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var vectorValues = new float[EkipSemanticVector.VectorDimensions];

        var source = await aiQueries.GetEkipEmbeddingSourceAsync(message.EkipId, ct);
        if (source is not null)
        {
            var document = EmbeddingTextBuilder.BuildEkipDocument(source);
            if (!string.IsNullOrWhiteSpace(document))
            {
                var embeddingResult = await embeddingService.GenerateEmbeddingAsync(document, ct);
                if (embeddingResult.IsSuccess)
                {
                    vectorValues = embeddingResult.Value.Vector;
                }
                else
                {
                    logger.LogWarning(
                        "Failed to generate semantic embedding for Ekip '{EkipId}' ({ErrorCode}); storing zero placeholder vector.",
                        message.EkipId,
                        embeddingResult.Error.Code);
                }
            }
        }

        var vectorResult = EkipSemanticVector.Create(
            ekipId: message.EkipId,
            cityId: message.CityId,
            contentVector: vectorValues,
            utcNow: utcNow,
            isAvailable: true);

        if (vectorResult.IsFailure)
            throw new InvalidOperationException(vectorResult.Error.Message);

        vectorRepository.Add(vectorResult.Value);
        await unitOfWork.SaveChangesAsync(ct);
    }
}