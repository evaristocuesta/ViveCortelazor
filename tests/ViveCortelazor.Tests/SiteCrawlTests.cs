using System.Text.Json;
using ViveCortelazor.Services;
using ViveCortelazor.Tests.Infrastructure;
using ViveCortelazor.Tests.TestCases;

namespace ViveCortelazor.Tests;

[TestFixture]
public class SiteCrawlTests
{
    private static readonly Dictionary<string, int> LinksHttpErrors = new(StringComparer.Ordinal)
    {
        ["https://www.casaruralcortelazor.com/"] = 403,
        ["https://www.laflamencainn.com/"] = 403,
        ["https://www.valledelarroyo.com/"] = 417,
        ["https://barplazacortelazor.wordpress.com/"] = 403
    };

    private static SharedSiteFixture Site => SharedSiteFixture.Instance;

    private static CrawledPage GetPage(string url)
    {
        CrawledPage page = Site.GetPage(url);
        Assert.That(page.Error, Is.Null, $"Failed to crawl {url}: {page.Error}");
        return page;
    }

    [Test]
    [TestCase("", "Cortelazor la Real, Sierra de Aracena - Vive Cortelazor")]
    [TestCase("es", "Cortelazor la Real, Sierra de Aracena - Vive Cortelazor")]
    [TestCase("en", "Cortelazor la Real, Sierra de Aracena - Vive Cortelazor")]
    [TestCase("es/privacidad", "Política de privacidad - Vive Cortelazor")]
    [TestCase("en/privacy", "Privacy policy - Vive Cortelazor")]
    [TestCase("es/cookies", "Política de Cookies - Vive Cortelazor")]
    [TestCase("en/cookies", "Cookies policy - Vive Cortelazor")]
    [TestCase("es/donde-dormir", "Alojamiento rural en Cortelazor - Sierra de Aracena")]
    [TestCase("en/where-to-sleep", "Rural accommodation in Cortelazor - Sierra de Aracena")]
    [TestCase("page-no-exists", "Página no encontrada - Vive Cortelazor")]
    [TestCaseSource(typeof(HasTitleAsyncTestCases))]
    public void HasTitle(string url, string title)
    {
        CrawledPage page = GetPage(url);

        Assert.That(page.Title, Is.EqualTo(title), $"Title mismatch for {url}");
    }

    [Test]
    public void HeadingsHaveSingleH1AndNoSkippedLevels()
    {
        List<string> failures = [];

        foreach (var (url, page) in Site.Pages.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            int h1Count = page.Headings.Count(heading => heading.Level == 1);
            if (h1Count != 1)
            {
                failures.Add($"{url}: expected exactly one H1, found {h1Count}.");
            }

            int previousLevel = 0;
            foreach (HeadingSnapshot heading in page.Headings)
            {
                if (previousLevel > 0 && heading.Level > previousLevel + 1)
                {
                    failures.Add($"{url}: heading level jumps from H{previousLevel} to H{heading.Level} at \"{heading.Text}\".");
                }

                previousLevel = heading.Level;
            }
        }

        Assert.That(failures, Is.Empty, string.Join(Environment.NewLine, failures));
    }

    [Test]
    [TestCaseSource(typeof(MetaTagsTestCases))]
    public void VerifyMetaTags(string url, string expectedCanonical, Dictionary<string, string> expectedAlternates)
    {
        CrawledPage page = GetPage(url);

        Assert.That(page.Canonical, Is.EqualTo(expectedCanonical), $"Canonical link mismatch for {url}");

        foreach (var alternate in expectedAlternates)
        {
            page.Alternates.TryGetValue(alternate.Key, out string? alternateLink);
            Assert.That(alternateLink, Is.EqualTo(alternate.Value), $"Alternate link mismatch for {url} and hreflang {alternate.Key}");
        }
    }

    [Test]
    [TestCase("page-no-exists")]
    public void NotFoundPageIsNoIndex(string url)
    {
        CrawledPage page = GetPage(url);

        Assert.That(page.Robots, Is.EqualTo("noindex,follow"), $"Robots meta mismatch for {url}");
        Assert.That(page.Canonical, Is.Null.Or.Empty, $"Canonical link should not be rendered for {url}");
        Assert.That(page.StructuredData, Is.Empty, $"JSON-LD should not be rendered for {url}");
    }

    [Test]
    [TestCase("es/privacidad")]
    [TestCase("en/privacy")]
    [TestCase("es/cookies")]
    [TestCase("en/cookies")]
    public void PrivatePagesAreNoIndexFollow(string url)
    {
        CrawledPage page = GetPage(url);

        Assert.That(page.Robots, Is.EqualTo("noindex,follow"), $"Robots meta mismatch for {url}");
    }

