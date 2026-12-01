namespace Shopping.Web.Services;

public interface IOrderingService
{
    [Get("/ordering-service/orders?PageIndex={pageIndex}&PageSize={pageSize}")]
    Task<GetOrdersResponse> GetOrders(int? pageIndex = 1, int? pageSize = 10);

    [Get("/ordering-service/orders/{orderName}")]
    Task<GetOrdersByNameResponse> GetOrdersByName(string orderName);

    [Get("/ordering-service/order/customer/{customerId}")]
    Task<GetOrdersByCustomerResponse> GetOrdersByCustomer(Guid customerId);

    [Get("/ordering-service/orders/{orderId}")]
    Task<GetOrderByIdResponse> GetOrder(Guid orderId);

    [Post("/ordering-service/orders/{orderId}/cancel")]
    Task<CancelOrderResponse> CancelOrder(Guid orderId, CancelOrderRequest request);

    [Post("/ordering-service/orders/{orderId}/returns")]
    Task<RequestReturnResponse> RequestReturn(Guid orderId, RequestReturnRequest request);

    [Get("/ordering-service/orders/{orderId}/returns")]
    Task<GetReturnsResponse> GetReturnsByOrder(Guid orderId);

    [Get("/ordering-service/returns/customer/{customerId}")]
    Task<GetReturnsResponse> GetReturnsByCustomer(Guid customerId);
}
