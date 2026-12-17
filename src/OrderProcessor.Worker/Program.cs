using Google.Api.Gax;
using Google.Cloud.PubSub.V1;
using OrderProcessor.Worker.Repositories;
using OrderProcessor.Worker.Services;
using OrderProcessor.Worker.Workers;
using Shared.Contracts.Constants;
using Shared.Data;

var builder = Host.CreateApplicationBuilder(args);

var projectId = Environment.GetEnvironmentVariable("GCP_PROJECT_ID") ?? GcpTopology.DefaultProjectId;

// 1. Spanner connection builder
builder.Services.AddSpannerExecutor(GcpTopology.GetSpannerConnectionString(projectId));
builder.Services.AddSingleton<SpannerOrderRepository>();

// 2. Pub/Sub Subscriber (consumes orders-submitted)
builder.Services.AddSingleton(_ => new SubscriberClientBuilder
{
    SubscriptionName = SubscriptionName.FromProjectSubscription(projectId, GcpTopology.OrdersSubmittedProcessorSub),
    EmulatorDetection = EmulatorDetection.EmulatorOnly
}.Build());

// 3. Pub/Sub Publishers (orders-confirmed & orders-dlq) & Application Services
builder.Services.AddSingleton(sp =>
{
    var confirmedPub = new PublisherClientBuilder
    {
        TopicName = TopicName.FromProjectTopic(projectId, GcpTopology.OrdersConfirmedTopic),
        EmulatorDetection = EmulatorDetection.EmulatorOnly
    }.Build();

    var dlqPub = new PublisherClientBuilder
    {
        TopicName = TopicName.FromProjectTopic(projectId, GcpTopology.OrdersDlqTopic),
        EmulatorDetection = EmulatorDetection.EmulatorOnly
    }.Build();

    return new OrderEventPublisher(confirmedPub, dlqPub);
});

builder.Services.AddSingleton<OrderProcessingHandler>();
builder.Services.AddHostedService<OrderSubscriptionWorker>();

var host = builder.Build();
await host.RunAsync();