    [Test]
    [TestCase("es")]
    [TestCase("en")]
    public void HomeHasStructuredData(string url)
    {
        using var document = GetStructuredData(url);
        string baseUrl = Site.BaseUrl.TrimEnd('/');

        var website = GetStructuredDataNode(document, "WebSite");
        Assert.That(website.GetProperty("name").GetString(), Is.EqualTo("Vive Cortelazor"));
        Assert.That(website.GetProperty("url").GetString(), Is.EqualTo($"{baseUrl}/"));

        var destination = GetStructuredDataNode(document, "TouristDestination");
        Assert.That(destination.GetProperty("name").GetString(), Is.EqualTo("Cortelazor la Real"));
        Assert.That(
            destination.GetProperty("address").GetProperty("addressLocality").GetString(),
            Is.EqualTo("Cortelazor la Real"));
    }

    [Test]
    [TestCase("es/historia", "es", "Inicio", "Historia de Cortelazor la Real")]
    [TestCase("en/history", "en", "Home", "History of Cortelazor la Real")]
    public void ContentPageHasBreadcrumbStructuredData(
        string url,
        string lang,
        string expectedHomeName,
        string expectedPageName)
    {
        using var document = GetStructuredData(url);
        string baseUrl = Site.BaseUrl.TrimEnd('/');

        var breadcrumb = GetStructuredDataNode(document, "BreadcrumbList");
        var items = breadcrumb.GetProperty("itemListElement").EnumerateArray().ToList();

        Assert.That(items, Has.Count.EqualTo(2));
        Assert.That(items[0].GetProperty("name").GetString(), Is.EqualTo(expectedHomeName));
        Assert.That(items[0].GetProperty("item").GetString(), Is.EqualTo($"{baseUrl}/{lang}"));
        Assert.That(items[1].GetProperty("name").GetString(), Is.EqualTo(expectedPageName));
        Assert.That(items[1].GetProperty("item").GetString(), Is.EqualTo($"{baseUrl}/{url}"));
    }

    [Test]
    [TestCase("es")]
    [TestCase("en")]
    public void BlogPostHasArticleStructuredData(string lang)
    {
        var post = new ContentService().GetContentList("Content/Blog", lang, 1).Single();
        string url = $"{lang}/blog/{post.Slug}";
        using var document = GetStructuredData(url);
        string baseUrl = Site.BaseUrl.TrimEnd('/');

        var article = GetStructuredDataNode(document, "BlogPosting");
        Assert.That(article.GetProperty("headline").GetString(), Is.EqualTo(post.Title));
        Assert.That(article.GetProperty("description").GetString(), Is.EqualTo(post.Description));
        Assert.That(
            article.GetProperty("datePublished").GetString(),
            Does.StartWith(post.Date.ToString("yyyy-MM-dd")));
        Assert.That(
            article.GetProperty("image").EnumerateArray().Single().GetString(),
            Does.StartWith($"{baseUrl}{post.Image}?v="));

        var breadcrumb = GetStructuredDataNode(document, "BreadcrumbList");
        var items = breadcrumb.GetProperty("itemListElement").EnumerateArray().ToList();

        Assert.That(items, Has.Count.EqualTo(3));
        Assert.That(items[1].GetProperty("name").GetString(), Is.EqualTo("Blog"));
        Assert.That(items[1].GetProperty("item").GetString(), Is.EqualTo($"{baseUrl}/{lang}/blog"));
        Assert.That(items[2].GetProperty("name").GetString(), Is.EqualTo(post.Title));
        Assert.That(items[2].GetProperty("item").GetString(), Is.EqualTo($"{baseUrl}/{lang}/blog/{post.Slug}"));
    }

    [Test]
    public async Task VerifyAllImagesExist()
    {
        var results = await Task.WhenAll(Site.ImageUrls.Select(async url => (Url: url, Result: await Site.Http.GetAsync(url))));

        Assert.Multiple(() =>
        {
            foreach (var (url, result) in results)
            {
                Assert.That(result.Error, Is.Null, $"{url} could not be requested: {result.Error}");
                if (result.Error is not null)
                {
                    continue;
                }

                Assert.That(result.StatusCode, Is.EqualTo(200), $"{url} does not exist (Status code: {result.StatusCode}).");
                if (result.StatusCode != 200)
                {
                    continue;
                }

                Assert.That(HasValidImageSignature(url, result), Is.True, $"{url} is not a valid image file.");
            }
        });
    }

    [Test]
    public async Task VerifyAllCssAndJsFilesExist()
    {
        int[] expectedStatusCodes = [200, 202, 204];
        var results = await Task.WhenAll(Site.CssAndJsUrls.Select(async url => (Url: url, Result: await Site.Http.GetAsync(url))));

        Assert.Multiple(() =>
        {
            foreach (var (url, result) in results)
            {
                Assert.That(result.Error, Is.Null, $"{url} could not be requested: {result.Error}");
                if (result.Error is not null)
                {
                    continue;
                }

                Assert.That(
                    expectedStatusCodes,
                    Does.Contain(result.StatusCode),
                    $"{url} is broken (Status code: {result.StatusCode}).");
            }
        });
    }

