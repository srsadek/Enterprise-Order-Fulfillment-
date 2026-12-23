using Grpc.Core;
using Microsoft.AspNetCore.Mvc;
using OrderIngest.Api.Repositories;
using OrderIngest.Api.Responses;
using OrderIngest.Api.Services;
using Shared.Contracts.Requests;

namespace OrderIngest.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/orders", HandleCreateOrderAsync)
           .WithName("CreateOrder");

        app.MapGet("/api/orders/{orderId}", HandleGetOrderByIdAsync)
           .WithName("GetOrderById");

        return app;
    }

    private static async Task<IResult> HandleCreateOrderAsync(
        [FromBody] CreateOrderRequest request,
        HttpContext httpContext,
        OrderEnrichmentService enrichmentService,
        PubSubOrderPublisher publisher,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("OrderEndpoints");

        var correlationId = httpContext.Request.Headers["X-Correlation-ID"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.NewGuid().ToString("N");
        }

        var (isValid, errorMessage) = enrichmentService.Validate(request);
        if (!isValid)
        {
            logger.LogWarning("Order validation failed [CorrelationId: {CorrelationId}]: {Error}", correlationId, errorMessage);
            return Results.BadRequest(new { correlationId, error = errorMessage });
        }

        var submittedEvent = enrichmentService.CreateSubmittedEvent(request, correlationId);

        string messageId;
        try
        {
            messageId = await publisher.PublishOrderSubmittedAsync(submittedEvent, cancellationToken);
        }
        catch (RpcException ex)
        {
            logger.LogError(
                ex,
                "Failed to publish OrderSubmittedEvent [OrderId: {OrderId}, CorrelationId: {CorrelationId}, GrpcStatus: {StatusCode}]",
                submittedEvent.OrderId, correlationId, ex.StatusCode);

            httpContext.Response.Headers["X-Correlation-ID"] = correlationId;

            return Results.Json(
                new
                {
                    orderId = submittedEvent.OrderId,
                    correlationId,
                    status = "SERVICE_UNAVAILABLE",
                    error = "Order messaging service is temporarily unavailable. Please retry your request shortly."
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        logger.LogInformation(
            "Published OrderSubmittedEvent [OrderId: {OrderId}, CorrelationId: {CorrelationId}, PubSubMessageId: {MessageId}]",
            submittedEvent.OrderId, correlationId, messageId);

        httpContext.Response.Headers["X-Correlation-ID"] = correlationId;

        var response = new OrderAcceptedResponse(
            OrderId: submittedEvent.OrderId,
            CorrelationId: correlationId,
            Status: "ACCEPTED",
            TotalAmount: submittedEvent.TotalAmount,
            Message: "Order accepted for asynchronous fulfillment.");

        return Results.Accepted($"/api/orders/{submittedEvent.OrderId}", response);
    }

    private static async Task<IResult> HandleGetOrderByIdAsync(
        string orderId,
        OrderQueryRepository repository,
        CancellationToken cancellationToken)
    {
        var order = await repository.GetOrderByIdAsync(orderId, cancellationToken);
        return order is null
            ? Results.NotFound(new { orderId, message = "Order not found." })
            : Results.Ok(order);
    }
}
