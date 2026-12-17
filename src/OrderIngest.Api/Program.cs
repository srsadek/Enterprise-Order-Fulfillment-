using Google.Api.Gax;
using Google.Cloud.PubSub.V1;
using OrderIngest.Api.Endpoints;
using OrderIngest.Api.Repositories;
using OrderIngest.Api.Services;
using Shared.Contracts.Constants;
using Shared.Data;

var builder = WebApplication.CreateBuilder(args);

var projectId = Environment.GetEnvironmentVariable("GCP_PROJECT_ID") ?? GcpTopology.DefaultProjectId;
var topicName = TopicName.FromProjectTopic(projectId, GcpTopology.OrdersSubmittedTopic);

builder.Services.AddSingleton(_ => new PublisherClientBuilder
{
    TopicName = topicName,
    EmulatorDetection = EmulatorDetection.EmulatorOnly
}.Build());

builder.Services.AddSpannerExecutor(GcpTopology.GetSpannerConnectionString(projectId));
builder.Services.AddSingleton<OrderQueryRepository>();
builder.Services.AddSingleton<OrderEnrichmentService>();
builder.Services.AddSingleton<PubSubOrderPublisher>();

var app = builder.Build();

app.MapHealthEndpoints();
app.MapOrderEndpoints();

app.Run();
