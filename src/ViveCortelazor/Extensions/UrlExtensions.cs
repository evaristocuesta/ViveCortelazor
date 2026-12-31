using Microsoft.AspNetCore.Mvc;
using ViveCortelazor.Services;

namespace ViveCortelazor.Extensions;

public static class UrlExtensions
{
    public static string Canonical(this IUrlHelper urlHelper, string host, RouteData routeData, string? language)
    {
        var routeParams = new RouteValueDictionary(routeData.Values)
        {
            ["lang"] = language
        };

        var url = $"{host}{urlHelper.RouteUrl(routeParams)}";
        return url;
    }

    public static string VersionedContent(this IUrlHelper urlHelper, string contentPath)
    {
        string path = urlHelper.Content(contentPath);
        ImageVersionService? imageVersionService = urlHelper.ActionContext.HttpContext.RequestServices
            .GetService(typeof(ImageVersionService)) as ImageVersionService;

        return imageVersionService?.VersionedUrl(path) ?? path;
    }

    public static string VersionedSrcSet(this IUrlHelper urlHelper, string basePath, params int[] widths)
    {
        return string.Join(", ", widths.Select(width => $"{urlHelper.VersionedContent($"~{basePath}-{width}.webp")} {width}w"));
    }
}
