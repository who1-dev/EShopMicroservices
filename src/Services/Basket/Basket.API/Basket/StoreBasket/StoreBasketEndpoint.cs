namespace Basket.API.Baskets.StoreBasket;

// The client only says what and how many. There is no Price, ProductName or UserName to bind
public record StoreBasketRequest(List<StoreBasketItemRequest> Items);
public record StoreBasketResponse(string UserName);

public class StoreBasketEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/basket", async (StoreBasketRequest request, ClaimsPrincipal user, ISender sender) =>
        {
            var command = new StoreBasketCommand(request.Items, user.GetUserId());
            var result = await sender.Send(command);

            var response = result.Adapt<StoreBasketResponse>();

            return Results.Created("/basket", response);
        })
            .RequireAuthorization(EshopPolicies.Authenticated)
            .WithName("StoreBasket")
            .Produces<StoreBasketResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithSummary("Store Basket")
            .WithDescription("Store Basket");
    }
}
