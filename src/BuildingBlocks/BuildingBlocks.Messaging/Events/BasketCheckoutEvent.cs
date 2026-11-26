using BuildingBlocks.Contracts.Enums;

namespace BuildingBlocks.Messaging.Events;
public record BasketCheckoutEvent : IntegrationEvent
{
    public string UserName { get; set; } = default!;
    public Guid CustomerId { get; set; } = default!;
    public decimal TotalPrice { get; set; } = default!;

    // Priced by Basket at checkout time from Catalog + Discount, never by the client
    public List<BasketCheckoutItem> Items { get; set; } = new();

    // Shipping and BillingAddress
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public string EmailAddress { get; set; } = default!;
    public string AddressLine { get; set; } = default!;
    public string Country { get; set; } = default!;
    public string State { get; set; } = default!;
    public string ZipCode { get; set; } = default!;

    // Payment: only the method. Card data never enters the system (no PAN/CVV storage, PCI DSS)
    public PaymentMethod PaymentMethod { get; set; } = default!;
}

public record BasketCheckoutItem
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string Color { get; set; } = default!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }   // Catalog price
    public decimal Discount { get; set; }    // Discount.Grpc amount
    public decimal Price { get; set; }       // UnitPrice - Discount, never below 0
}