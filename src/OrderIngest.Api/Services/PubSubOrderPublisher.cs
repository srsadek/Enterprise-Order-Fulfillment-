using Google.Cloud.PubSub.V1;
using Google.Protobuf;
using Shared.Contracts.Events;
using System.Text.Json;

namespace OrderIngest.Api.Services
{
    public sealed class PubSubOrderPublisher(PublisherClient publisherClient)
    {
        public async Task<string> PublishOrderSubmittedAsync(OrderSubmittedEvent orderEvent, CancellationToken cancellationToken)
        {
            var jsonPayload = JsonSerializer.Serialize(orderEvent);

            var pubSubMessage = new PubsubMessage
            {
                Data = ByteString.CopyFromUtf8(jsonPayload),
                Attributes =
            {
                { "eventType", nameof(OrderSubmittedEvent) },
                { "correlationId", orderEvent.CorrelationId },
                { "orderId", orderEvent.OrderId },
                { "customerTier", orderEvent.CustomerTier }
            }
            };

            return await publisherClient.PublishAsync(pubSubMessage);
        }

    }
}
