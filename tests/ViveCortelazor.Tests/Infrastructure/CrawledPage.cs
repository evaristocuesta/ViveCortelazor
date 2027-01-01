using System.Text.Json.Serialization;

namespace ViveCortelazor.Tests.Infrastructure;

public sealed class AlternateLinkSnapshot
{
    [JsonPropertyName("hreflang")]
    public string? Hreflang { get; set; }

    [JsonPropertyName("href")]
    public string? Href { get; set; }
}

public sealed class HeadingSnapshot
{
    [JsonPropertyName("level")]
    public int Level { get; set; }

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}

public sealed class CrawledPageSnapshot
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("canonical")]
    public string? Canonical { get; set; }

    [JsonPropertyName("alternates")]
    public List<AlternateLinkSnapshot> Alternates { get; set; } = [];

    [JsonPropertyName("robots")]
    public string? Robots { get; set; }

    [JsonPropertyName("structuredData")]
    public List<string> StructuredData { get; set; } = [];

    [JsonPropertyName("headings")]
    public List<HeadingSnapshot> Headings { get; set; } = [];

    [JsonPropertyName("images")]
    public List<string> Images { get; set; } = [];

    [JsonPropertyName("metaImages")]
    public List<string> MetaImages { get; set; } = [];

    [JsonPropertyName("css")]
    public List<string> Css { get; set; } = [];

    [JsonPropertyName("js")]
    public List<string> Js { get; set; } = [];

    [JsonPropertyName("links")]
    public List<string> Links { get; set; } = [];

    [JsonPropertyName("menuBlogLinks")]
    public List<string> MenuBlogLinks { get; set; } = [];
}

public sealed class CrawledPage
{
    public required string Url { get; init; }
    public int StatusCode { get; init; }
    public string? FinalUrl { get; init; }
    public string? Error { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Canonical { get; init; }
    public string? Robots { get; init; }
    public IReadOnlyDictionary<string, string> Alternates { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
    public IReadOnlyList<string> StructuredData { get; init; } = [];
    public IReadOnlyList<HeadingSnapshot> Headings { get; init; } = [];
    public IReadOnlyList<string> Images { get; init; } = [];
    public IReadOnlyList<string> MetaImages { get; init; } = [];
    public IReadOnlyList<string> Css { get; init; } = [];
    public IReadOnlyList<string> Js { get; init; } = [];
    public IReadOnlyList<string> Links { get; init; } = [];
    public IReadOnlyList<string> MenuBlogLinks { get; init; } = [];
}
