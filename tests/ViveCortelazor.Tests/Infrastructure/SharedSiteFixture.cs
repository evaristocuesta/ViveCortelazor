using System.Collections.Concurrent;
using ViveCortelazor.Services;
using ViveCortelazor.Tests.Infrastructure;

namespace ViveCortelazor.Tests;

[SetUpFixture]
public class SharedSiteFixture
{
    private const int CrawlConcurrency = 4;
    private readonly Dictionary<string, CrawledPage> _pages = new(StringComparer.Ordinal);
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public static SharedSiteFixture Instance { get; private set; } = null!;

    public string BaseUrl { get; private set; } = string.Empty;

    public SharedHttpClient Http { get; private set; } = null!;

    public IBrowser Browser => _browser ?? throw new InvalidOperationException("Shared browser has not been initialized.");

    public IReadOnlyDictionary<string, CrawledPage> Pages => _pages;

    public IReadOnlyList<string> ImageUrls { get; private set; } = [];

    public IReadOnlyList<string> CssAndJsUrls { get; private set; } = [];

    public IReadOnlyList<string> LinkUrls { get; private set; } = [];

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        Instance = this;
        BaseUrl = TestContext.Parameters["BaseUrl"] ?? string.Empty;
        if (!string.IsNullOrEmpty(BaseUrl) && !BaseUrl.EndsWith('/'))
        {
            BaseUrl += "/";
        }

