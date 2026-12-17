using Google.Cloud.Spanner.Data;
using Google.Cloud.Spanner.V1;
using OrderIngest.Api.Responses;
using Shared.Contracts.Requests;
using Shared.Data.Spanner;

namespace OrderIngest.Api.Repositories;

public sealed class OrderQueryRepository(ISpannerDbExecutor db)
{
    public async Task<OrderStatusResponse?> GetOrderByIdAsync(string orderId, CancellationToken ct)
    {
        var orderParam = new SpannerParameterCollection { { "orderId", SpannerDbType.String, orderId } };

        var orderRow = await db.QuerySingleOrDefaultAsync(
            """
            SELECT OrderId, CorrelationId, CustomerId, CustomerEmail, CustomerTier,
                   PaymentMethod, Currency, Subtotal, TaxAmount, TotalAmount,
                   ShippingStreet, ShippingCity, ShippingState, ShippingPostalCode, ShippingCountry,
                   Status, SubmittedAtUtc, ProcessedAtUtc
            FROM Orders
            WHERE OrderId = @orderId
            """,
            r => new
            {
                OrderId = r.GetFieldValue<string>("OrderId"),
                CorrelationId = r.GetFieldValue<string>("CorrelationId"),
                CustomerId = r.GetFieldValue<string>("CustomerId"),
                CustomerEmail = r.GetFieldValue<string>("CustomerEmail"),
                CustomerTier = r.GetFieldValue<string>("CustomerTier"),
                PaymentMethod = r.GetFieldValue<string>("PaymentMethod"),
                Currency = r.GetFieldValue<string>("Currency"),
                Subtotal = ReadDecimal(r, "Subtotal"),
                TaxAmount = ReadDecimal(r, "TaxAmount"),
                TotalAmount = ReadDecimal(r, "TotalAmount"),
                Address = new AddressDto(
                    r.GetFieldValue<string>("ShippingStreet"),
                    r.GetFieldValue<string>("ShippingCity"),
                    r.GetFieldValue<string>("ShippingState"),
                    r.GetFieldValue<string>("ShippingPostalCode"),
                    r.GetFieldValue<string>("ShippingCountry")),
                Status = r.GetFieldValue<string>("Status"),
                SubmittedAtUtc = r.GetFieldValue<DateTime>("SubmittedAtUtc"),
                ProcessedAtUtc = r.GetFieldValue<DateTime>("ProcessedAtUtc")
            },
            orderParam,
            ct: ct);

        if (orderRow is null)
            return null;

        var items = await db.QueryAsync(
            """
            SELECT LineNumber, Sku, ProductName, Quantity, UnitPrice, LineTotal, PreferredWarehouseRegion
            FROM OrderItems
            WHERE OrderId = @orderId
            ORDER BY LineNumber
            """,
            r => new OrderLineItemResponse(
                LineNumber: r.GetFieldValue<long>("LineNumber"),
                Sku: r.GetFieldValue<string>("Sku"),
                ProductName: r.GetFieldValue<string>("ProductName"),
                Quantity: r.GetFieldValue<long>("Quantity"),
                UnitPrice: ReadDecimal(r, "UnitPrice"),
                LineTotal: ReadDecimal(r, "LineTotal"),
                PreferredWarehouseRegion: r.GetFieldValue<string>("PreferredWarehouseRegion")),
            new SpannerParameterCollection { { "orderId", SpannerDbType.String, orderId } },
            ct: ct);

        var reservations = await db.QueryAsync(
            """
            SELECT ReservationId, Sku, WarehouseRegion, QuantityReserved, Status, FailureReason, ReservedAtUtc
            FROM InventoryReservations
            WHERE OrderId = @orderId
            ORDER BY ReservedAtUtc
            """,
            r => new InventoryReservationResponse(
                ReservationId: r.GetFieldValue<string>("ReservationId"),
                Sku: r.GetFieldValue<string>("Sku"),
                WarehouseRegion: r.GetFieldValue<string>("WarehouseRegion"),
                QuantityReserved: r.GetFieldValue<long>("QuantityReserved"),
                Status: r.GetFieldValue<string>("Status"),
                FailureReason: r.IsDBNull(r.GetOrdinal("FailureReason"))
                    ? null
                    : r.GetFieldValue<string>("FailureReason"),
                ReservedAtUtc: r.GetFieldValue<DateTime>("ReservedAtUtc")),
            new SpannerParameterCollection { { "orderId", SpannerDbType.String, orderId } },
            ct: ct);

        return new OrderStatusResponse(
            OrderId: orderRow.OrderId,
            CorrelationId: orderRow.CorrelationId,
            CustomerId: orderRow.CustomerId,
            CustomerEmail: orderRow.CustomerEmail,
            CustomerTier: orderRow.CustomerTier,
            PaymentMethod: orderRow.PaymentMethod,
            Currency: orderRow.Currency,
            Subtotal: orderRow.Subtotal,
            TaxAmount: orderRow.TaxAmount,
            TotalAmount: orderRow.TotalAmount,
            Status: orderRow.Status,
            ShippingAddress: orderRow.Address,
            SubmittedAtUtc: orderRow.SubmittedAtUtc,
            ProcessedAtUtc: orderRow.ProcessedAtUtc,
            Items: items,
            Reservations: reservations);
    }

    private static decimal ReadDecimal(SpannerDataReader reader, string column) =>
        reader.GetFieldValue<SpannerNumeric>(column).ToDecimal(LossOfPrecisionHandling.Throw);
}
