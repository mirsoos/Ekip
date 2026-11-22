using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.AI.Commands.StartAiConversation;

internal sealed class StartAiConversationCommandHandler(
    IAiConversationRepository conversationRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<StartAiConversationCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        StartAiConversationCommand request,
        CancellationToken cancellationToken)
    {
        var conversationResult = AIConversation.Start(
            request.UserId,
            request.ContextMode,
            DateTime.UtcNow,
            request.Title);

        if (conversationResult.IsFailure)
            return conversationResult.Error;

        var conversation = conversationResult.Value;
        conversationRepository.AddConversation(conversation);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return conversation.Id;
    }
}