using Google.Cloud.PubSub.V1;
using InventoryReservation.Worker.Services;

namespace InventoryReservation.Worker.Workers;

public sealed class InventorySubscriptionWorker(SubscriberClient subscriberClient,InventoryReservationHandler handler,ILogger<InventorySubscriptionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("InventorySubscriptionWorker listening on {Subscription}...",
            subscriberClient.SubscriptionName);

        await subscriberClient.StartAsync((message, token) => handler.HandleMessageAsync(message, token));
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Gracefully shutting down InventorySubscriptionWorker...");
        var shutdownOptions = new SubscriberClient.ShutdownOptions
        {
            Mode = SubscriberClient.ShutdownMode.WaitForProcessing
        };
        await subscriberClient.StopAsync(shutdownOptions,cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
