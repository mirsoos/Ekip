using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Commands.RenameAiConversation;

internal sealed class RenameAiConversationCommandHandler(
    IAiConversationRepository conversationRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<RenameAiConversationCommand>
{
    public async Task<Result> Handle(
        RenameAiConversationCommand request,
        CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation is null)
            return AiErrors.ConversationNotFound;

        if (conversation.UserId != request.UserId)
            return AiErrors.ConversationAccessDenied;

        var renameResult = conversation.Rename(request.Title);
        if (renameResult.IsFailure)
            return renameResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}