using OrderIngest.Api.Services;
using Shared.Contracts.Requests;

namespace OrderFulfillment.UnitTests;

public sealed class OrderEnrichmentServiceTests
{
    private readonly OrderEnrichmentService _sut = new();

    private static CreateOrderRequest CreateValidRequest(
        string customerId = "CUST-9001",
        string customerEmail = "architect@enterprise.io",
        string customerTier = "enterprise",
        string currency = "usd",
        List<OrderItemRequestDto>? items = null) =>
        new(
            CustomerId: customerId,
            CustomerEmail: customerEmail,
            CustomerTier: customerTier,
            PaymentMethod: "WIRE_TRANSFER",
            Currency: currency,
            Address: new AddressDto("100 Cloud Way", "New York", "NY", "10001", "USA"),
            Items: items ??
            [
                new OrderItemRequestDto("SKU-FLASH-001", "Mechanical Keyboard", 2, 150.00m, "US-EAST"),
                new OrderItemRequestDto("SKU-FLASH-002", "4K OLED Monitor", 1, 899.99m, "US-WEST")
            ]);

    [Fact]
    public void Validate_ReturnsTrue_ForValidOrderRequest()
    {
        var request = CreateValidRequest();

        var (isValid, error) = _sut.Validate(request);

        Assert.True(isValid);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("", "user@enterprise.io", "CustomerId is required.")]
    [InlineData("   ", "user@enterprise.io", "CustomerId is required.")]
    [InlineData("CUST-1", "", "CustomerEmail is required.")]
    [InlineData("CUST-1", "   ", "CustomerEmail is required.")]
    public void Validate_ReturnsFalse_WhenRequiredCustomerFieldsMissing(
        string customerId, string customerEmail, string expectedError)
    {
        var request = CreateValidRequest(customerId: customerId, customerEmail: customerEmail);

        var (isValid, error) = _sut.Validate(request);

        Assert.False(isValid);
        Assert.Equal(expectedError, error);
    }

    [Fact]
    public void Validate_ReturnsFalse_WhenItemsListIsEmpty()
    {
        var request = CreateValidRequest(items: []);

        var (isValid, error) = _sut.Validate(request);

        Assert.False(isValid);
        Assert.Equal("Order must contain at least one item.", error);
    }

    [Theory]
    [InlineData(0, 10.00)]
    [InlineData(-1, 10.00)]
    [InlineData(1, -0.01)]
    public void Validate_ReturnsFalse_WhenItemQuantityOrPriceIsInvalid(int quantity, decimal unitPrice)
    {
        var request = CreateValidRequest(items:
        [
            new OrderItemRequestDto("SKU-FLASH-001", "Keyboard", quantity, unitPrice, "US-EAST")
        ]);

        var (isValid, error) = _sut.Validate(request);

        Assert.False(isValid);
        Assert.Equal("All items must have a positive quantity and non-negative unit price.", error);
    }

    [Fact]
    public void CreateSubmittedEvent_CalculatesTotalsAndNormalizesMetadata()
    {
        var request = CreateValidRequest();

        var result = _sut.CreateSubmittedEvent(request, "corr-123");

        Assert.StartsWith("ORD-", result.OrderId);
        Assert.Equal(16, result.OrderId.Length);
        Assert.Equal("corr-123", result.CorrelationId);
        Assert.Equal("ENTERPRISE", result.CustomerTier);
        Assert.Equal("USD", result.Currency);
        Assert.Equal(1199.99m, result.Subtotal);
        Assert.Equal(96.00m, result.TaxAmount);
        Assert.Equal(1295.99m, result.TotalAmount);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public void CreateSubmittedEvent_AppliesDefaults_WhenTierAndCurrencyAreBlank()
    {
        var request = CreateValidRequest(customerTier: "", currency: " ");

        var result = _sut.CreateSubmittedEvent(request, "corr-defaults");

        Assert.Equal("STANDARD", result.CustomerTier);
        Assert.Equal("USD", result.Currency);
    }
}
