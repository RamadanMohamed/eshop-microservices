using System.Text.Json;

namespace Shopping.Web.Services;

public static class ApiErrors
{
    /// <summary>The "detail" (or "title") of a ProblemDetails error from the gateway, for showing to the user.</summary>
    public static string Message(ApiException exception)
    {
        if (exception.StatusCode == System.Net.HttpStatusCode.Forbidden)
            return "You don't have access to that.";
        if (exception.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            return "Too many requests. Please wait a moment and try again.";
        try
        {
            if (!string.IsNullOrWhiteSpace(exception.Content))
            {
                using var json = JsonDocument.Parse(exception.Content);
                foreach (var name in new[] { "detail", "Detail", "message", "Message", "title", "Title" })
                    if (json.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                        return value.GetString()!;
            }
        }
        catch (JsonException)
        {
        }
        return "Something went wrong. Please try again.";
    }
}
