using ViveCortelazor.Tests.TestCases;

namespace ViveCortelazor.Tests;

[TestFixture]
public class ViveCortelazorTests
{
    private string _baseUrl = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _baseUrl = TestContext.Parameters["BaseUrl"] ?? string.Empty;
        if (!string.IsNullOrEmpty(_baseUrl) && !_baseUrl.EndsWith('/'))
        {
            _baseUrl += "/";
        }
    }

    [Test]
    public async Task RootPageHasCanonicalForBots()
    {
        await using IBrowserContext context = await CreateContextAsync(new BrowserNewContextOptions
        {
            BaseURL = _baseUrl,
            ExtraHTTPHeaders = new Dictionary<string, string>
            {
                ["User-Agent"] = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)"
            }
        }, allowScriptsAndStylesheets: false);

        IPage page = await context.NewPageAsync();
        try
        {
            await page.GotoAsync("", new() { WaitUntil = WaitUntilState.DOMContentLoaded });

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
        }
        finally
        {
            await page.CloseAsync();
        }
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
        await VerifyLanguageSwitchAsync(origin, target, async page =>
        {
            await page.GetByLabel("Toggle navigation").ClickAsync();
            await page.Locator("id=languages").ClickAsync();
            await page.Locator($"id={lang}").ClickAsync();
        });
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
        await VerifyLanguageSwitchAsync(origin, target, async page =>
        {
            await page.Locator("id=languages-horizontal-menu").ClickAsync();
            await page.Locator($"id=languages-horizontal-menu-{lang}").ClickAsync();
        });
    }

    private async Task VerifyLanguageSwitchAsync(string origin, string target, Func<IPage, Task> switchLanguage)
    {
        await using IBrowserContext context = await CreateContextAsync(new BrowserNewContextOptions
        {
            BaseURL = _baseUrl
        }, allowScriptsAndStylesheets: true);

        IPage page = await context.NewPageAsync();
        try
        {
            await page.GotoAsync(origin, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
            await switchLanguage(page);

            await page.WaitForURLAsync(new Regex($"{_baseUrl}{target}\\/?$"));
        }
        finally
        {
            await page.CloseAsync();
        }
    }

    private static async Task<IBrowserContext> CreateContextAsync(
        BrowserNewContextOptions options,
        bool allowScriptsAndStylesheets)
    {
        IBrowserContext context = await SharedSiteFixture.Instance.Browser.NewContextAsync(options);
        await context.RouteAsync("**/*", async route =>
        {
            string resourceType = route.Request.ResourceType;
            string url = route.Request.Url;
            bool isBlockedExternal = url.Contains("fonts.googleapis.com", StringComparison.OrdinalIgnoreCase)
                || url.Contains("fonts.gstatic.com", StringComparison.OrdinalIgnoreCase)
                || url.Contains("googletagmanager.com", StringComparison.OrdinalIgnoreCase)
                || url.Contains("google-analytics.com", StringComparison.OrdinalIgnoreCase)
                || url.Contains("use.fontawesome.com", StringComparison.OrdinalIgnoreCase);

            bool isAllowed = resourceType == "document"
                || (allowScriptsAndStylesheets
                    && !isBlockedExternal
                    && (resourceType == "script" || resourceType == "stylesheet"));

            if (isAllowed)
            {
                await route.ContinueAsync();
            }
            else
            {
                await route.AbortAsync();
            }
        });

        return context;
    }
}
