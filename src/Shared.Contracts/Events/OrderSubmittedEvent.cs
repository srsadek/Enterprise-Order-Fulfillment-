using Shared.Contracts.Requests;

namespace Shared.Contracts.Events
{
    public record OrderSubmittedEvent(
        string OrderId,
        string CorrelationId,
        string CustomerId,
        string CustomerEmail,
        string CustomerTier,
        string PaymentMethod,
        string Currency,
        decimal Subtotal,
        decimal TaxAmount,
        decimal TotalAmount,
        AddressDto Address,
        List<OrderItemRequestDto> Items,
        DateTime SubmittedAtUtc);

}
