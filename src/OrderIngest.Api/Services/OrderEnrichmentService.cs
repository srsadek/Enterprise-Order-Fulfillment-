using Shared.Contracts.Events;
using Shared.Contracts.Requests;

namespace OrderIngest.Api.Services;

public sealed class OrderEnrichmentService
{
    private const decimal DefaultTaxRate = 0.08m;

    public (bool IsValid, string? ErrorMessage) Validate(CreateOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerId))
            return (false, "CustomerId is required.");

        if (string.IsNullOrWhiteSpace(request.CustomerEmail))
            return (false, "CustomerEmail is required.");

        if (request.Items is null || request.Items.Count == 0)
            return (false, "Order must contain at least one item.");

        if (request.Items.Any(i => i.Quantity <= 0 || i.UnitPrice < 0))
            return (false, "All items must have a positive quantity and non-negative unit price.");

        return (true, null);
    }

    public OrderSubmittedEvent CreateSubmittedEvent(CreateOrderRequest request, string correlationId)
    {
        var orderId = $"ORD-{Guid.NewGuid():N}"[..16].ToUpperInvariant();

        var subtotal = request.Items.Sum(item => item.Quantity * item.UnitPrice);
        var taxAmount = Math.Round(subtotal * DefaultTaxRate, 2, MidpointRounding.AwayFromZero);
        var totalAmount = subtotal + taxAmount;

        return new OrderSubmittedEvent(
            OrderId: orderId,
            CorrelationId: correlationId,
            CustomerId: request.CustomerId,
            CustomerEmail: request.CustomerEmail,
            CustomerTier: string.IsNullOrWhiteSpace(request.CustomerTier) ? "STANDARD" : request.CustomerTier.ToUpperInvariant(),
            PaymentMethod: request.PaymentMethod,
            Currency: string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency.ToUpperInvariant(),
            Subtotal: subtotal,
            TaxAmount: taxAmount,
            TotalAmount: totalAmount,
            Address: request.Address,
            Items: request.Items,
            SubmittedAtUtc: DateTime.UtcNow);
    }
}
