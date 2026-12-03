using System.IO.Compression;
using System.Net;
using System.Text;
using SkiaSharp;

namespace WpPostsExport.Tests;

public sealed class HtmlProcessingTests
{
    [Fact]
    public void StripHtmlHandlesEscapedMarkup()
    {
        Assert.Equal("Hola & adiós", HtmlProcessing.StripHtml("&lt;p&gt;Hola &amp;amp; adiós&lt;/p&gt;"));
        Assert.Equal("Hola mundo", HtmlProcessing.StripHtml("<p>Hola <b>mundo</b></p>"));
        Assert.Equal("", HtmlProcessing.StripHtml(""));
    }

    [Fact]
    public void CleanHtmlRemovesScriptsAndResolvesImages()
    {
        var html = "<p>Hola <b>mundo</b></p><script>alert(1)</script><img src=\"/a.png\" alt=\"foto\">";
        var (cleaned, urls) = HtmlProcessing.CleanHtml(html, "https://example.com/post/");
        Assert.DoesNotContain("alert", cleaned);
        Assert.Contains("<b>mundo</b>", cleaned);
        Assert.Equal(new[] { "https://example.com/a.png" }, urls);
    }

    [Fact]
    public void HtmlToBlocksKeepsHeadingsAndBullets()
    {
        var blocks = HtmlProcessing.HtmlToBlocks(
            "<h2>Título</h2><p>Un párrafo.</p><ul><li>Uno</li><li>Dos</li></ul>");
        Assert.Contains(blocks, b => b.Kind == "h2" && b.Text == "Título");
        Assert.Equal(2, blocks.Count(b => b.Kind == "li"));
    }

    [Fact]
    public void HtmlToBlocksHandlesOrderedListsAndTables()
    {
        var blocks = HtmlProcessing.HtmlToBlocks(
            "<ol><li>Primero</li><li>Segundo</li></ol><table><tr><th>A</th><th>B</th></tr></table>");
        Assert.Equal(new[] { "oli", "oli" }, blocks.Where(b => b.Kind == "oli").Select(b => b.Kind));
        Assert.Equal(new[] { "1", "2" }, blocks.Where(b => b.Kind == "oli").Select(b => b.Number));
        Assert.Contains(blocks, b => b.Text.Contains("A | B"));
    }

    [Fact]
    public void SafeFileNameSanitizesTitle()
    {
        var post = new Post { Id = "42", Title = "¿Qué/ pasa: con <esto>? á é í" };
        var name = post.SafeFileName;
        Assert.StartsWith("42-", name);
        Assert.DoesNotContain("/", name);
        Assert.DoesNotContain(":", name);
        Assert.DoesNotContain("<", name);
        Assert.DoesNotContain(" ", name);
    }
}

public sealed class ApiTests
{
    [Fact]
    public async Task FetchSelfHostedPaginates()
    {
        var pages = new List<string>();
        var handler = new StubHandler(request =>
        {
            var page = Query(request.RequestUri!).GetValueOrDefault("page", "");
            pages.Add(page);
            var json = page == "1"
                ? """[{"id":1,"title":{"rendered":"Uno"},"link":"https://b/1","content":{"rendered":"<p>A</p>"},"tags":[],"categories":[]}]"""
                : """[{"id":2,"title":{"rendered":"Dos"},"link":"https://b/2","content":{"rendered":"<p>B</p>"},"tags":[],"categories":[]}]""";
            return Json(json, totalPages: 2);
        });

        var options = new CliOptions { Site = "https://b", PerPage = 1, Timeout = 5, Delay = 0 };
        using var client = new WordPressClient(options, handler);
        var posts = await client.FetchPostsAsync("self_hosted", "https://b/wp-json/wp/v2", options);

        Assert.Equal(new[] { "1", "2" }, posts.Select(p => p.Id));
        Assert.Equal(new[] { "1", "2" }, pages);
    }

    [Fact]
    public async Task FetchWordPressComUsesOffsets()
    {
        var offsets = new List<string>();
        var handler = new StubHandler(request =>
        {
            var offset = Query(request.RequestUri!).GetValueOrDefault("offset", "");
            offsets.Add(offset);
            var json = offset == "0"
                ? """[{"ID":1,"title":"Entrada 1","URL":"https://blog/1","content":"<p>x</p>","tags":[],"categories":[]},{"ID":2,"title":"Entrada 2","URL":"https://blog/2","content":"<p>y</p>","tags":[],"categories":[]}]"""
                : """[{"ID":3,"title":"Entrada 3","URL":"https://blog/3","content":"<p>z</p>","tags":[],"categories":[]}]""";
            return Json(json);
        });

        var options = new CliOptions { Site = "https://blog.wordpress.com", PerPage = 2, Timeout = 5, Delay = 0 };
        using var client = new WordPressClient(options, handler);
        var posts = await client.FetchPostsAsync(
            "wordpress_com", "https://public-api.wordpress.com/wp/v2/sites/blog.wordpress.com", options);

        Assert.Equal(new[] { "1", "2", "3" }, posts.Select(p => p.Id));
        Assert.Equal(new[] { "0", "2" }, offsets);
    }

