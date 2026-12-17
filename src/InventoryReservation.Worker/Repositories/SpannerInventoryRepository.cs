using Google.Cloud.Spanner.Data;
using Shared.Contracts.Events;
using Shared.Data;
using Shared.Data.Spanner;

namespace InventoryReservation.Worker.Repositories;

public sealed class SpannerInventoryRepository(ISpannerDbExecutor dbExecutor)
{
    public async Task<string> ReserveInventoryAsync(OrderConfirmedEvent order, CancellationToken cancellationToken)
    {
        return await dbExecutor.ExecuteInTransactionAsync(async tx =>
        {
            // STEP 1: Idempotency Check
            var existingStatus = await dbExecutor.QuerySingleOrDefaultAsync(
                "SELECT Status FROM InventoryReservations WHERE OrderId = @orderId LIMIT 1",
                reader => reader.GetString(0),
                new SpannerParameterCollection { { "orderId", SpannerDbType.String, order.OrderId } },
                tx,
                cancellationToken);

            if (!string.IsNullOrEmpty(existingStatus))
            {
                return existingStatus;
            }

            // STEP 2: Read current stock for every item in the order
            var stockSnapshots = new List<(string Sku, string Region, int RequestedQty, long Available, long Reserved, bool Exists)>();

            foreach (var item in order.Items)
            {
                var row = await dbExecutor.QuerySingleOrDefaultAsync(
                    """
                    SELECT AvailableQuantity, ReservedQuantity
                    FROM InventoryStock
                    WHERE Sku = @sku AND WarehouseRegion = @region
                    """,
                    reader => (Available: reader.GetInt64(0), Reserved: reader.GetInt64(1), Found: true),
                    new SpannerParameterCollection
                    {
                        { "sku", SpannerDbType.String, item.Sku },
                        { "region", SpannerDbType.String, item.PreferredWarehouseRegion }
                    },
                    tx,
                    cancellationToken);

                stockSnapshots.Add(row.Found
                    ? (item.Sku, item.PreferredWarehouseRegion, item.Quantity, row.Available, row.Reserved, true)
                    : (item.Sku, item.PreferredWarehouseRegion, item.Quantity, 0, 0, false));
            }

            // STEP 3: All-or-nothing stock verification
            var shortfall = stockSnapshots.FirstOrDefault(s => !s.Exists || s.Available < s.RequestedQty);
            if (shortfall != default)
            {
                var reason = !shortfall.Exists
                    ? $"SKU {shortfall.Sku} not found in region {shortfall.Region}."
                    : $"Insufficient stock for {shortfall.Sku} in {shortfall.Region}. Requested: {shortfall.RequestedQty}, Available: {shortfall.Available}.";

                await InsertReservationAuditAsync(
                    tx, order, shortfall.Sku, shortfall.Region,
                    shortfall.RequestedQty, "FAILED_INSUFFICIENT_STOCK", reason, cancellationToken);

                await UpdateOrderStatusAsync(tx, order.OrderId, "BACKORDERED", cancellationToken);
                return "BACKORDERED";
            }

            // STEP 4: Deduct stock and record reservations atomically
            var now = DateTime.UtcNow;
            foreach (var snap in stockSnapshots)
            {
                await dbExecutor.ExecuteDmlAsync(
                    """
                    UPDATE InventoryStock
                    SET AvailableQuantity = @newAvailable,
                        ReservedQuantity = @newReserved,
                        UpdatedAtUtc = @updatedAtUtc
                    WHERE Sku = @sku AND WarehouseRegion = @region
                    """,
                    new SpannerParameterCollection
                    {
                        { "newAvailable", SpannerDbType.Int64, snap.Available - snap.RequestedQty },
                        { "newReserved", SpannerDbType.Int64, snap.Reserved + snap.RequestedQty },
                        { "updatedAtUtc", SpannerDbType.Timestamp, now },
                        { "sku", SpannerDbType.String, snap.Sku },
                        { "region", SpannerDbType.String, snap.Region }
                    },
                    tx,
                    cancellationToken);

                await InsertReservationAuditAsync(
                    tx, order, snap.Sku, snap.Region,
                    snap.RequestedQty, "RESERVED", null, cancellationToken);
            }

            // STEP 5: Update parent Order status to INVENTORY_RESERVED
            await UpdateOrderStatusAsync(tx, order.OrderId, "INVENTORY_RESERVED", cancellationToken);

            return "INVENTORY_RESERVED";
        }, cancellationToken);
    }

    private Task InsertReservationAuditAsync(
        SpannerTransaction tx, OrderConfirmedEvent order, string sku,
        string region, int quantity, string status, string? failureReason, CancellationToken ct)
    {
        var reservationId = $"RES-{Guid.NewGuid():N}"[..16].ToUpperInvariant();

        return dbExecutor.InsertAsync(
            "InventoryReservations",
            new SpannerParameterCollection
            {
                { "ReservationId", SpannerDbType.String, reservationId },
                { "OrderId", SpannerDbType.String, order.OrderId },
                { "CorrelationId", SpannerDbType.String, order.CorrelationId },
                { "Sku", SpannerDbType.String, sku },
                { "WarehouseRegion", SpannerDbType.String, region },
                { "QuantityReserved", SpannerDbType.Int64, quantity },
                { "Status", SpannerDbType.String, status },
                { "FailureReason", SpannerDbType.String, (object?)failureReason ?? DBNull.Value },
                { "ReservedAtUtc", SpannerDbType.Timestamp, DateTime.UtcNow }
            },
            tx,
            ct);
    }

    private Task UpdateOrderStatusAsync(
        SpannerTransaction tx, string orderId, string newStatus, CancellationToken ct)
    {
        return dbExecutor.ExecuteDmlAsync(
            "UPDATE Orders SET Status = @status, ProcessedAtUtc = @processedAtUtc WHERE OrderId = @orderId",
            new SpannerParameterCollection
            {
                { "status", SpannerDbType.String, newStatus },
                { "processedAtUtc", SpannerDbType.Timestamp, DateTime.UtcNow },
                { "orderId", SpannerDbType.String, orderId }
            },
            tx,
            ct);
    }
}
