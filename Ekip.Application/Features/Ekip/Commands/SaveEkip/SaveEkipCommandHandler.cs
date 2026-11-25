using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Entities.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Commands.SaveEkip;

internal sealed class SaveEkipCommandHandler(
    ISavedEkipRepository savedEkipRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SaveEkipCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        SaveEkipCommand request,
        CancellationToken cancellationToken)
    {
        var existing = await savedEkipRepository.GetByUserAndEkipAsync(
            request.UserId,
            request.EkipId,
            cancellationToken);

        if (existing is not null)
            return existing.Id;

        if (!await savedEkipRepository.EkipExistsAsync(request.EkipId, cancellationToken))
            return EkipErrors.EkipNotFound;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var bookmark = SavedEkip.Create(request.UserId, request.EkipId, utcNow);

        savedEkipRepository.Add(bookmark);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return bookmark.Id;
    }
}