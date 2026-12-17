using EmulatorProvisioner.Services;
using Shared.Contracts.Constants;
using Shared.Data.Spanner;

var projectId = Environment.GetEnvironmentVariable("GCP_PROJECT_ID") ?? GcpTopology.DefaultProjectId;
var instanceId = Environment.GetEnvironmentVariable("SPANNER_INSTANCE_ID") ?? GcpTopology.SpannerInstanceId;
var databaseId = Environment.GetEnvironmentVariable("SPANNER_DATABASE_ID") ?? GcpTopology.SpannerDatabaseId;

Console.WriteLine($"[Provisioner] Initializing GCP Emulators for project: {projectId}");

await new PubSubProvisioner(projectId).ProvisionAsync();
await new SpannerSchemaProvisioner(projectId).ProvisionAsync();

var dbConnectionString = $"Data Source=projects/{projectId}/instances/{instanceId}/databases/{databaseId}";
var dbExecutor = new SpannerDbExecutor(dbConnectionString);
await new InventorySeeder(dbExecutor).SeedAsync();

Console.WriteLine("[Provisioner] Provisioning complete!");
