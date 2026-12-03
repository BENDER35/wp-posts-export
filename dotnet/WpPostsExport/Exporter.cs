using System.Text;

namespace WpPostsExport;

/// <summary>Orquesta la generación de PDF/DOCX y el manifiesto.</summary>
public static class Exporter
{
    public static async Task<int> ExportAsync(
        IReadOnlyList<Post> posts,
        CliOptions options,
        WordPressClient client,
        CancellationToken ct = default)
    {
        var outputDir = Path.GetFullPath(PdfWriter.ExpandPath(options.Output));
        Directory.CreateDirectory(outputDir);

        var formats = options.NormalizedFormats
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var fonts = PdfWriter.CreateFontSet(options);
        var images = new ImageFetcher(client);

        var ok = 0;
        var failures = new List<(string Name, string Error)>();

        for (var index = 0; index < posts.Count; index++)
        {
            ct.ThrowIfCancellationRequested();
            var post = posts[index];
            Log.Info($"[{index + 1}/{posts.Count}] {Truncate(post.Title, 70)}");

            var baseUrl = string.IsNullOrWhiteSpace(post.Url) ? options.Site : post.Url;
            var (cleaned, imageUrls) = HtmlProcessing.CleanHtml(post.Html, baseUrl);
            var blocks = HtmlProcessing.HtmlToBlocks(cleaned);
            Log.Debug($"  {blocks.Count} bloques, {blocks.Count(b => b.Kind == "image")} imágenes, " +
                      $"{imageUrls.Count} URLs de imagen, HTML limpio de {cleaned.Length} caracteres");
            var fileName = post.SafeFileName;

            foreach (var format in formats)
            {
                var target = Path.Combine(outputDir, $"{fileName}.{format}");
                try
                {
                    if (format == "docx")
                    {
                        await DocxWriter.WriteAsync(post, blocks, target, images, ct);
                    }
                    else
                    {
                        await PdfWriter.WriteAsync(post, blocks, target, images, fonts, ct);
                    }
                    var size = new FileInfo(target).Length;
                    Log.Info($"  -> {Path.GetFileName(target)} ({size} bytes)");
                    ok++;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Log.Error($"  -> ERROR al generar {Path.GetFileName(target)}: {ex.Message}");
                    failures.Add((Path.GetFileName(target), ex.Message));
                }
            }
        }

        if (options.Manifest)
        {
            WriteManifest(outputDir, posts);
        }

        Log.Info($"Resumen: {ok} archivos generados, {failures.Count} errores");
        foreach (var (name, error) in failures)
        {
            Log.Error($"  {name}: {error}");
        }
        return failures.Count > 0 ? 1 : 0;
    }

    private static void WriteManifest(string outputDir, IReadOnlyList<Post> posts)
    {
        var path = Path.Combine(outputDir, "manifest.tsv");
        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));
        writer.Write("id\ttitle\tdate\turl\tstatus\n");
        foreach (var post in posts)
        {
            writer.Write(
                $"{Sanitize(post.Id)}\t{Sanitize(post.Title)}\t{Sanitize(post.Date)}\t" +
                $"{Sanitize(post.Url)}\t{Sanitize(post.Status)}\n");
        }
        Log.Info($"Manifest: {path}");
    }

    private static string Sanitize(string? value) =>
        (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

    private static string Truncate(string? value, int max)
    {
        value ??= "";
        return value.Length <= max ? value : value[..max];
    }
}
