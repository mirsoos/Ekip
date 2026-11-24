namespace Ekip.Domain.Enums.Billing;
public enum PaymentStatus
{
    Pending = 1,
    Succeeded,
    Failed,
    Refunded,
    Expired
}