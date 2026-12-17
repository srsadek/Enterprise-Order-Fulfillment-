namespace Shared.Contracts.Requests
{
    public record OrderItemRequestDto(
        string Sku,
        string ProductName,
        int Quantity,
        decimal UnitPrice,
        string PreferredWarehouseRegion);

}
