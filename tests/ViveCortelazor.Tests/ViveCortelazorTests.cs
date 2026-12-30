using System.Text.Json;
using ViveCortelazor.Services;
using ViveCortelazor.Tests.TestCases;

namespace ViveCortelazor.Tests;

[Parallelizable(ParallelScope.Self)]
[TestFixture]
public class ViveCortelazorTests : PageTest
{
    private string _baseUrl = string.Empty;
    private static readonly HashSet<string> CheckedLinks = new();
    private static readonly HashSet<string> CheckedImages = new();
    private static readonly HashSet<string> CheckedCssAndJs = new();
    private static readonly Dictionary<string, int> LinksHttpErrors = new()
    {
        ["https://www.casaruralcortelazor.com/"] = 403,
        ["https://www.laflamencainn.com/"] = 403,
        ["https://www.valledelarroyo.com/"] = 417
    };

    [Test]
    [TestCase("", "Vive Cortelazor - Sierra de Aracena")]
    [TestCase("es", "Vive Cortelazor - Sierra de Aracena")]
    [TestCase("en", "Vive Cortelazor - Sierra de Aracena")]
    [TestCase("es/privacidad", "Política de privacidad - Vive Cortelazor - Sierra de Aracena")]
    [TestCase("en/privacy", "Privacy policy - Vive Cortelazor - Sierra de Aracena")]
    [TestCase("es/cookies", "Política de Cookies - Vive Cortelazor - Sierra de Aracena")]
    [TestCase("en/cookies", "Cookies policy - Vive Cortelazor - Sierra de Aracena")]
    [TestCase("es/donde-dormir", "Alojamiento rural en Cortelazor - Sierra de Aracena")]
    [TestCase("en/where-to-sleep", "Rural accommodation in Cortelazor - Sierra de Aracena")]
    [TestCase("page-no-exists", "Página no encontrada - Vive Cortelazor - Sierra de Aracena")]
    [TestCaseSource(typeof(HasTitleAsyncTestCases))]
    public async Task HasTitle(string url, string title)
    {
        await Page.GotoAsync(url);

        // Expect a title 
        await Expect(Page).ToHaveTitleAsync(title);
    }

    [Test]
    [TestCaseSource(typeof(MetaTagsTestCases))]
    public async Task VerifyMetaTags(string url, string expectedCanonical, Dictionary<string, string> expectedAlternates)
    {
        await Page.GotoAsync(url);

        // Verify canonical link
        var canonicalLink = await Page.GetAttributeAsync("link[rel='canonical']", "href");
        Assert.That(canonicalLink, Is.EqualTo(expectedCanonical), $"Canonical link mismatch for {url}");

        // Verify alternate links
        foreach (var alternate in expectedAlternates)
        {
            var alternateLink = await Page.GetAttributeAsync($"link[rel='alternate'][hreflang='{alternate.Key}']", "href");
            Assert.That(alternateLink, Is.EqualTo(alternate.Value), $"Alternate link mismatch for {url} and hreflang {alternate.Key}");
        }
    }

    [Test]
    public async Task RootPageHasCanonicalForBots()
    {
        var context = await Browser.NewContextAsync(new()
        {
            BaseURL = _baseUrl,
            ExtraHTTPHeaders = new Dictionary<string, string>
            {
                ["User-Agent"] = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)"
            }
        });
        var page = await context.NewPageAsync();

        await page.GotoAsync("");

        string baseUrl = _baseUrl.TrimEnd('/');
        Assert.That(
            await page.GetAttributeAsync("link[rel='canonical']", "href"),
            Is.EqualTo($"{baseUrl}/"));
        Assert.That(
            await page.GetAttributeAsync("link[rel='alternate'][hreflang='es']", "href"),
            Is.EqualTo($"{baseUrl}/es"));
        Assert.That(
            await page.GetAttributeAsync("link[rel='alternate'][hreflang='en']", "href"),
            Is.EqualTo($"{baseUrl}/en"));
        Assert.That(
            await page.GetAttributeAsync("link[rel='alternate'][hreflang='x-default']", "href"),
            Is.EqualTo($"{baseUrl}/"));

