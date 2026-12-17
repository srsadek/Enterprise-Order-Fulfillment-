using Google.Api.Gax;
using Google.Cloud.PubSub.V1;
using InventoryReservation.Worker.Repositories;
using InventoryReservation.Worker.Services;
using InventoryReservation.Worker.Workers;
using Shared.Contracts.Constants;
using Shared.Data;

var builder = Host.CreateApplicationBuilder(args);

var projectId = Environment.GetEnvironmentVariable("GCP_PROJECT_ID") ?? GcpTopology.DefaultProjectId;

builder.Services.AddSpannerExecutor(GcpTopology.GetSpannerConnectionString(projectId));

builder.Services.AddSingleton(_ => new SubscriberClientBuilder
{
    SubscriptionName = SubscriptionName.FromProjectSubscription(projectId, GcpTopology.OrdersConfirmedInventorySub),
    EmulatorDetection = EmulatorDetection.EmulatorOnly
}.Build());

builder.Services.AddSingleton<SpannerInventoryRepository>();
builder.Services.AddSingleton<InventoryReservationHandler>();
builder.Services.AddHostedService<InventorySubscriptionWorker>();

var host = builder.Build();
await host.RunAsync();
