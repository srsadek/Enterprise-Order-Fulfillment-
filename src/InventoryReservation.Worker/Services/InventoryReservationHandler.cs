using System.Text.Json;
using Google.Cloud.PubSub.V1;
using InventoryReservation.Worker.Repositories;
using Shared.Contracts.Events;

namespace InventoryReservation.Worker.Services;

public sealed class InventoryReservationHandler(
    SpannerInventoryRepository repository,
    ILogger<InventoryReservationHandler> logger)
{
    public async Task<SubscriberClient.Reply> HandleMessageAsync(PubsubMessage message, CancellationToken cancellationToken)
    {
        var rawPayload = message.Data.ToStringUtf8();
        var correlationId = message.Attributes.GetValueOrDefault("correlationId", "UNKNOWN");
        var orderId = message.Attributes.GetValueOrDefault("orderId", "UNKNOWN");

        OrderConfirmedEvent? confirmedEvent;
        try
        {
            confirmedEvent = JsonSerializer.Deserialize<OrderConfirmedEvent>(rawPayload);
            if (confirmedEvent is null)
            {
                logger.LogWarning("Null OrderConfirmedEvent payload [OrderId: {OrderId}, CorrelationId: {CorrelationId}]",
                    orderId, correlationId);
                return SubscriberClient.Reply.Ack;
            }
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Malformed OrderConfirmedEvent JSON [OrderId: {OrderId}, CorrelationId: {CorrelationId}]",
                orderId, correlationId);
            return SubscriberClient.Reply.Ack;
        }

        var finalStatus = await repository.ReserveInventoryAsync(confirmedEvent, cancellationToken);

        logger.LogInformation(
            "Inventory processing completed [OrderId: {OrderId}, CorrelationId: {CorrelationId}, FinalStatus: {Status}]",
            confirmedEvent.OrderId, confirmedEvent.CorrelationId, finalStatus);

        return SubscriberClient.Reply.Ack;
    }
}
