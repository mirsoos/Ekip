using Ekip.Application.Contracts;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Ekip.Commands.UnsaveEkip;

internal sealed class UnsaveEkipCommandHandler(ISavedEkipRepository savedEkipRepository)
    : ICommandHandler<UnsaveEkipCommand>
{
    public async Task<Result> Handle(
        UnsaveEkipCommand request,
        CancellationToken cancellationToken)
    {
        await savedEkipRepository.RemoveAsync(request.UserId, request.EkipId, cancellationToken);
        return Result.Success();
    }
}