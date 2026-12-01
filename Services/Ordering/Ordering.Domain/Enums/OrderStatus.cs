
namespace Ordering.Domain.Enums;

public enum OrderStatus
{
	Draft = 1,
	Pending = 2,            // created; stock, points and payment being processed
	Completed = 3,          // delivered to the customer
	Cancelled = 4,
	Paid = 5,               // stock reserved and payment taken; awaiting shipment
	Shipped = 6,
	PartiallyReturned = 7,
	Returned = 8
}
