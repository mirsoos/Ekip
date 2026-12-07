using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Events.User;
using MassTransit;

namespace Ekip.Application.Consumers.User;

public sealed class UserProfileUpdatedConsumer(
    ICacheService cacheService) : IConsumer<UserProfileUpdatedDomainEvent>
{
    public async Task Consume(ConsumeContext<UserProfileUpdatedDomainEvent> context)
    {
        var cacheKey = RedisSchemaKey.UserProfile(context.Message.UserId);
        await cacheService.RemoveAsync(cacheKey, context.CancellationToken);
    }
}
