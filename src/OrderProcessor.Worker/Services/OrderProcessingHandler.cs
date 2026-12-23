using Google.Cloud.PubSub.V1;
using Grpc.Core;
using OrderProcessor.Worker.Repositories;
using Shared.Contracts.Events;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace OrderProcessor.Worker.Services
{
    public sealed class OrderProcessingHandler(
    SpannerOrderRepository repository,
    OrderEventPublisher eventPublisher,
    ILogger<OrderProcessingHandler> logger)
    {
        public async Task<SubscriberClient.Reply> HandleMessageAsync(PubsubMessage message, CancellationToken cancellationToken)
        {
            var rawPayload = message.Data.ToStringUtf8();
            var correlationId = message.Attributes.GetValueOrDefault("correlationId", "UNKNOWN");
            var orderId = message.Attributes.GetValueOrDefault("orderId", "UNKNOWN");

            OrderSubmittedEvent? orderEvent;
            try
            {
                orderEvent = JsonSerializer.Deserialize<OrderSubmittedEvent>(rawPayload);
                if (orderEvent is null || orderEvent.Items.Count == 0 || orderEvent.TotalAmount <= 0)
                {
                    return await TryRouteToDlqAndAckAsync(orderId, correlationId, "Invalid or incomplete order payload.", rawPayload);
                }
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Malformed JSON received [CorrelationId: {CorrelationId}]", correlationId);
                return await TryRouteToDlqAndAckAsync(orderId, correlationId, $"JSON deserialization error: {ex.Message}", rawPayload);
            }

            // Persist atomically to Cloud Spanner
            var isNewOrder = await repository.SaveOrderIfNotExistsAsync(orderEvent, cancellationToken);
            if (!isNewOrder)
            {
                logger.LogInformation("Duplicate OrderSubmittedEvent ignored [OrderId: {OrderId}, CorrelationId: {CorrelationId}]",
                    orderEvent.OrderId, orderEvent.CorrelationId);
                return SubscriberClient.Reply.Ack;
            }

            // Publish downstream event for inventory reservation
            var confirmedEvent = new OrderConfirmedEvent(
                OrderId: orderEvent.OrderId,
                CorrelationId: orderEvent.CorrelationId,
                CustomerId: orderEvent.CustomerId,
                CustomerTier: orderEvent.CustomerTier,
                TotalAmount: orderEvent.TotalAmount,
                Items: orderEvent.Items,
                ConfirmedAtUtc: DateTime.UtcNow);

            try
            {
                await eventPublisher.PublishConfirmedAsync(confirmedEvent);
            }
            catch (RpcException ex)
            {
                logger.LogError(
                    ex,
                    "Failed to publish OrderConfirmedEvent; nacking message for retry [OrderId: {OrderId}, CorrelationId: {CorrelationId}, GrpcStatus: {StatusCode}]",
                    orderEvent.OrderId, orderEvent.CorrelationId, ex.StatusCode);
                return SubscriberClient.Reply.Nack;
            }

            logger.LogInformation("Order persisted and confirmed [OrderId: {OrderId}, CorrelationId: {CorrelationId}]",
                orderEvent.OrderId, orderEvent.CorrelationId);

            return SubscriberClient.Reply.Ack;
        }

        private async Task<SubscriberClient.Reply> TryRouteToDlqAndAckAsync(
            string orderId, string correlationId, string reason, string rawPayload)
        {
            logger.LogWarning("Routing message to DLQ [OrderId: {OrderId}, CorrelationId: {CorrelationId}]: {Reason}",
                orderId, correlationId, reason);

            var rejectedEvent = new OrderRejectedEvent(
                OrderId: orderId,
                CorrelationId: correlationId,
                Reason: reason,
                RawPayload: rawPayload,
                RejectedAtUtc: DateTime.UtcNow);

            try
            {
                await eventPublisher.PublishToDlqAsync(rejectedEvent);
                return SubscriberClient.Reply.Ack;
            }
            catch (RpcException ex)
            {
                logger.LogError(
                    ex,
                    "Failed to publish OrderRejectedEvent to DLQ; nacking message for retry [OrderId: {OrderId}, CorrelationId: {CorrelationId}, GrpcStatus: {StatusCode}]",
                    orderId, correlationId, ex.StatusCode);
                return SubscriberClient.Reply.Nack;
            }
        }
    }
}
