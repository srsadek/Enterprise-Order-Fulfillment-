using Google.Cloud.PubSub.V1;
using OrderProcessor.Worker.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace OrderProcessor.Worker.Workers
{
    public sealed class OrderSubscriptionWorker(
     SubscriberClient subscriberClient,
     OrderProcessingHandler handler,
     ILogger<OrderSubscriptionWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation("OrderSubscriptionWorker listening on {Subscription}...", subscriberClient.SubscriptionName);

            // StartAsync runs continuously until stoppingToken is triggered on container shutdown
            await subscriberClient.StartAsync((message, token) => handler.HandleMessageAsync(message, token));
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            logger.LogInformation("Gracefully shutting down OrderSubscriptionWorker...");

            var shutdownOptions = new SubscriberClient.ShutdownOptions
            {
                Mode = SubscriberClient.ShutdownMode.WaitForProcessing
            };

            await subscriberClient.StopAsync(shutdownOptions, cancellationToken);
            await base.StopAsync(cancellationToken);
        }
    }
}
