using Shared.Contracts.Requests;

namespace OrderIngest.Api.Responses;

public sealed record OrderStatusResponse(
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
    string Status,
    AddressDto ShippingAddress,
    DateTime SubmittedAtUtc,
    DateTime ProcessedAtUtc,
    IReadOnlyList<OrderLineItemResponse> Items,
    IReadOnlyList<InventoryReservationResponse> Reservations);

public sealed record OrderLineItemResponse(
    long LineNumber,
    string Sku,
    string ProductName,
    long Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    string PreferredWarehouseRegion);

public sealed record InventoryReservationResponse(
    string ReservationId,
    string Sku,
    string WarehouseRegion,
    long QuantityReserved,
    string Status,
    string? FailureReason,
    DateTime ReservedAtUtc);
