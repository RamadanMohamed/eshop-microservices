using Microsoft.AspNetCore.Mvc;

namespace Shopping.Web.Services;

/// <summary>
/// Product images are either files under wwwroot/images/product (products created here) or absolute URLs
/// (products imported from the product feed). Views call <c>Url.ProductImage(...)</c> for both.
/// </summary>
public static class ProductImages
{
    private const string Placeholder = "~/images/placeholder.png";

    public static bool IsRemote(string? image) =>
        image is not null && (image.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                              || image.StartsWith("http://", StringComparison.OrdinalIgnoreCase));

    /// <param name="large">For local files, use the large variant ("product-1.png" → "productx1.png").</param>
    public static string ProductImage(this IUrlHelper url, string? image, bool large = false)
    {
        if (string.IsNullOrWhiteSpace(image))
            return url.Content(Placeholder);
        if (IsRemote(image))
            return image;
        return url.Content($"~/images/product/{(large ? image.Replace('-', 'x') : image)}");
    }
}