        await context.CloseAsync();
        await context.DisposeAsync();
    }

    [Test]
    [TestCase("page-no-exists")]
    public async Task NotFoundPageIsNoIndex(string url)
    {
        await Page.GotoAsync(url);

        var robots = await Page.GetAttributeAsync("meta[name='robots']", "content");
        Assert.That(robots, Is.EqualTo("noindex,follow"), $"Robots meta mismatch for {url}");

        var canonicalCount = await Page.Locator("link[rel='canonical']").CountAsync();
        Assert.That(canonicalCount, Is.Zero, $"Canonical link should not be rendered for {url}");

        var structuredDataCount = await Page.Locator("script[type='application/ld+json']").CountAsync();
        Assert.That(structuredDataCount, Is.Zero, $"JSON-LD should not be rendered for {url}");
    }

    [Test]
    [TestCase("es/privacidad")]
    [TestCase("en/privacy")]
    [TestCase("es/cookies")]
    [TestCase("en/cookies")]
    public async Task PrivatePagesAreNoIndexFollow(string url)
    {
        await Page.GotoAsync(url);

        var robots = await Page.GetAttributeAsync("meta[name='robots']", "content");
        Assert.That(robots, Is.EqualTo("noindex,follow"), $"Robots meta mismatch for {url}");
    }

    [Test]
    [TestCase("")]
    [TestCase("es")]
    [TestCase("en")]
    public async Task HomeHasStructuredData(string url)
    {
        await Page.GotoAsync(url);
        using var document = await GetStructuredDataAsync();
        string baseUrl = _baseUrl.TrimEnd('/');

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
    [TestCase("es/historia", "es", "Inicio", "Historia")]
    [TestCase("en/history", "en", "Home", "History")]
    public async Task ContentPageHasBreadcrumbStructuredData(
        string url,
        string lang,
        string expectedHomeName,
        string expectedPageName)
    {
        await Page.GotoAsync(url);
        using var document = await GetStructuredDataAsync();
        string baseUrl = _baseUrl.TrimEnd('/');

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
    public async Task BlogPostHasArticleStructuredData(string lang)
    {
        var post = new ContentService().GetContentList("Content/Blog", lang, 1).Single();
        await Page.GotoAsync($"{lang}/blog/{post.Slug}");
        using var document = await GetStructuredDataAsync();
        string baseUrl = _baseUrl.TrimEnd('/');

        var article = GetStructuredDataNode(document, "BlogPosting");
        Assert.That(article.GetProperty("headline").GetString(), Is.EqualTo(post.Title));
        Assert.That(article.GetProperty("description").GetString(), Is.EqualTo(post.Description));
        Assert.That(
            article.GetProperty("datePublished").GetString(),
            Does.StartWith(post.Date.ToString("yyyy-MM-dd")));
        Assert.That(
            article.GetProperty("image").EnumerateArray().Single().GetString(),
            Is.EqualTo($"{baseUrl}{post.Image}"));

        var breadcrumb = GetStructuredDataNode(document, "BreadcrumbList");
        var items = breadcrumb.GetProperty("itemListElement").EnumerateArray().ToList();

        Assert.That(items, Has.Count.EqualTo(3));
        Assert.That(items[1].GetProperty("name").GetString(), Is.EqualTo("Blog"));
        Assert.That(items[1].GetProperty("item").GetString(), Is.EqualTo($"{baseUrl}/{lang}/blog"));
        Assert.That(items[2].GetProperty("name").GetString(), Is.EqualTo(post.Title));
        Assert.That(items[2].GetProperty("item").GetString(), Is.EqualTo($"{baseUrl}/{lang}/blog/{post.Slug}"));
    }

    [TestCase("", "en", "lang-en")]
    [TestCase("", "es", "lang-es")]
    [TestCase("es", "en", "lang-en")]
    [TestCase("en", "es", "lang-es")]
    [TestCase("es/privacidad", "en/privacy", "lang-en")]
    [TestCase("en/privacy", "es/privacidad", "lang-es")]
    [TestCase("es/cookies", "en/cookies", "lang-en")]
    [TestCase("en/cookies", "es/cookies", "lang-es")]
    [TestCase("es/donde-dormir", "en/where-to-sleep", "lang-en")]
    [TestCase("en/where-to-sleep", "es/donde-dormir", "lang-es")]
    [TestCaseSource(typeof(ChangesToLangTestCases))]
    public async Task ChangesToLangFromOffcanvas(string origin, string target, string lang)
    {
        await Page.GotoAsync(origin);

        await Page.GetByLabel("Toggle navigation").ClickAsync();
        await Page.Locator("id=languages").ClickAsync();
        await Page.Locator($"id={lang}").ClickAsync();

        // Expect a url
        await Expect(Page).ToHaveURLAsync(new Regex($"{_baseUrl}{target}\\/?$"));
    }

    [TestCase("es/privacidad", "en/privacy", "lang-en")]
    [TestCase("en/privacy", "es/privacidad", "lang-es")]
    [TestCase("es/cookies", "en/cookies", "lang-en")]
    [TestCase("en/cookies", "es/cookies", "lang-es")]
    [TestCase("es/donde-dormir", "en/where-to-sleep", "lang-en")]
    [TestCase("en/where-to-sleep", "es/donde-dormir", "lang-es")]
    [TestCaseSource(typeof(ChangesToLangTestCases))]
    public async Task ChangesToLangFromHorizontalMenu(string origin, string target, string lang)
    {
        await Page.GotoAsync(origin);

        await Page.Locator("id=languages-horizontal-menu").ClickAsync();
        await Page.Locator($"id=languages-horizontal-menu-{lang}").ClickAsync();

        // Expect a url
        await Expect(Page).ToHaveURLAsync(new Regex($"{_baseUrl}{target}\\/?$"));
    }

    [TestCase("")]
    [TestCase("en")]
    [TestCase("es")]
    [TestCase("es/privacidad")]
    [TestCase("en/privacy")]
    [TestCase("es/cookies")]
    [TestCase("en/cookies")]
    [TestCase("es/donde-dormir")]
    [TestCase("en/where-to-sleep")]
    [TestCase("page-no-exists")]
    [TestCaseSource(typeof(VerifyAllTestCases))]
    public async Task VerifyAllImagesExist(string pageUrl)
    {
        await Page.GotoAsync(pageUrl);

        var images = await Page.QuerySelectorAllAsync("img");

        var srcs = (await Task.WhenAll(images.Select(async link => await link.GetAttributeAsync("src"))))
            .Where(href => !string.IsNullOrEmpty(href))
            .Distinct()
            .ToList();

        using var httpClient = new HttpClient();

        foreach (var src in srcs)
        {
            if (!string.IsNullOrEmpty(src))
            {
                // Ensure the URL is absolute
                var imageUrl = new Uri(new Uri(_baseUrl), src).ToString();

                lock (CheckedImages)
                {
                    if (CheckedImages.Contains(imageUrl))
                    {
                        continue;
                    }

                    CheckedImages.Add(imageUrl);
                }

                // Make the HTTP request and check if the link responds correctly
                var response = await httpClient.GetAsync(imageUrl);
                Assert.That((int)response.StatusCode, Is.EqualTo(200), $"{imageUrl} does not exist");
            }
        }
    }

    [TestCase("")]
    [TestCase("en")]
    [TestCase("es")]
    [TestCase("es/privacidad")]
    [TestCase("en/privacy")]
    [TestCase("es/cookies")]
    [TestCase("en/cookies")]
    [TestCase("es/donde-dormir")]
    [TestCase("en/where-to-sleep")]
    [TestCase("page-no-exists")]
    [TestCaseSource(typeof(VerifyAllTestCases))]
    public async Task VerifyAllLinksWork(string pageUrl)
    {
        await Page.GotoAsync(pageUrl);

        var links = await Page.QuerySelectorAllAsync("a");

        var hrefs = (await Task.WhenAll(links.Select(async link => await link.GetAttributeAsync("href"))))
            .Where(href => !string.IsNullOrEmpty(href))
            .Distinct()
            .ToList();


        using var httpClient = new HttpClient();

        foreach (var href in hrefs)
        {
            if (!string.IsNullOrEmpty(href) &&
                !href.StartsWith('#') &&
                !href.StartsWith("javascript") &&
                !href.StartsWith("mailto"))
            {
                // Ensure the URL is absolute
                var linkUrl = new Uri(new Uri(_baseUrl), href).ToString();

                lock (CheckedLinks)
                {
                    if (CheckedLinks.Contains(linkUrl))
                    {
                        continue;
                    }

                    CheckedLinks.Add(linkUrl);
                }

                var expectedStatusCodes = new List<int>
                {
                    200, // OK
                    202, // Accepted
                };

                if (LinksHttpErrors.TryGetValue(linkUrl, out int statusCode))
                {
                    expectedStatusCodes.Add(statusCode);
                }

                try
                {
                    // Make the HTTP request and check if the link responds correctly
                    var response = await httpClient.GetAsync(linkUrl);

                    Assert.That(
                        expectedStatusCodes,
                        Does.Contain((int)response.StatusCode),
                        $"{linkUrl} is broken (Status code: {response.StatusCode}).");
                }
                catch (Exception ex)
                {
                    Assert.Fail($"{linkUrl} is broken: {ex.Message}");
                }
            }
        }
    }

    [TestCase("")]
    [TestCase("en")]
    [TestCase("es")]
    [TestCase("es/privacidad")]
    [TestCase("en/privacy")]
    [TestCase("es/cookies")]
    [TestCase("en/cookies")]
    [TestCase("es/donde-dormir")]
    [TestCase("en/where-to-sleep")]
    [TestCaseSource(typeof(VerifyAllTestCases))]
    public async Task VerifyAllMetaImagesExist(string pageUrl)
    {
        await Page.GotoAsync(pageUrl);

        var metaImages = await Page.QuerySelectorAllAsync("meta[name='image'], meta[itemprop='image'], meta[name='twitter:image'], meta[property='og:image']");

        var srcs = (await Task.WhenAll(metaImages.Select(async meta => await meta.GetAttributeAsync("content"))))
            .Where(content => !string.IsNullOrEmpty(content))
            .Distinct()
            .ToList();

        using var httpClient = new HttpClient();

        foreach (var src in srcs)
        {
            if (!string.IsNullOrEmpty(src))
            {
                // Ensure the URL is absolute
                var imageUrl = new Uri(new Uri(_baseUrl), src).ToString();

                lock (CheckedImages)
                {
                    if (CheckedImages.Contains(imageUrl))
                    {
                        continue;
                    }

                    CheckedImages.Add(imageUrl);
                }

                // Make the HTTP request and check if the link responds correctly
                var response = await httpClient.GetAsync(imageUrl);
                Assert.That((int)response.StatusCode, Is.EqualTo(200), $"{imageUrl} does not exist");
            }
        }
    }

    [TestCase("")]
    [TestCase("en")]
    [TestCase("es")]
    [TestCase("es/privacidad")]
    [TestCase("en/privacy")]
    [TestCase("es/cookies")]
    [TestCase("en/cookies")]
    [TestCase("es/donde-dormir")]
    [TestCase("en/where-to-sleep")]
    [TestCase("page-no-exists")]
    [TestCaseSource(typeof(VerifyAllTestCases))]
    public async Task VerifyAllCssAndJsFilesExist(string pageUrl)
    {
        await Page.GotoAsync(pageUrl);

        var cssFiles = await Page.QuerySelectorAllAsync("link[rel='stylesheet']");
        var jsFiles = await Page.QuerySelectorAllAsync("script[src]");

        var cssSrcs = (await Task.WhenAll(cssFiles.Select(async link => await link.GetAttributeAsync("href"))))
            .Where(href => !string.IsNullOrEmpty(href))
            .Distinct()
            .ToList();

        var jsSrcs = (await Task.WhenAll(jsFiles.Select(async script => await script.GetAttributeAsync("src"))))
            .Where(src => !string.IsNullOrEmpty(src))
            .Distinct()
            .ToList();

        using var httpClient = new HttpClient();

        foreach (var src in cssSrcs.Concat(jsSrcs))
        {
            if (!string.IsNullOrEmpty(src))
            {
                // Ensure the URL is absolute
                var fileUrl = new Uri(new Uri(_baseUrl), src).ToString();

                lock (CheckedCssAndJs)
                {
                    if (CheckedCssAndJs.Contains(fileUrl))
                    {
                        continue;
                    }

                    CheckedCssAndJs.Add(fileUrl);
                }

                var expectedStatusCodes = new List<int>
                {
                    200, // OK
                    202, // Accepted, 
                    204  // No Content
                };

                // Make the HTTP request and check if the file responds correctly
                var response = await httpClient.GetAsync(fileUrl);

                Assert.That(
                        expectedStatusCodes,
                        Does.Contain((int)response.StatusCode),
                        $"{fileUrl} is broken (Status code: {response.StatusCode}).");
            }
        }
    }

    private async Task<JsonDocument> GetStructuredDataAsync()
    {
        var structuredData = Page.Locator("script[type='application/ld+json']");
        Assert.That(await structuredData.CountAsync(), Is.EqualTo(1), "Expected one JSON-LD script block");

        string? json = await structuredData.TextContentAsync();
        Assert.That(json, Is.Not.Null.And.Not.Empty, "JSON-LD script block should not be empty");

        var document = JsonDocument.Parse(json!);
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

    public override BrowserNewContextOptions ContextOptions()
    {
        _baseUrl = TestContext.Parameters["BaseUrl"] ?? string.Empty;

        return new BrowserNewContextOptions()
        {
            BaseURL = _baseUrl
        };
    }
}
