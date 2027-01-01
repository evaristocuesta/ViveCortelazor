using System.Net;
using System.Xml.Linq;
using ViveCortelazor.Services;

namespace ViveCortelazor.Tests;

[TestFixture]
public class IndexingTests
{
    private static string BaseUrl => (TestContext.Parameters["BaseUrl"] ?? string.Empty).TrimEnd('/');

    [Test]
    public async Task RobotsTxtAllowsCrawlingAndPointsToSitemap()
    {
        using HttpClient client = CreateClient();
        using HttpResponseMessage response = await client.GetAsync($"{BaseUrl}/robots.txt");
        string content = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(content, Does.Contain("User-agent: *"));
        Assert.That(content, Does.Contain("Allow: /"));
        Assert.That(content, Does.Contain("Sitemap: https://www.vivecortelazor.es/sitemap.xml"));
    }

    [Test]
    public async Task SitemapContainsAllExpectedIndexableUrls()
    {
        using HttpClient client = CreateClient();
        using HttpResponseMessage response = await client.GetAsync($"{BaseUrl}/sitemap.xml");
        string content = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        XNamespace xmlns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        XDocument sitemap = XDocument.Parse(content);
        List<string> locations = sitemap.Root!
            .Elements(xmlns + "url")
            .Select(url => url.Element(xmlns + "loc")?.Value ?? string.Empty)
            .ToList();

        Assert.That(locations, Has.All.Not.Empty);
        Assert.That(locations.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(locations.Count), "Sitemap contains duplicate URLs.");
        Assert.That(locations, Is.EquivalentTo(BuildExpectedUrls()));
        Assert.That(locations, Does.Not.Contain($"{BaseUrl}/"));
        Assert.That(locations, Does.Not.Contain($"{BaseUrl}/es/privacidad"));
        Assert.That(locations, Does.Not.Contain($"{BaseUrl}/en/privacy"));
        Assert.That(locations, Does.Not.Contain($"{BaseUrl}/es/cookies"));
        Assert.That(locations, Does.Not.Contain($"{BaseUrl}/en/cookies"));
    }

    private static HttpClient CreateClient()
    {
        return new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    private static HashSet<string> BuildExpectedUrls()
    {
        HashSet<string> urls = new(StringComparer.Ordinal)
        {
            $"{BaseUrl}/es",
            $"{BaseUrl}/en",
            $"{BaseUrl}/es/donde-dormir",
            $"{BaseUrl}/en/where-to-sleep"
        };

        ContentService contentService = new();

        foreach (string lang in new[] { "es", "en" })
        {
            foreach (var page in contentService.GetContentList("Content/Pages", lang))
            {
                urls.Add($"{BaseUrl}/{lang}/{page.Slug}");
            }

            var posts = contentService.GetContentList("Content/Blog", lang);

            foreach (var post in posts)
            {
                urls.Add($"{BaseUrl}/{lang}/blog/{post.Slug}");
            }

            urls.Add($"{BaseUrl}/{lang}/blog");

            int pageCount = (posts.Count + 9) / 10;
            for (int page = 2; page <= pageCount; page++)
            {
                urls.Add($"{BaseUrl}/{lang}/blog/{page}");
            }
        }

        return urls;
    }
}
