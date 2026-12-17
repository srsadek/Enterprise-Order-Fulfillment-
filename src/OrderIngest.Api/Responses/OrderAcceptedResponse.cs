namespace OrderIngest.Api.Responses
{
    public record OrderAcceptedResponse(
    string OrderId,
    string CorrelationId,
    string Status,
    decimal TotalAmount,
    string Message);
}
