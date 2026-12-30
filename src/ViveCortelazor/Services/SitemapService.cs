using Microsoft.Extensions.Options;
using System.Xml.Linq;
using ViveCortelazor.Models;
using ViveCortelazor.Options;

namespace ViveCortelazor.Services;

public class SitemapService(IContentService contentService, IOptions<WebSettings> options) : ISitemapService
{
    private const int BlogPageSize = 10;
    private readonly string _host = options.Value.Host;

    public XDocument GetSitemap()
    {
        var urls = AddHomeRoutes();
        urls.AddRange(AddAccommodations());
        urls.AddRange(AddPages());
        urls.AddRange(AddBlog());

        XNamespace xmlns = "http://www.sitemaps.org/schemas/sitemap/0.9";

        return new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(xmlns + "urlset", new XAttribute("xmlns", xmlns),
                urls.Select(url =>
                {
                    var urlElement = new XElement(xmlns + "url",
                        new XElement(xmlns + "loc", url.Loc));

                    if (url.LastMod.HasValue)
                    {
                        urlElement.Add(new XElement(xmlns + "lastmod", url.LastMod.Value.ToString("yyyy-MM-ddTHH:mm:ssZ")));
                    }

                    urlElement.Add(
                        new XElement(xmlns + "changefreq", url.ChangeFreq),
                        new XElement(xmlns + "priority", url.Priority));

                    return urlElement;
                })
            )
        );
    }

    private sealed record SitemapUrl(string Loc, DateTime? LastMod, string ChangeFreq, double Priority);

    private List<SitemapUrl> AddHomeRoutes()
    {
        return
        [
            new($"{_host}/en", null, "monthly", 1.0),
            new($"{_host}/es", null, "monthly", 1.0)
        ];
    }

    private List<SitemapUrl> AddAccommodations()
    {
        return
        [
            new($"{_host}/en/where-to-sleep", null, "monthly", 0.9),
            new($"{_host}/es/donde-dormir", null, "monthly", 0.9)
        ];
    }

    private List<SitemapUrl> AddPages()
    {
        List<SitemapUrl> sitemapUrls = [];

        var pages = contentService.GetContentList("Content/Pages", "es");

        foreach (var page in pages)
        {
            sitemapUrls.Add(new SitemapUrl($"{_host}/es/{page.Slug}", null, "monthly", 0.8));
        }

        pages = contentService.GetContentList("Content/Pages", "en");

        foreach (var page in pages)
        {
            sitemapUrls.Add(new SitemapUrl($"{_host}/en/{page.Slug}", null, "monthly", 0.8));
        }

        return sitemapUrls;
    }

    private List<SitemapUrl> AddBlog()
    {
        List<SitemapUrl> sitemapUrls = new();

        var esPosts = contentService.GetContentList("Content/Blog", "es");
        AddBlogPosts(sitemapUrls, esPosts, "es");

        var enPosts = contentService.GetContentList("Content/Blog", "en");
        AddBlogPosts(sitemapUrls, enPosts, "en");

        sitemapUrls.Add(new($"{_host}/en/blog", null, "monthly", 0.7));
        sitemapUrls.Add(new($"{_host}/es/blog", null, "monthly", 0.7));

        AddBlogPagination(sitemapUrls, esPosts.Count, "es");
        AddBlogPagination(sitemapUrls, enPosts.Count, "en");

        return sitemapUrls;
    }

    private void AddBlogPosts(List<SitemapUrl> sitemapUrls, IReadOnlyList<ContentViewModel> posts, string lang)
    {
        foreach (var post in posts)
        {
            sitemapUrls.Add(new(
                $"{_host}/{lang}/blog/{post.Slug}",
                ToLastMod(post.Date),
                "monthly",
                0.7));
        }
    }

    private void AddBlogPagination(List<SitemapUrl> sitemapUrls, int postCount, string lang)
    {
        int numPagesPosts = (postCount + BlogPageSize - 1) / BlogPageSize;

        for (int page = 2; page <= numPagesPosts; page++)
        {
            sitemapUrls.Add(new($"{_host}/{lang}/blog/{page}", null, "monthly", 0.6));
        }
    }

    private static DateTime? ToLastMod(DateOnly date)
    {
        return date == default
            ? null
            : date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    }
}