    [Fact]
    public void NormalizeSiteAddsSchemeAndKeepsPathAndPort()
    {
        Assert.Equal("https://example.com/blog", WordPressClient.NormalizeSite("example.com/blog/"));
        Assert.Equal("http://localhost:8080/wp", WordPressClient.NormalizeSite("http://localhost:8080/wp/"));
    }

    private static HttpResponseMessage Json(string json, int? totalPages = null)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        if (totalPages is not null)
        {
            response.Headers.Add("X-WP-TotalPages", totalPages.Value.ToString());
        }
        return response;
    }

    private static Dictionary<string, string> Query(Uri uri)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            result[Uri.UnescapeDataString(parts[0])] =
                parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "";
        }
        return result;
    }
}

public sealed class ExportTests
{
    [Fact]
    public async Task GeneratesPdfDocxWithImageAndManifest()
    {
        var png = CreatePng();
        var handler = new StubHandler(request =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(png)
            };
            response.Content.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            return response;
        });

        var output = Path.Combine(Path.GetTempPath(), "wp-posts-export-tests-" + Guid.NewGuid().ToString("N"));
        var post = new Post
        {
            Id = "99",
            Title = "Prueba de exportación",
            Url = "https://example.com/prueba",
            Date = "2026-01-01T00:00:00",
            Modified = "2026-01-02T00:00:00",
            Status = "publish",
            Excerpt = "Resumen corto",
            Author = "Autora",
            Categories = new List<string> { "Pruebas" },
            Tags = new List<string> { "pdf", "docx" },
            Html = "<h2>Encabezado</h2><p>Texto de prueba con una imagen.</p>" +
                   "<ul><li>Uno</li></ul><img src=\"https://example.com/img.png\" alt=\"Miniatura\">"
        };

        var options = new CliOptions
        {
            Site = "https://example.com",
            Output = output,
            Timeout = 5,
            Manifest = true
        };
        options.Formats.Clear();
        options.Formats.Add("pdf");
        options.Formats.Add("docx");

        using var client = new WordPressClient(options, handler);
        var result = await Exporter.ExportAsync(new[] { post }, options, client);

        Assert.Equal(0, result);
        var pdf = Path.Combine(output, post.SafeFileName + ".pdf");
        var docx = Path.Combine(output, post.SafeFileName + ".docx");
        Assert.True(File.Exists(pdf));
        Assert.True(File.Exists(docx));
        Assert.True(new FileInfo(pdf).Length > 500);
        Assert.True(new FileInfo(docx).Length > 500);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(pdf), 0, 4));
        Assert.Equal("PK", Encoding.ASCII.GetString(File.ReadAllBytes(docx), 0, 2));
        Assert.True(File.Exists(Path.Combine(output, "manifest.tsv")));

        using var archive = ZipFile.OpenRead(docx);
        Assert.Contains(archive.Entries, entry =>
            entry.FullName.Contains("media/", StringComparison.Ordinal) && !entry.FullName.EndsWith(".rels"));
    }

    private static byte[] CreatePng()
    {
        using var bitmap = new SKBitmap(48, 32);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(30, 90, 160));
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

public sealed class CliTests
{
    [Fact]
    public void ParsesFormatsAndOptions()
    {
        var options = Cli.Parse(new[]
        {
            "--site", "https://example.com", "--formats", "pdf", "docx",
            "--limit", "3", "--per-page", "500", "--manifest", "--verbose"
        });
        options.Validate();
        Assert.Equal("https://example.com", options.Site);
        Assert.Equal(new HashSet<string> { "pdf", "docx" }, options.NormalizedFormats);
        Assert.Equal(3, options.Limit);
        Assert.Equal(100, options.PerPage);
        Assert.True(options.Manifest);
        Assert.True(options.Verbose);
    }

    [Fact]
    public void RejectsUnknownFormat()
    {
        var options = Cli.Parse(new[] { "--site", "https://example.com", "--formats", "odt" });
        Assert.Throws<ArgumentException>(() => options.Validate());
    }
}

internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        _handler = handler;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(_handler(request));
    }
}
