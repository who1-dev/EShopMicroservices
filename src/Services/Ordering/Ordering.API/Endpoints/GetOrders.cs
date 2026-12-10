using BuildingBlocks.Pagination;
using Ordering.Application.Orders.Queries.GetOrders;

namespace Ordering.API.Endpoints;


public record GetOrdersResponse(PaginatedResult<OrderDto> Orders);

public class GetOrders : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // GET /orders?pageIndex=0&pageSize=10&search=jane
        app.MapGet("/orders", async ([AsParameters] PaginationRequest request, string? search, ISender sender) =>
        {
            var result = await sender.Send(new GetOrdersQuery(request, search));

            var response = result.Adapt<GetOrdersResponse>();

            return Results.Ok(response);
        })
            .WithName("GetOrders")
            .RequireAuthorization(EshopPolicies.Admin)
            .Produces<GetOrdersResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithSummary("Get Orders")
            .WithDescription("Get Orders");
    }
}
