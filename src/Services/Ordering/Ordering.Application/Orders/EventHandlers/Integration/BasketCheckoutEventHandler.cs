using BuildingBlocks.Messaging.Events;
using MassTransit;
using Ordering.Application.Orders.Commands.CreateOrder;

namespace Ordering.Application.Orders.EventHandlers.Integration;
public class BasketCheckoutEventHandler
    (ISender sender, IApplicationDbContext dbContext, ILogger<BasketCheckoutEventHandler> logger)
    : IConsumer<BasketCheckoutEvent>
{
    public async Task Consume(ConsumeContext<BasketCheckoutEvent> context)
    {
        // TODO: Create new order and start order fullfillment process
        logger.LogInformation("Integration Event handled: {IntegrationEvent}", context.Message.GetType().Name);

        await EnsureProductsExist(context.Message.Items, context.CancellationToken);

        var command = MapToCreateOrderCommand(context.Message);
        await sender.Send(command, context.CancellationToken);
    }

    // OrderItem has a foreign key to Ordering's own Products table, which only has the seeded
    // products. Add any product Ordering hasn't seen yet, using the name/price Basket got from Catalog
    private async Task EnsureProductsExist(List<BasketCheckoutItem> items, CancellationToken cancellationToken)
    {
        foreach (var item in items.DistinctBy(i => i.ProductId))
        {
            var productId = ProductId.Of(item.ProductId);
            if (await dbContext.Products.FindAsync([productId], cancellationToken) is null)
                dbContext.Products.Add(Product.Create(productId, item.ProductName, item.UnitPrice));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private CreateOrderCommand MapToCreateOrderCommand(BasketCheckoutEvent message)
    {
        // Create full order with incoming event data
        var addressDto = new AddressDto(message.FirstName, message.LastName, message.EmailAddress, message.AddressLine, message.Country, message.State, message.ZipCode);
        // Shared enum from BuildingBlocks.Contracts; CreateOrderCommandValidator rejects unknown values
        var paymentDto = new PaymentDto(message.PaymentMethod);
        var orderId = Guid.NewGuid();

        var orderDto = new OrderDto(
            Id: orderId,
            CustomerId: message.CustomerId,
            OrderName: message.UserName,
            ShippingAddress: addressDto,
            BillingAddress: addressDto,
            Payment: paymentDto,
            Status: Ordering.Domain.Enums.OrderStatus.Pending,
            // The basket's real items, priced by Basket at checkout (discount already applied)
            OrderItems: message.Items
                .Select(i => new OrderItemDto(orderId, i.ProductId, i.Quantity, i.Price))
                .ToList());

        return new CreateOrderCommand(orderDto);
    }
}
