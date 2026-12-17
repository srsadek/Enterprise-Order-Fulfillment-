using Google.Cloud.PubSub.V1;
using Google.Protobuf;
using Shared.Contracts.Events;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace OrderProcessor.Worker.Services
{
    public sealed class OrderEventPublisher(
     PublisherClient confirmedPublisher,
     PublisherClient dlqPublisher)
    {
        public async Task PublishConfirmedAsync(OrderConfirmedEvent confirmedEvent)
        {
            var json = JsonSerializer.Serialize(confirmedEvent);
            var message = new PubsubMessage
            {
                Data = ByteString.CopyFromUtf8(json),
                Attributes =
                {
                    { "eventType", nameof(OrderConfirmedEvent) },
                    { "orderId", confirmedEvent.OrderId },
                    { "correlationId", confirmedEvent.CorrelationId }
                }
            };

            await confirmedPublisher.PublishAsync(message);
        }

        public async Task PublishToDlqAsync(OrderRejectedEvent rejectedEvent)
        {
            var json = JsonSerializer.Serialize(rejectedEvent);
            var message = new PubsubMessage
            {
                Data = ByteString.CopyFromUtf8(json),
                Attributes =
                {
                    { "eventType", nameof(OrderRejectedEvent) },
                    { "orderId", rejectedEvent.OrderId },
                    { "correlationId", rejectedEvent.CorrelationId },
                    { "reason", rejectedEvent.Reason }
                }
            };

            await dlqPublisher.PublishAsync(message);
        }
    }
}
