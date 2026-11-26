using BuildingBlocks.Messaging.Events;
using MassTransit;

namespace Basket.API.Basket.CheckoutBasket;

public record CheckoutBasketCommand(BasketCheckoutDto BasketCheckoutDto, string UserId, Guid CustomerId)
    : ICommand<CheckoutBasketResult>;
public record CheckoutBasketResult(bool IsSuccess);

public class CheckoutBasketCommandValidator
    : AbstractValidator<CheckoutBasketCommand>
{
    public CheckoutBasketCommandValidator()
    {
        RuleFor(x => x.BasketCheckoutDto).NotNull().WithMessage("BasketCheckoutDto can't be null");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("UserId is required");
        RuleFor(x => x.CustomerId).NotEmpty().WithMessage("CustomerId is required");

        // Validate before the basket is deleted: if Ordering rejected these later in the
        // consumer, the user would lose the basket and get no order and no error
        When(x => x.BasketCheckoutDto is not null, () =>
        {
            RuleFor(x => x.BasketCheckoutDto.ExpectedTotalPrice).GreaterThanOrEqualTo(0).WithMessage("ExpectedTotalPrice can't be negative");
            RuleFor(x => x.BasketCheckoutDto.FirstName).NotEmpty().WithMessage("FirstName is required");
            RuleFor(x => x.BasketCheckoutDto.LastName).NotEmpty().WithMessage("LastName is required");
            RuleFor(x => x.BasketCheckoutDto.EmailAddress).NotEmpty().EmailAddress();
            RuleFor(x => x.BasketCheckoutDto.PaymentMethod).IsInEnum().WithMessage("PaymentMethod must be 1 (CreditCard), 2 (DebitCard), 3 (PayPal) or 4 (CashOnDelivery)");
        });
    }
}

public class CheckoutBasketHandler
    (IBasketRepository repository, BasketPricer pricer, IPublishEndpoint publishEndpoint)
    : ICommandHandler<CheckoutBasketCommand, CheckoutBasketResult>
{
    public async Task<CheckoutBasketResult> Handle(CheckoutBasketCommand command, CancellationToken cancellationToken)
    {
        var basket = await repository.GetBasket(command.UserId, cancellationToken);
        if (basket == null)
        {
            return new CheckoutBasketResult(false);
        }

        // Re-price now: the basket may have been stored days ago. Every check below runs
        // BEFORE the basket is deleted, so a failure leaves the customer's basket intact
        var priced = await pricer.Price(basket, cancellationToken);

        if (priced.UnavailableProductIds.Count > 0)
            throw new BadRequestException($"Product(s) no longer available: {string.Join(", ", priced.UnavailableProductIds)}");

        if (priced.Items.Count == 0)
            throw new BadRequestException("Basket is empty");

        if (priced.TotalPrice != command.BasketCheckoutDto.ExpectedTotalPrice)
            throw new ConflictException(
                $"Prices changed since you viewed your basket: expected {command.BasketCheckoutDto.ExpectedTotalPrice}, now {priced.TotalPrice}. Please review your basket.");

        var eventMessage = command.BasketCheckoutDto.Adapt<BasketCheckoutEvent>();
        eventMessage.UserName = command.UserId;        // identity comes from the token,
        eventMessage.CustomerId = command.CustomerId;  // not from the DTO
        eventMessage.TotalPrice = priced.TotalPrice;
        eventMessage.Items = priced.Items.Select(i => new BasketCheckoutItem
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            Color = i.Color,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice,
            Discount = i.Discount,
            Price = i.Price
        }).ToList();

        await publishEndpoint.Publish(eventMessage, cancellationToken);

        await repository.DeleteBasket(command.UserId, cancellationToken);

        return new CheckoutBasketResult(true);
    }
}
