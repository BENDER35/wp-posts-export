using System.Security;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using SkiaSharp;

namespace WpPostsExport;

/// <summary>Genera documentos DOCX con Open XML (sin dependencias nativas).</summary>
public static class DocxWriter
{
    private const long EmuPerInch = 914400;
    private const long MaxImageWidthEmu = 5029200; // 5,5 pulgadas

    public static async Task WriteAsync(
        Post post,
        IReadOnlyList<Block> blocks,
        string outputPath,
        ImageFetcher images,
        CancellationToken ct = default)
    {
        using var doc = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        main.Document = new Document(new Body());
        var body = main.Document.Body!;

        AddTitle(body, post.Title);
        AddMeta(body, main, post);
        if (post.Categories.Count > 0)
        {
            AddText(body, "Categorías: " + string.Join(", ", post.Categories), size: 20);
        }
        if (post.Tags.Count > 0)
        {
            AddText(body, "Etiquetas: " + string.Join(", ", post.Tags), size: 20);
        }
        if (!string.IsNullOrWhiteSpace(post.Excerpt))
        {
            AddText(body, post.Excerpt, italic: true, size: 20, color: "555555");
        }
        AddText(body, "", size: 10);

        var imageId = 0;
        foreach (var block in blocks)
        {
            ct.ThrowIfCancellationRequested();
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
                            1 => 32,
                            2 => 28,
                            3 => 26,
                            4 => 24,
                            _ => 22
                        };
                        AddText(body, block.Text, bold: true, size: size, color: "1A3D6D", spaceBefore: 200);
                        break;
                    }
                case "p":
                    if (block.Text == "\n")
                    {
                        AddText(body, "", size: 10);
                    }
                    else
                    {
                        AddText(body, block.Text);
                    }
                    break;
                case "li":
                    AddText(body, "• " + block.Text, leftIndent: 360, hanging: 360);
                    break;
                case "oli":
                    AddText(body, $"{block.Number}. {block.Text}", leftIndent: 360, hanging: 360);
                    break;
                case "quote":
                    AddText(body, block.Text, italic: true, color: "444444", leftIndent: 720);
                    break;
                case "pre":
                    AddText(body, block.Text, size: 18, font: "Courier New", shading: "F2F2F2");
                    break;
                case "hr":
                    AddText(body, "────────────────────────", color: "999999", size: 16);
                    break;
                case "image":
                    {
                        var data = await images.GetAsync(block.Url, ct);
                        if (data is not null && TryAddImage(body, main, data, block.Text, ref imageId))
                        {
                            if (!string.IsNullOrWhiteSpace(block.Text))
                            {
                                AddText(body, block.Text, italic: true, size: 16, color: "666666", alignCenter: true);
                            }
                        }
                        else
                        {
                            AddText(body, $"[Imagen no disponible: {block.Url}]", italic: true, size: 16, color: "999999");
                        }
                        break;
                    }
            }
        }

        main.Document.Save();
    }

    private static void AddTitle(Body body, string title)
    {
        AddText(body, string.IsNullOrWhiteSpace(title) ? "(sin título)" : title,
            bold: true, size: 40, color: "1A3D6D", spaceAfter: 200);
    }

    private static void AddMeta(Body body, MainDocumentPart main, Post post)
    {
        var p = new Paragraph();
        p.Append(new ParagraphProperties(new SpacingBetweenLines { After = "40" }));

        AddRun(p, $"Fecha: {(string.IsNullOrWhiteSpace(post.Date) ? "N/A" : post.Date)}", italic: true, size: 18, color: "555555");
        if (!string.IsNullOrWhiteSpace(post.Modified))
        {
            AddRun(p, $"    Modificado: {post.Modified}", italic: true, size: 18, color: "555555");
        }
        if (!string.IsNullOrWhiteSpace(post.Author))
        {
            AddRun(p, $"    Autor: {post.Author}", italic: true, size: 18, color: "555555");
        }
        body.Append(p);

        if (!string.IsNullOrWhiteSpace(post.Url))
        {
            var linkParagraph = new Paragraph();
            linkParagraph.Append(new ParagraphProperties(new SpacingBetweenLines { After = "120" }));
            AddHyperlink(linkParagraph, main, post.Url, post.Url);
            body.Append(linkParagraph);
        }
    }

    private static void AddText(
        Body body,
        string text,
        bool bold = false,
        bool italic = false,
        int size = 22,
        string? color = null,
        string? font = null,
        int? leftIndent = null,
        int? hanging = null,
        string? shading = null,
        bool alignCenter = false,
        int spaceBefore = 0,
        int spaceAfter = 120)
    {
        var paragraph = new Paragraph();
        var props = new ParagraphProperties(
            new SpacingBetweenLines
            {
                Before = spaceBefore.ToString(),
                After = spaceAfter.ToString(),
                Line = "276",
                LineRule = LineSpacingRuleValues.Auto
            });
        if (leftIndent is not null)
        {
            props.Append(new Indentation { Left = leftIndent.ToString(), Hanging = hanging?.ToString() });
        }
        if (!string.IsNullOrWhiteSpace(shading))
        {
            props.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = shading });
        }
        if (alignCenter)
        {
            props.Append(new Justification { Val = JustificationValues.Center });
        }
        paragraph.Append(props);
        AddRun(paragraph, text, bold, italic, size, color, font);
        body.Append(paragraph);
    }

    private static void AddRun(
        Paragraph paragraph,
        string text,
        bool bold = false,
        bool italic = false,
        int size = 22,
        string? color = null,
        string? font = null)
    {
        var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var run = new Run();
        var props = new RunProperties();
        if (!string.IsNullOrWhiteSpace(font))
        {
            props.Append(new RunFonts { Ascii = font, HighAnsi = font, ComplexScript = font });
        }
        if (bold)
        {
            props.Append(new Bold());
        }
        if (italic)
        {
            props.Append(new Italic());
        }
        props.Append(new FontSize { Val = size.ToString() });
        if (!string.IsNullOrWhiteSpace(color))
        {
            props.Append(new Color { Val = color });
        }
        run.Append(props);

        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                run.Append(new Break());
            }
            run.Append(new Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
        }
        paragraph.Append(run);
    }

    private static void AddHyperlink(Paragraph paragraph, MainDocumentPart main, string url, string text)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            AddRun(paragraph, text, size: 18, color: "0563C1");
            return;
        }

        var relationship = main.AddHyperlinkRelationship(uri, true);
        var hyperlink = new Hyperlink { Id = relationship.Id };
        hyperlink.Append(new Run(
            new RunProperties(
                new RunStyle { Val = "Hyperlink" },
                new Color { Val = "0563C1" },
                new Underline { Val = UnderlineValues.Single },
                new FontSize { Val = "18" }),
            new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
        paragraph.Append(hyperlink);
    }

    private static bool TryAddImage(Body body, MainDocumentPart main, byte[] data, string alt, ref int imageId)
    {
        byte[] normalized;
        PartTypeInfo type;
        string extension;

        if (IsPng(data))
        {
            normalized = data;
            type = ImagePartType.Png;
            extension = "png";
        }
        else if (IsJpeg(data))
        {
            normalized = data;
            type = ImagePartType.Jpeg;
            extension = "jpg";
        }
        else if (IsGif(data))
        {
            normalized = data;
            type = ImagePartType.Gif;
            extension = "gif";
        }
        else if (IsBmp(data))
        {
            normalized = data;
            type = ImagePartType.Bmp;
            extension = "bmp";
        }
        else
        {
            try
            {
                using var bitmap = SKBitmap.Decode(data);
                if (bitmap is null)
                {
                    return false;
                }
                using var image = SKImage.FromBitmap(bitmap);
                using var encoded = image.Encode(SKEncodedImageFormat.Png, 90);
                if (encoded is null)
                {
                    return false;
                }
                normalized = encoded.ToArray();
                type = ImagePartType.Png;
                extension = "png";
            }
            catch
            {
                return false;
            }
        }

        int width;
        int height;
        try
        {
            using var bitmap = SKBitmap.Decode(normalized);
            if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0)
            {
                return false;
            }
            width = bitmap.Width;
            height = bitmap.Height;
        }
        catch
        {
            return false;
        }

        var imagePart = main.AddImagePart(type);
        using (var stream = new MemoryStream(normalized))
        {
            imagePart.FeedData(stream);
        }
        var relationshipId = main.GetIdOfPart(imagePart);

        var cx = Math.Min(MaxImageWidthEmu, width * 9525L);
        var cy = Math.Max(1, (long)(cx * (double)height / width));
        var id = ++imageId;
        var description = SecurityElement.Escape(alt) ?? "";
        var name = SecurityElement.Escape($"Imagen {id}.{extension}") ?? $"Imagen {id}.{extension}";

        var xml = $"""
            <w:p xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                 xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"
                 xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
                 xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture"
                 xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <w:pPr><w:jc w:val="center"/><w:spacing w:after="80"/></w:pPr>
              <w:r>
                <w:drawing>
                  <wp:inline distT="0" distB="0" distL="0" distR="0">
                    <wp:extent cx="{cx}" cy="{cy}"/>
                    <wp:effectExtent l="0" t="0" r="0" b="0"/>
                    <wp:docPr id="{id}" name="{name}" descr="{description}"/>
                    <wp:cNvGraphicFramePr>
                      <a:graphicFrameLocks noChangeAspect="1"/>
                    </wp:cNvGraphicFramePr>
                    <a:graphic>
                      <a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture">
                        <pic:pic>
                          <pic:nvPicPr>
                            <pic:cNvPr id="{id}" name="{name}" descr="{description}"/>
                            <pic:cNvPicPr/>
                          </pic:nvPicPr>
                          <pic:blipFill>
                            <a:blip r:embed="{relationshipId}"/>
                            <a:stretch><a:fillRect/></a:stretch>
                          </pic:blipFill>
                          <pic:spPr>
                            <a:xfrm>
                              <a:off x="0" y="0"/>
                              <a:ext cx="{cx}" cy="{cy}"/>
                            </a:xfrm>
                            <a:prstGeom prst="rect"><a:avLst/></a:prstGeom>
                          </pic:spPr>
                        </pic:pic>
                      </a:graphicData>
                    </a:graphic>
                  </wp:inline>
                </w:drawing>
              </w:r>
            </w:p>
            """;

        body.Append(new Paragraph(xml));
        return true;
    }

    private static bool IsPng(byte[] data) =>
        data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47;

    private static bool IsJpeg(byte[] data) =>
        data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF;

    private static bool IsGif(byte[] data) =>
        data.Length >= 6 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46;

    private static bool IsBmp(byte[] data) =>
        data.Length >= 2 && data[0] == 0x42 && data[1] == 0x4D;
}
