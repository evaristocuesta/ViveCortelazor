namespace ViveCortelazor.Extensions;

public static class SeoExtensions
{
    private const string BrandSuffix = " - Vive Cortelazor";

    public static string ToSeoTitle(this string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return title;
        }

        return title.Contains("Cortelazor", StringComparison.OrdinalIgnoreCase)
            ? title
            : $"{title}{BrandSuffix}";
    }
}
