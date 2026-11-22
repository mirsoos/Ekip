using Ekip.Domain.Entities.AI;
using Ekip.Domain.Enums.AI;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Events.AI;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class AiCompanionTests
{
    private static readonly DateTime FixedUtcNow = new(2026, 4, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Start_ShouldSucceed_WithTrimmedTitle_AndInitialState()
    {
        var userId = Guid.CreateVersion7();

        var result = AIConversation.Start(
            userId,
            AIContextMode.EkipDiscovery,
            FixedUtcNow,
            "  Weekend plans  ");

        Assert.True(result.IsSuccess);
        var conversation = result.Value;
        Assert.Equal(userId, conversation.UserId);
        Assert.Equal(AIContextMode.EkipDiscovery, conversation.ContextMode);
        Assert.Equal("Weekend plans", conversation.Title);
        Assert.Equal(0, conversation.TotalTokensUsed);
        Assert.False(conversation.IsMemoryExtracted);
        Assert.Null(conversation.LastMemoryExtractedAtUtc);
        Assert.Equal(FixedUtcNow, conversation.LastActivityAtUtc);
        Assert.False(conversation.IsDeleted);
    }

    [Fact]
    public void Start_ShouldSucceed_WhenTitleIsNull_OrExactMaxLength()
    {
        var userId = Guid.CreateVersion7();

        var nullTitleResult = AIConversation.Start(userId, AIContextMode.GeneralCompanion, FixedUtcNow);
        var maxTitleResult = AIConversation.Start(
            userId,
            AIContextMode.EkipCreationAssist,
            FixedUtcNow,
            new string('a', AIConversation.MaxTitleLength));

        Assert.True(nullTitleResult.IsSuccess);
        Assert.Null(nullTitleResult.Value.Title);
        Assert.True(maxTitleResult.IsSuccess);
        Assert.Equal(AIConversation.MaxTitleLength, maxTitleResult.Value.Title!.Length);
    }

    [Fact]
    public void Start_ShouldThrow_WhenUserIdIsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            AIConversation.Start(Guid.Empty, AIContextMode.GeneralCompanion, FixedUtcNow));
    }

    [Theory]
    [InlineData((AIContextMode)0)]
    [InlineData((AIContextMode)99)]
    public void Start_ShouldFail_WhenContextModeIsInvalid(AIContextMode invalidMode)
    {
        var result = AIConversation.Start(Guid.CreateVersion7(), invalidMode, FixedUtcNow);

        Assert.True(result.IsFailure);
        Assert.Equal(AiErrors.InvalidContextMode, result.Error);
    }

    [Fact]
    public void Start_ShouldFail_WhenTitleIsWhitespaceOrTooLong()
    {
        var userId = Guid.CreateVersion7();

        var emptyResult = AIConversation.Start(userId, AIContextMode.GeneralCompanion, FixedUtcNow, "   ");
        var tooLongResult = AIConversation.Start(
            userId,
            AIContextMode.GeneralCompanion,
            FixedUtcNow,
            new string('x', AIConversation.MaxTitleLength + 1));

        Assert.Equal(AiErrors.InvalidConversationTitle, emptyResult.Error);
        Assert.Equal(AiErrors.InvalidConversationTitle, tooLongResult.Error);
    }

    [Fact]
    public void Rename_ShouldUpdateTitle_AndFailWhenInvalidOrDeleted()
    {
        var conversation = AIConversation.Start(Guid.CreateVersion7(), AIContextMode.GeneralCompanion, FixedUtcNow).Value;

        var ok = conversation.Rename("  Coffee meetup  ");
        Assert.True(ok.IsSuccess);
        Assert.Equal("Coffee meetup", conversation.Title);

        Assert.Equal(AiErrors.InvalidConversationTitle, conversation.Rename("  ").Error);
        Assert.Equal(
            AiErrors.InvalidConversationTitle,
            conversation.Rename(new string('z', AIConversation.MaxTitleLength + 1)).Error);

        Assert.True(conversation.SoftDelete(FixedUtcNow.AddMinutes(5)).IsSuccess);
        Assert.Equal(AiErrors.ConversationDeleted, conversation.Rename("New Title").Error);
    }

    [Fact]
    public void RecordMessageExchange_ShouldAccumulateTokens_ResetMemoryFlag_SetAutoTitleOnce_AndRaiseEvent()
    {
        var conversation = AIConversation.Start(Guid.CreateVersion7(), AIContextMode.EkipDiscovery, FixedUtcNow).Value;
        Assert.True(conversation.MarkMemoryExtracted(FixedUtcNow.AddMinutes(1)).IsSuccess);
        Assert.True(conversation.IsMemoryExtracted);

        var userMsgId = Guid.CreateVersion7();
        var assistantMsgId = Guid.CreateVersion7();
        var exchangeTime = FixedUtcNow.AddMinutes(2);
        var longAutoTitle = new string('t', AIConversation.MaxTitleLength + 50);

        var firstResult = conversation.RecordMessageExchange(
            userMsgId,
            assistantMsgId,
            tokensUsed: 150,
            utcNow: exchangeTime,
            autoTitle: longAutoTitle);

        Assert.True(firstResult.IsSuccess);
        Assert.Equal(150, conversation.TotalTokensUsed);
        Assert.Equal(exchangeTime, conversation.LastActivityAtUtc);
        Assert.False(conversation.IsMemoryExtracted);
        Assert.Equal(AIConversation.MaxTitleLength, conversation.Title!.Length);

        var domainEvent = Assert.IsType<AiMessageExchangedDomainEvent>(Assert.Single(conversation.DomainEvents));
        Assert.Equal(conversation.Id, domainEvent.ConversationId);
        Assert.Equal(conversation.UserId, domainEvent.UserId);
        Assert.Equal(userMsgId, domainEvent.UserMessageId);
        Assert.Equal(assistantMsgId, domainEvent.AssistantMessageId);
        Assert.Equal(150, domainEvent.TokensUsed);
        Assert.Equal(exchangeTime, domainEvent.OccurredOnUtc);

        var existingTitle = conversation.Title;
        var secondResult = conversation.RecordMessageExchange(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            tokensUsed: 200,
            utcNow: exchangeTime.AddMinutes(1),
            autoTitle: "Should not overwrite");

        Assert.True(secondResult.IsSuccess);
        Assert.Equal(350, conversation.TotalTokensUsed);
        Assert.Equal(existingTitle, conversation.Title);
    }

    [Fact]
    public void RecordMessageExchange_ShouldRejectInvalidTokens_EmptyIds_AndDeletedConversation()
    {
        var conversation = AIConversation.Start(Guid.CreateVersion7(), AIContextMode.GeneralCompanion, FixedUtcNow).Value;

        Assert.Throws<ArgumentException>(() =>
            conversation.RecordMessageExchange(Guid.Empty, Guid.CreateVersion7(), 10, FixedUtcNow));

        Assert.Throws<ArgumentException>(() =>
            conversation.RecordMessageExchange(Guid.CreateVersion7(), Guid.Empty, 10, FixedUtcNow));

        Assert.Equal(
            AiErrors.InvalidTokensUsed,
            conversation.RecordMessageExchange(Guid.CreateVersion7(), Guid.CreateVersion7(), -1, FixedUtcNow).Error);

        Assert.True(conversation.RecordMessageExchange(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            int.MaxValue - 5,
            FixedUtcNow).IsSuccess);

        Assert.Equal(
            AiErrors.InvalidTokensUsed,
            conversation.RecordMessageExchange(Guid.CreateVersion7(), Guid.CreateVersion7(), 10, FixedUtcNow).Error);

        Assert.True(conversation.SoftDelete(FixedUtcNow.AddMinutes(1)).IsSuccess);
        Assert.Equal(
            AiErrors.ConversationDeleted,
            conversation.RecordMessageExchange(Guid.CreateVersion7(), Guid.CreateVersion7(), 1, FixedUtcNow).Error);
    }

    [Fact]
    public void MarkMemoryExtracted_AndSoftDelete_ShouldEnforceStateTransitions()
    {
        var conversation = AIConversation.Start(Guid.CreateVersion7(), AIContextMode.GeneralCompanion, FixedUtcNow).Value;
        var extractedAt = FixedUtcNow.AddMinutes(10);

        Assert.True(conversation.MarkMemoryExtracted(extractedAt).IsSuccess);
        Assert.True(conversation.IsMemoryExtracted);
        Assert.Equal(extractedAt, conversation.LastMemoryExtractedAtUtc);

        var deletedAt = FixedUtcNow.AddMinutes(20);
        Assert.True(conversation.SoftDelete(deletedAt).IsSuccess);
        Assert.True(conversation.IsDeleted);
        Assert.Equal(deletedAt, conversation.DeletedAtUtc);

        var deletedEvent = Assert.IsType<AiConversationDeletedDomainEvent>(Assert.Single(conversation.DomainEvents));
        Assert.Equal(conversation.Id, deletedEvent.ConversationId);
        Assert.Equal(conversation.UserId, deletedEvent.UserId);

        Assert.Equal(AiErrors.ConversationDeleted, conversation.SoftDelete(deletedAt.AddSeconds(1)).Error);
        Assert.Equal(AiErrors.ConversationDeleted, conversation.MarkMemoryExtracted(deletedAt.AddSeconds(1)).Error);
    }

    [Fact]
    public void CreateUserMessage_ShouldSucceed_AndValidateBoundaries()
    {
        var convId = Guid.CreateVersion7();
        var idemKey = Guid.CreateVersion7();

        var result = AIMessage.CreateUserMessage(convId, idemKey, "  Find hiking groups  ");

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.SentByUser);
        Assert.Equal("Find hiking groups", result.Value.Content);
        Assert.Equal(0, result.Value.TokensUsed);
        Assert.Empty(result.Value.SuggestedEkipIds);

        Assert.True(AIMessage.CreateUserMessage(convId, idemKey, new string('a', AIMessage.MaxContentLength)).IsSuccess);

        Assert.Equal(
            AiErrors.InvalidMessageContent,
            AIMessage.CreateUserMessage(convId, idemKey, "   ").Error);
        Assert.Equal(
            AiErrors.InvalidMessageContent,
            AIMessage.CreateUserMessage(convId, idemKey, new string('a', AIMessage.MaxContentLength + 1)).Error);

        Assert.Throws<ArgumentException>(() => AIMessage.CreateUserMessage(Guid.Empty, idemKey, "hi"));
        Assert.Throws<ArgumentException>(() => AIMessage.CreateUserMessage(convId, Guid.Empty, "hi"));
    }

    [Fact]
    public void CreateAssistantMessage_ShouldDeduplicateSuggestions_AndEnforceLimits()
    {
        var convId = Guid.CreateVersion7();
        var idemKey = Guid.CreateVersion7();
        var ekip1 = Guid.CreateVersion7();
        var ekip2 = Guid.CreateVersion7();

        var result = AIMessage.CreateAssistantMessage(
            convId,
            idemKey,
            "  Here are great matches  ",
            tokensUsed: 320,
            suggestedEkipIds: [ekip1, ekip2, ekip1]);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.SentByUser);
        Assert.Equal("Here are great matches", result.Value.Content);
        Assert.Equal(320, result.Value.TokensUsed);
        Assert.Equal([ekip1, ekip2], result.Value.SuggestedEkipIds);

        Assert.Equal(
            AiErrors.InvalidTokensUsed,
            AIMessage.CreateAssistantMessage(convId, idemKey, "reply", -5).Error);

        Assert.Equal(
            AiErrors.InvalidSuggestedEkips,
            AIMessage.CreateAssistantMessage(convId, idemKey, "reply", 10, [Guid.Empty]).Error);

        var tooMany = Enumerable.Range(0, AIMessage.MaxSuggestedEkips + 1)
            .Select(_ => Guid.CreateVersion7())
            .ToArray();

        Assert.Equal(
            AiErrors.InvalidSuggestedEkips,
            AIMessage.CreateAssistantMessage(convId, idemKey, "reply", 10, tooMany).Error);
    }
}