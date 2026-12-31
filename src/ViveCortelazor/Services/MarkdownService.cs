using Markdig;
using Markdig.Renderers;
using System.Text.RegularExpressions;

namespace ViveCortelazor.Services;

public class MarkdownService : IMarkdownService
{
    private readonly MarkdownPipeline _pipeline;
    private readonly ImageVersionService _imageVersionService;

    public MarkdownService(ImageVersionService imageVersionService)
    {
        _imageVersionService = imageVersionService;

        var builder = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .UseBootstrap();

        _pipeline = builder.Build();

        var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        _pipeline.Setup(renderer);

        //renderer.ObjectRenderers.RemoveAll(r => r is ListRenderer);
        //renderer.ObjectRenderers.Add(new CustomListRenderer());
    }

    public string ToHtml(string markdown)
    {
        var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        _pipeline.Setup(renderer);

        //if (!renderer.ObjectRenderers.Any(r => r is CustomListRenderer))
        //{
        //    renderer.ObjectRenderers.RemoveAll(r => r is ListRenderer);
        //    renderer.ObjectRenderers.Add(new CustomListRenderer());
        //}

        var document = Markdown.Parse(markdown, _pipeline);
        renderer.Render(document);
        return ProcessImageTags(writer.ToString());
    }

    private string ProcessImageTags(string html)
    {
        return Regex.Replace(
            html,
            "<img\\b[^>]*>",
            imageMatch =>
            {
                string tag = imageMatch.Value;

                if (!Regex.IsMatch(tag, "\\bloading=", RegexOptions.IgnoreCase))
                {
                    tag = Regex.Replace(tag, "^<img\\b", "<img loading=\"lazy\" decoding=\"async\"", RegexOptions.IgnoreCase);
                }

                tag = Regex.Replace(
                    tag,
                    "(?<prefix>\\bsrc\\s*=\\s*[\"']?)(?<url>[^\"'\\s>]+)",
                    srcMatch => $"{srcMatch.Groups["prefix"].Value}{_imageVersionService.VersionedUrl(srcMatch.Groups["url"].Value)}",
                    RegexOptions.IgnoreCase);

                return tag;
            },
            RegexOptions.IgnoreCase);
    }
}
