using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Features.AI.Commands.SendAiMessage;

public sealed record SendAiMessageCommand(
    Guid UserId,
    Guid ConversationId,
    Guid IdempotencyKey,
    string Content) : ICommand<SendAiMessageResultDto>;