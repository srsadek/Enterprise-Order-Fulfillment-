namespace Shared.Contracts.Requests
{
    public record CreateOrderRequest(
        string CustomerId,
        string CustomerEmail,
        string CustomerTier,
        string PaymentMethod,
        string Currency,
        AddressDto Address,
        List<OrderItemRequestDto> Items);

}