        Http = new SharedHttpClient();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });

        List<string> urls = DiscoverPageUrls();
        await CrawlPagesAsync(urls);
        BuildResourceLists();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
        await Http.DisposeAsync();
    }

    public CrawledPage GetPage(string url)
    {
        if (_pages.TryGetValue(url, out CrawledPage? page))
        {
            return page;
        }

        throw new KeyNotFoundException($"Page '{url}' was not discovered for crawling.");
    }

    private static List<string> DiscoverPageUrls()
    {
        List<string> urls = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        void Add(string url)
        {
            if (seen.Add(url))
            {
                urls.Add(url);
            }
        }

        foreach (string fixedUrl in new[]
        {
            "",
            "es",
            "en",
            "es/privacidad",
            "en/privacy",
            "es/cookies",
            "en/cookies",
            "es/donde-dormir",
            "en/where-to-sleep",
            "page-no-exists",
            "es/blog",
            "en/blog"
        })
        {
            Add(fixedUrl);
        }

        IContentService contentService = new ContentService();

        foreach (string lang in new[] { "es", "en" })
        {
            foreach (var post in contentService.GetContentList("Content/Blog", lang, 10))
            {
                Add($"{lang}/blog/{post.Slug}");
            }

            foreach (var page in contentService.GetContentList("Content/Pages", lang))
            {
                Add($"{lang}/{page.Slug}");
            }
        }

        return urls;
    }

    private async Task CrawlPagesAsync(IReadOnlyList<string> urls)
    {
        await using IBrowserContext context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseUrl
        });

        await context.RouteAsync("**/*", async route =>
        {
            if (string.Equals(route.Request.ResourceType, "document", StringComparison.Ordinal))
            {
                await route.ContinueAsync();
            }
            else
            {
                await route.AbortAsync();
            }
        });

        using var semaphore = new SemaphoreSlim(CrawlConcurrency, CrawlConcurrency);
        ConcurrentDictionary<string, CrawledPage> results = new(StringComparer.Ordinal);

        await Task.WhenAll(urls.Select(async url =>
        {
            await semaphore.WaitAsync();
            IPage? page = null;

            try
            {
                page = await context.NewPageAsync();
                IResponse? response = await page.GotoAsync(url, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded
                });

                CrawledPageSnapshot snapshot = await page.EvaluateAsync<CrawledPageSnapshot>(ExtractionScript);
                results[url] = ToCrawledPage(url, response?.Status ?? 0, page.Url, snapshot);
            }
            catch (Exception ex)
            {
                results[url] = new CrawledPage
                {
                    Url = url,
                    Error = ex.Message
                };
            }
            finally
            {
                if (page is not null)
                {
                    await page.CloseAsync();
                }

                semaphore.Release();
            }
        }));

        foreach (string url in urls)
        {
            _pages[url] = results[url];
        }
    }

    private static CrawledPage ToCrawledPage(string url, int statusCode, string finalUrl, CrawledPageSnapshot snapshot)
    {
        Dictionary<string, string> alternates = new(StringComparer.Ordinal);
        foreach (AlternateLinkSnapshot alternate in snapshot.Alternates)
        {
            if (!string.IsNullOrEmpty(alternate.Hreflang) && !string.IsNullOrEmpty(alternate.Href))
            {
                alternates[alternate.Hreflang] = alternate.Href;
            }
        }

        return new CrawledPage
        {
            Url = url,
            StatusCode = statusCode,
            FinalUrl = finalUrl,
            Title = snapshot.Title ?? string.Empty,
            Canonical = snapshot.Canonical,
            Robots = snapshot.Robots,
            Alternates = alternates,
            StructuredData = snapshot.StructuredData,
            Headings = snapshot.Headings,
            Images = snapshot.Images,
            MetaImages = snapshot.MetaImages,
            Css = snapshot.Css,
            Js = snapshot.Js,
            Links = snapshot.Links,
            MenuBlogLinks = snapshot.MenuBlogLinks
        };
    }

    private void BuildResourceLists()
    {
        HashSet<string> imageUrls = new(StringComparer.Ordinal);
        HashSet<string> cssAndJsUrls = new(StringComparer.Ordinal);
        HashSet<string> linkUrls = new(StringComparer.Ordinal);

        foreach (CrawledPage page in _pages.Values.OrderBy(p => p.Url, StringComparer.Ordinal))
        {
            foreach (string rawUrl in page.Images.Concat(page.MetaImages))
            {
                AddNormalized(imageUrls, rawUrl);
            }

            foreach (string rawUrl in page.Css.Concat(page.Js))
            {
                AddNormalized(cssAndJsUrls, rawUrl);
            }

            foreach (string rawUrl in page.Links)
            {
                AddNormalized(linkUrls, rawUrl);
            }
        }

        ImageUrls = imageUrls.OrderBy(url => url, StringComparer.Ordinal).ToList();
        CssAndJsUrls = cssAndJsUrls.OrderBy(url => url, StringComparer.Ordinal).ToList();
        LinkUrls = linkUrls.OrderBy(url => url, StringComparer.Ordinal).ToList();
    }

    private void AddNormalized(HashSet<string> target, string rawUrl)
    {
        string? normalized = NormalizeUrl(rawUrl);
        if (normalized is not null)
        {
            target.Add(normalized);
        }
    }

    private string? NormalizeUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        string trimmed = rawUrl.Trim();
        if (trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("/cdn-cgi/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            return new Uri(new Uri(BaseUrl), trimmed).ToString();
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private const string ExtractionScript = """
        () => {
            const attr = (element, name) => element ? element.getAttribute(name) : null;
            const splitSrcset = (value) => value
                ? value.split(',').map(part => part.trim().split(/\s+/)[0]).filter(Boolean)
                : [];

            const images = [];
            document.querySelectorAll('img').forEach((img) => {
                const src = img.getAttribute('src');
                if (src) images.push(src);
                splitSrcset(img.getAttribute('srcset')).forEach((url) => images.push(url));
            });
            document.querySelectorAll('source[srcset]').forEach((source) => {
                splitSrcset(source.getAttribute('srcset')).forEach((url) => images.push(url));
            });

            const metaImages = [];
            document.querySelectorAll("meta[name='image'], meta[itemprop='image'], meta[name='twitter:image'], meta[property='og:image']").forEach((meta) => {
                const content = meta.getAttribute('content');
                if (content) metaImages.push(content);
            });

            const css = Array.from(document.querySelectorAll("link[rel='stylesheet']"))
                .map((link) => link.getAttribute('href'))
                .filter(Boolean);

            const js = Array.from(document.querySelectorAll('script[src]'))
                .map((script) => script.getAttribute('src'))
                .filter(Boolean);

            const links = Array.from(document.querySelectorAll('a[href]'))
                .map((link) => link.getAttribute('href'))
                .filter((href) => href
                    && !href.startsWith('#')
                    && !href.startsWith('javascript:')
                    && !href.startsWith('mailto:')
                    && !href.startsWith('/cdn-cgi/'));

            const menuBlogLinks = Array.from(document.querySelectorAll('header a.nav-link.text-dark[href], footer a[href]'))
                .map((link) => link.getAttribute('href'))
                .filter((href) => href && href.includes('/blog'));

            const structuredData = Array.from(document.querySelectorAll('script[type="application/ld+json"]'))
                .map((script) => script.textContent ?? '');

            const headings = Array.from(document.querySelectorAll('h1, h2, h3, h4, h5, h6'))
                .map((heading) => ({
                    level: Number(heading.tagName.substring(1)),
                    text: (heading.textContent ?? '').replace(/\s+/g, ' ').trim()
                }));

            const alternates = Array.from(document.querySelectorAll("link[rel='alternate'][hreflang]"))
                .map((link) => ({
                    hreflang: link.getAttribute('hreflang'),
                    href: link.getAttribute('href')
                }));

            return {
                title: document.title,
                canonical: attr(document.querySelector("link[rel='canonical']"), 'href'),
                alternates,
                robots: attr(document.querySelector("meta[name='robots']"), 'content'),
                structuredData,
                headings,
                images: [...new Set(images)],
                metaImages: [...new Set(metaImages)],
                css: [...new Set(css)],
                js: [...new Set(js)],
                links: [...new Set(links)],
                menuBlogLinks: [...new Set(menuBlogLinks)]
            };
        }
        """;
}
