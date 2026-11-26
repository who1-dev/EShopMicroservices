using BuildingBlocks.Contracts.Enums;

namespace Basket.API.Dtos
{
    // UserName, CustomerId and the real TotalPrice are set server-side (token + BasketPricer)
    public class BasketCheckoutDto
    {
        // The total the customer saw. If prices changed since then, checkout returns 409
        // instead of silently charging a different amount
        public decimal ExpectedTotalPrice { get; set; } = default!;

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
}
