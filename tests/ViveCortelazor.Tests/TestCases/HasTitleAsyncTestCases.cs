using System.Collections;
using ViveCortelazor.Services;

namespace ViveCortelazor.Tests.TestCases;

internal class HasTitleAsyncTestCases : IEnumerable
{
    private readonly IContentService _contentService = new ContentService();

    public IEnumerator GetEnumerator()
    {
        var posts = _contentService.GetContentList("Content/Blog", "es", 10);

        foreach (var post in posts)
        {
            yield return new TestCaseData($"es/blog/{post.Slug}", BuildExpectedTitle(post.Title));
        }

        posts = _contentService.GetContentList("Content/Blog", "en", 10);

        foreach (var post in posts)
        {
            yield return new TestCaseData($"en/blog/{post.Slug}", BuildExpectedTitle(post.Title));
        }

        var pages = _contentService.GetContentList("Content/Pages", "es");

        foreach (var page in pages)
        {
            yield return new TestCaseData($"es/{page.Slug}", BuildExpectedTitle(page.SeoTitle ?? page.Title));
        }

        pages = _contentService.GetContentList("Content/Pages", "en");

        foreach (var page in pages)
        {
            yield return new TestCaseData($"en/{page.Slug}", BuildExpectedTitle(page.SeoTitle ?? page.Title));
        }
    }

    private static string BuildExpectedTitle(string title)
    {
        return title.Contains("Cortelazor", StringComparison.OrdinalIgnoreCase)
            ? title
            : $"{title} - Vive Cortelazor";
    }
}
