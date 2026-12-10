
using BuildingBlocks.Pagination;

namespace Ordering.Application.Orders.Queries.GetOrders;

// Search (optional): a full order id or customer id, or part of the customer's name or email
public record GetOrdersQuery(PaginationRequest PaginationRequest, string? Search = null)
    : IQuery<GetOrdersResult>;

public record GetOrdersResult(PaginatedResult<OrderDto> Orders);
