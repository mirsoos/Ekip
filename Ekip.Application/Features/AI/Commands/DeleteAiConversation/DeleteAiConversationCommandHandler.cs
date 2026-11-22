using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Commands.DeleteAiConversation;

internal sealed class DeleteAiConversationCommandHandler(
    IAiConversationRepository conversationRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteAiConversationCommand>
{
    public async Task<Result> Handle(
        DeleteAiConversationCommand request,
        CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation is null)
            return AiErrors.ConversationNotFound;

        if (conversation.UserId != request.UserId)
            return AiErrors.ConversationAccessDenied;

        var deleteResult = conversation.SoftDelete(DateTime.UtcNow);
        if (deleteResult.IsFailure)
            return deleteResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}