    [Test]
    public async Task VerifyAllLinksWork()
    {
        var results = await Task.WhenAll(Site.LinkUrls.Select(async url => (Url: url, Result: await Site.Http.GetAsync(url))));

        Assert.Multiple(() =>
        {
            foreach (var (url, result) in results)
            {
                List<int> expectedStatusCodes = [200, 202];
                if (!url.StartsWith(Site.BaseUrl, StringComparison.OrdinalIgnoreCase))
                {
                    expectedStatusCodes.Add(429);
                }

                if (LinksHttpErrors.TryGetValue(url, out int statusCode))
                {
                    expectedStatusCodes.Add(statusCode);
                }

                Assert.That(result.Error, Is.Null, $"{url} is broken: {result.Error}");
                if (result.Error is not null)
                {
                    continue;
                }

                Assert.That(
                    expectedStatusCodes,
                    Does.Contain(result.StatusCode),
                    $"{url} is broken (Status code: {result.StatusCode}).");
            }
        });
    }

    [Test]
    [TestCase("es/blog")]
    [TestCase("en/blog")]
    public void BlogListingReturnsOk(string url)
    {
        CrawledPage page = GetPage(url);

        Assert.That(page.StatusCode, Is.EqualTo(200), $"{url} should respond with HTTP 200.");
    }

    [Test]
    public void ResourceUrlsAreUnique()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Site.ImageUrls.Distinct().Count(), Is.EqualTo(Site.ImageUrls.Count), "Image URLs should be unique");
            Assert.That(Site.CssAndJsUrls.Distinct().Count(), Is.EqualTo(Site.CssAndJsUrls.Count), "CSS/JS URLs should be unique");
            Assert.That(Site.LinkUrls.Distinct().Count(), Is.EqualTo(Site.LinkUrls.Count), "Link URLs should be unique");
        });
    }

    [Test]
    public void MenusAndHomeHaveNoVisibleBlogLinks()
    {
        Assert.Multiple(() =>
        {
            foreach (CrawledPage page in Site.Pages.Values)
            {
                Assert.That(
                    page.MenuBlogLinks,
                    Is.Empty,
                    $"Menus on {page.Url} contain blog links: {string.Join(", ", page.MenuBlogLinks)}");
            }

            foreach (string homeUrl in new[] { "", "es", "en" })
            {
                CrawledPage page = Site.GetPage(homeUrl);
                List<string> blogLinks = page.Links
                    .Where(link => link.Contains("/blog", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                Assert.That(
                    blogLinks,
                    Is.Empty,
                    $"Home {homeUrl} contains blog links: {string.Join(", ", blogLinks)}");
            }
        });
    }

    private static bool HasValidImageSignature(string url, HttpResult result)
    {
        string extension = Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant();
        byte[] prefix = result.ContentPrefix ?? [];

        return extension switch
        {
            ".jpg" or ".jpeg" => prefix.Length >= 3
                && prefix[0] == 0xFF
                && prefix[1] == 0xD8
                && prefix[2] == 0xFF,
            ".png" => prefix.Length >= 8
                && prefix[0] == 0x89
                && prefix[1] == 0x50
                && prefix[2] == 0x4E
                && prefix[3] == 0x47
                && prefix[4] == 0x0D
                && prefix[5] == 0x0A
                && prefix[6] == 0x1A
                && prefix[7] == 0x0A,
            ".webp" => prefix.Length >= 12
                && prefix[0] == (byte)'R'
                && prefix[1] == (byte)'I'
                && prefix[2] == (byte)'F'
                && prefix[3] == (byte)'F'
                && prefix[8] == (byte)'W'
                && prefix[9] == (byte)'E'
                && prefix[10] == (byte)'B'
                && prefix[11] == (byte)'P',
            ".gif" => prefix.Length >= 6
                && prefix[0] == (byte)'G'
                && prefix[1] == (byte)'I'
                && prefix[2] == (byte)'F',
            ".ico" => prefix.Length >= 4
                && prefix[0] == 0x00
                && prefix[1] == 0x00
                && prefix[2] == 0x01
                && prefix[3] == 0x00,
            _ => true
        };
    }

    private static JsonDocument GetStructuredData(string url)
    {
        CrawledPage page = GetPage(url);
        Assert.That(page.StructuredData, Has.Count.EqualTo(1), $"Expected one JSON-LD script block for {url}");

        string json = page.StructuredData[0];
        Assert.That(json, Is.Not.Null.And.Not.Empty, $"JSON-LD script block should not be empty for {url}");

        var document = JsonDocument.Parse(json);
        Assert.That(
            document.RootElement.GetProperty("@context").GetString(),
            Is.EqualTo("https://schema.org"));

        return document;
    }

    private static JsonElement GetStructuredDataNode(JsonDocument document, string type)
    {
        var nodes = document.RootElement.GetProperty("@graph").EnumerateArray()
            .Where(node => node.TryGetProperty("@type", out var nodeType) && nodeType.GetString() == type)
            .ToList();

        Assert.That(nodes, Has.Count.EqualTo(1), $"Expected one {type} JSON-LD node");
        return nodes[0];
    }
}
