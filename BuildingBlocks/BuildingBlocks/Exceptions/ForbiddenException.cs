
namespace BuildingBlocks.Exceptions
{
	/// <summary>The caller is signed in but not allowed to touch this resource (returned as 403).</summary>
	public class ForbiddenException : Exception
	{
		public ForbiddenException(string message = "You don't have access to this resource.") : base(message)
		{
		}
	}
}
