using Shared.Contracts.Requests;

namespace Shared.Contracts.Events
{
    public record OrderConfirmedEvent(
        string OrderId,
        string CorrelationId,
        string CustomerId,
        string CustomerTier,
        decimal TotalAmount,
        List<OrderItemRequestDto> Items,
        DateTime ConfirmedAtUtc);

}
