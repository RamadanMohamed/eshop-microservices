
namespace Ordering.Domain.Exceptions
{
	/// <summary>A business rule was broken (e.g. shipping an unpaid order). Returned to callers as 400.</summary>
	public class DomainException : Exception
	{
		public DomainException(string message)
			: base(message)
		{ }
	}
}
