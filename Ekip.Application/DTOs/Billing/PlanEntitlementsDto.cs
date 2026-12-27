namespace Ekip.Application.DTOs.Billing;
public sealed record PlanEntitlementsDto(
    int MaxActiveEkips,
    int DailyAiMessagesQuota,
    bool CanCreateRecurringEkips,
    bool CanCreateBusinessEkips,
    IReadOnlyDictionary<string, string> CustomPerks);