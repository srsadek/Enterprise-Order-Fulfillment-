using Google.Api.Gax;
using Google.Api.Gax.ResourceNames;
using Google.Cloud.Spanner.Admin.Database.V1;
using Google.Cloud.Spanner.Admin.Instance.V1;
using Google.Cloud.Spanner.Common.V1;
using Grpc.Core;
using Shared.Contracts.Constants;
using System;
using System.Collections.Generic;
using System.Text;

namespace EmulatorProvisioner.Services
{
    public sealed class SpannerSchemaProvisioner(string projectId)
    {
        public async Task ProvisionAsync()
        {
            await CreateInstanceAsync();
            await CreateDatabaseAndTablesAsync();
        }

        private async Task CreateInstanceAsync()
        {
            var instanceAdmin = await new InstanceAdminClientBuilder
            {
                EmulatorDetection = EmulatorDetection.EmulatorOnly
            }.BuildAsync();

            try
            {
                var operation = await instanceAdmin.CreateInstanceAsync(new CreateInstanceRequest
                {
                    Parent = ProjectName.FromProject(projectId).ToString(),
                    InstanceId = GcpTopology.SpannerInstanceId,
                    Instance = new Instance
                    {
                        Config = $"projects/{projectId}/instanceConfigs/emulator-config",
                        DisplayName = "Local Fulfillment Instance",
                        NodeCount = 1
                    }
                });
                await operation.PollUntilCompletedAsync();
                Console.WriteLine($"[Spanner] Created instance: {GcpTopology.SpannerInstanceId}");
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.AlreadyExists)
            {
                Console.WriteLine($"[Spanner] Instance already exists: {GcpTopology.SpannerInstanceId}");
            }
        }

        private async Task CreateDatabaseAndTablesAsync()
        {
            var dbAdmin = await new DatabaseAdminClientBuilder
            {
                EmulatorDetection = EmulatorDetection.EmulatorOnly
            }.BuildAsync();

            var instanceName = InstanceName.FromProjectInstance(projectId, GcpTopology.SpannerInstanceId);

            try
            {
                var operation = await dbAdmin.CreateDatabaseAsync(new CreateDatabaseRequest
                {
                    Parent = instanceName.ToString(),
                    CreateStatement = $"CREATE DATABASE `{GcpTopology.SpannerDatabaseId}`",
                    ExtraStatements = { GetSchemaDdl() }
                });
                await operation.PollUntilCompletedAsync();
                Console.WriteLine($"[Spanner] Created database & schema: {GcpTopology.SpannerDatabaseId}");
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.AlreadyExists)
            {
                Console.WriteLine($"[Spanner] Database already exists: {GcpTopology.SpannerDatabaseId}");
            }
        }

        private static string[] GetSchemaDdl() =>
        [
            """
        CREATE TABLE Orders (
            OrderId STRING(64) NOT NULL,
            CorrelationId STRING(64) NOT NULL,
            CustomerId STRING(64) NOT NULL,
            CustomerEmail STRING(256) NOT NULL,
            CustomerTier STRING(32) NOT NULL,
            PaymentMethod STRING(32) NOT NULL,
            Currency STRING(8) NOT NULL,
            Subtotal NUMERIC NOT NULL,
            TaxAmount NUMERIC NOT NULL,
            TotalAmount NUMERIC NOT NULL,
            ShippingStreet STRING(256) NOT NULL,
            ShippingCity STRING(128) NOT NULL,
            ShippingState STRING(64) NOT NULL,
            ShippingPostalCode STRING(32) NOT NULL,
            ShippingCountry STRING(64) NOT NULL,
            Status STRING(32) NOT NULL,
            SubmittedAtUtc TIMESTAMP NOT NULL,
            ProcessedAtUtc TIMESTAMP NOT NULL
        ) PRIMARY KEY (OrderId)
        """,
        """
        CREATE TABLE OrderItems (
            OrderId STRING(64) NOT NULL,
            LineNumber INT64 NOT NULL,
            Sku STRING(64) NOT NULL,
            ProductName STRING(256) NOT NULL,
            Quantity INT64 NOT NULL,
            UnitPrice NUMERIC NOT NULL,
            LineTotal NUMERIC NOT NULL,
            PreferredWarehouseRegion STRING(32) NOT NULL
        ) PRIMARY KEY (OrderId, LineNumber),
          INTERLEAVE IN PARENT Orders ON DELETE CASCADE
        """,
        """
        CREATE TABLE InventoryStock (
            Sku STRING(64) NOT NULL,
            WarehouseRegion STRING(32) NOT NULL,
            ProductName STRING(256) NOT NULL,
            AvailableQuantity INT64 NOT NULL,
            ReservedQuantity INT64 NOT NULL,
            UpdatedAtUtc TIMESTAMP NOT NULL
        ) PRIMARY KEY (Sku, WarehouseRegion)
        """,
        """
        CREATE TABLE InventoryReservations (
            ReservationId STRING(64) NOT NULL,
            OrderId STRING(64) NOT NULL,
            CorrelationId STRING(64) NOT NULL,
            Sku STRING(64) NOT NULL,
            WarehouseRegion STRING(32) NOT NULL,
            QuantityReserved INT64 NOT NULL,
            Status STRING(32) NOT NULL,
            FailureReason STRING(512),
            ReservedAtUtc TIMESTAMP NOT NULL
        ) PRIMARY KEY (ReservationId)
        """
        ];

    }
}
