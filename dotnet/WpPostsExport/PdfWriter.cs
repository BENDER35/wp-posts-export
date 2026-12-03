using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SkiaSharp;

namespace WpPostsExport;

/// <summary>Conjunto de familias tipográficas para PDF.</summary>
public sealed class FontSet
{
    public string? Regular { get; init; }
    public string? Cjk { get; init; }
    public string? Cyrillic { get; init; }
    public string? Arabic { get; init; }

    public string? For(string? text)
    {
        text ??= "";
        if (Cyrillic is not null && text.Any(ch => ch is >= '\u0400' and <= '\u04FF'))
        {
            return Cyrillic;
        }
        if (Arabic is not null && text.Any(ch => ch is >= '\u0600' and <= '\u06FF'))
        {
            return Arabic;
        }
        if (Cjk is not null && text.Any(ch =>
                ch is >= '\u4E00' and <= '\u9FFF'
                or >= '\u3040' and <= '\u30FF'
                or >= '\uAC00' and <= '\uD7AF'))
        {
            return Cjk;
        }
        return Regular;
    }
}

/// <summary>Genera PDF con QuestPDF (Skia), con imágenes y texto Unicode.</summary>
public static class PdfWriter
{
    static PdfWriter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.EnableDebugging = false;
    }

    public static FontSet CreateFontSet(CliOptions options)
    {
        return new FontSet
        {
            Regular = RegisterFont(options.Font),
            Cjk = RegisterFont(options.FontCjk),
            Cyrillic = RegisterFont(options.FontCyrillic),
            Arabic = RegisterFont(options.FontArabic)
        };
    }

    /// <summary>Registra una fuente TTF y devuelve el nombre de familia si es válida.</summary>
    public static string? RegisterFont(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        var expanded = ExpandPath(path);
        if (!File.Exists(expanded))
        {
            Log.Warn($"Fuente no encontrada: {path}");
            return null;
        }
        try
        {
            using var stream = File.OpenRead(expanded);
            FontManager.RegisterFont(stream);
            using var typeface = SKTypeface.FromFile(expanded);
            var family = typeface?.FamilyName;
            if (!string.IsNullOrWhiteSpace(family))
            {
                Log.Debug($"Fuente registrada: {family} ({expanded})");
            }
            return family;
        }
        catch (Exception ex)
        {
            Log.Warn($"No se pudo registrar la fuente {path}: {ex.Message}");
            return null;
        }
    }

    public static async Task WriteAsync(
        Post post,
        IReadOnlyList<Block> blocks,
        string outputPath,
        ImageFetcher images,
        FontSet fonts,
        CancellationToken ct = default)
    {
        var prepared = new List<(Block Block, byte[]? Image)>();
        foreach (var block in blocks)
        {
            ct.ThrowIfCancellationRequested();
            byte[]? data = null;
            if (block.Kind == "image")
            {
                data = await images.GetAsync(block.Url, ct);
                if (data is not null && !IsDecodable(data))
                {
                    data = null;
                }
            }
            prepared.Add((block, data));
        }

        var title = string.IsNullOrWhiteSpace(post.Title) ? "(sin título)" : post.Title;
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.DefaultTextStyle(style =>
                {
                    // Desactivar ligaduras y alternativas contextuales para que el
                    // texto del PDF se pueda copiar/buscar correctamente.
                    var text = style.FontSize(10).LineHeight(1.45f)
                        .DisableFontFeature("liga")
                        .DisableFontFeature("clig")
                        .DisableFontFeature("dlig")
                        .DisableFontFeature("hlig")
                        .DisableFontFeature("calt");
                    return fonts.Regular is null ? text : text.FontFamily(fonts.Regular);
                });

                page.Footer().PaddingTop(6).Row(row =>
                {
                    WithFont(row.RelativeItem(), fonts.For(title))
                        .Text(title).FontSize(7).FontColor("#777777");
                    WithFont(row.ConstantItem(70).AlignRight(), fonts.Regular)
                        .DefaultTextStyle(style => style.FontSize(8).FontColor("#777777"))
                        .Text(text =>
                        {
                            text.CurrentPageNumber();
                            text.Span(" / ");
                            text.TotalPages();
                        });
                });

                page.Content().Column(column =>
                {
                    column.Spacing(5);

                    WithFont(column.Item(), fonts.For(title))
                        .Text(title).FontSize(20).Bold().FontColor("#1A3D6D");

                    var meta = new List<string>
                    {
                        $"Fecha: {(string.IsNullOrWhiteSpace(post.Date) ? "N/A" : post.Date)}"
                    };
                    if (!string.IsNullOrWhiteSpace(post.Modified))
                    {
                        meta.Add($"Modificado: {post.Modified}");
                    }
                    if (!string.IsNullOrWhiteSpace(post.Author))
                    {
                        meta.Add($"Autor: {post.Author}");
                    }
                    var metaText = string.Join("  |  ", meta);
                    WithFont(column.Item(), fonts.For(metaText))
                        .Text(metaText).FontSize(9).FontColor("#555555");

                    if (!string.IsNullOrWhiteSpace(post.Url))
                    {
                        column.Item().Text(post.Url).FontSize(8).FontColor("#0563C1").Underline();
                    }
                    if (post.Categories.Count > 0)
                    {
                        var categories = "Categorías: " + string.Join(", ", post.Categories);
                        WithFont(column.Item(), fonts.For(categories))
                            .Text(categories).FontSize(9).FontColor("#555555");
                    }
                    if (post.Tags.Count > 0)
                    {
                        var tags = "Etiquetas: " + string.Join(", ", post.Tags);
                        WithFont(column.Item(), fonts.For(tags))
                            .Text(tags).FontSize(9).FontColor("#555555");
                    }
                    if (!string.IsNullOrWhiteSpace(post.Excerpt))
                    {
                        WithFont(column.Item(), fonts.For(post.Excerpt))
                            .Text(post.Excerpt).FontSize(9).Italic().FontColor("#555555");
                    }
                    column.Item().PaddingBottom(4);

                    foreach (var (block, image) in prepared)
                    {
                        var family = fonts.For(block.Text);
                        switch (block.Kind)
                        {
                            case "h1":
                            case "h2":
                            case "h3":
                            case "h4":
                            case "h5":
                            case "h6":
                                {
                                    var level = block.Kind[1] - '0';
                                    var size = level switch
                                    {
                                        1 => 17f,
                                        2 => 15f,
                                        3 => 13.5f,
                                        4 => 12.5f,
                                        _ => 11.5f
                                    };
                                    WithFont(column.Item().PaddingTop(6), family)
                                        .Text(block.Text).FontSize(size).Bold().FontColor("#1A3D6D");
                                    break;
                                }
                            case "p":
                                if (block.Text == "\n")
                                {
                                    column.Item().PaddingBottom(4);
                                }
                                else
                                {
                                    WithFont(column.Item(), family).Text(block.Text);
                                }
                                break;
                            case "li":
                                WithFont(column.Item().PaddingLeft(12), family).Text(text =>
                                {
                                    text.Span("• ");
                                    text.Span(block.Text);
                                });
                                break;
                            case "oli":
                                WithFont(column.Item().PaddingLeft(12), family).Text(text =>
                                {
                                    text.Span($"{block.Number}. ");
                                    text.Span(block.Text);
                                });
                                break;
                            case "quote":
                                WithFont(
                                        column.Item()
                                            .BorderLeft(3).BorderColor("#CCCCCC").PaddingLeft(8),
                                        family)
                                    .Text(block.Text).Italic().FontColor("#555555");
                                break;
                            case "pre":
                                WithFont(
                                        column.Item().Background("#F5F5F5").Padding(6),
                                        family)
                                    .Text(block.Text).FontSize(8.5f).FontColor("#333333");
                                break;
                            case "hr":
                                column.Item().PaddingVertical(4).LineHorizontal(1, Unit.Point).LineColor("#CCCCCC");
                                break;
                            case "image":
                                if (image is not null)
                                {
                                    try
                                    {
                                        column.Item().AlignCenter().Image(image).FitWidth();
                                        if (!string.IsNullOrWhiteSpace(block.Text))
                                        {
                                            WithFont(column.Item().AlignCenter(), fonts.For(block.Text))
                                                .Text(block.Text).FontSize(8).FontColor("#666666").Italic();
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        Log.Debug($"No se pudo insertar imagen en PDF {block.Url}: {ex.Message}");
                                        column.Item().Text($"[Imagen: {block.Url}]").FontSize(8).FontColor("#999999");
                                    }
                                }
                                else
                                {
                                    column.Item().Text($"[Imagen no disponible: {block.Url}]")
                                        .FontSize(8).FontColor("#999999");
                                }
                                break;
                        }
                    }
                });
            });
        }).WithMetadata(new DocumentMetadata
        {
            Title = title,
            Author = string.IsNullOrWhiteSpace(post.Author) ? "wp-posts-export" : post.Author,
            Subject = $"Entrada WordPress: {post.Url}",
            Creator = "WpPostsExport .NET",
            Producer = "QuestPDF"
        });

        document.GeneratePdf(outputPath);
    }

    private static IContainer WithFont(IContainer container, string? family) =>
        string.IsNullOrWhiteSpace(family)
            ? container
            : container.DefaultTextStyle(style => style.FontFamily(family));

    private static bool IsDecodable(byte[] data)
    {
        try
        {
            using var bitmap = SKBitmap.Decode(data);
            return bitmap is not null && bitmap.Width > 0 && bitmap.Height > 0;
        }
        catch
        {
            return false;
        }
    }

    public static string ExpandPath(string path)
    {
        if (path == "~")
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
        if (path.StartsWith("~/", StringComparison.Ordinal)
            || path.StartsWith("~\\", StringComparison.Ordinal))
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[2..]);
        }
        return path;
    }
}
