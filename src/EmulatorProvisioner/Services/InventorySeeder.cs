using Google.Cloud.Spanner.Data;
using Shared.Data.Spanner;

namespace EmulatorProvisioner.Services;

public sealed class InventorySeeder(ISpannerDbExecutor db)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        Console.WriteLine("[Spanner Seed] Checking existing InventoryStock...");

        var existingCount = await db.QuerySingleOrDefaultAsync(
            "SELECT COUNT(*) AS Cnt FROM InventoryStock",
            r => r.GetFieldValue<long>("Cnt"),
            ct: ct);

        if (existingCount > 0)
        {
            Console.WriteLine($"[Spanner Seed] InventoryStock already has {existingCount} items. Skipping.");
            return;
        }

        var initialStock = new[]
        {
            ("SKU-FLASH-001", "Limited Edition Mechanical Keyboard", "US-EAST", 50L, 0L),
            ("SKU-FLASH-002", "4K OLED Gaming Monitor", "US-WEST", 25L, 0L),
            ("SKU-FLASH-003", "Wireless Noise-Canceling Headphones", "US-CENTRAL", 100L, 0L)
        };

        await db.ExecuteInTransactionAsync(async tx =>
        {
            foreach (var (sku, name, region, availableQty, reservedQty) in initialStock)
            {
                await db.InsertAsync("InventoryStock", new SpannerParameterCollection
                {
                    { "Sku", SpannerDbType.String, sku },
                    { "ProductName", SpannerDbType.String, name },
                    { "WarehouseRegion", SpannerDbType.String, region },
                    { "AvailableQuantity", SpannerDbType.Int64, availableQty },
                    { "ReservedQuantity", SpannerDbType.Int64, reservedQty },
                    { "UpdatedAtUtc", SpannerDbType.Timestamp, DateTime.UtcNow }
                }, tx, ct);
            }
        }, ct);

        Console.WriteLine("[Spanner Seed] Seeded initial InventoryStock records.");
    }
}
