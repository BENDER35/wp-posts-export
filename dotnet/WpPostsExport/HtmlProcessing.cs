using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace WpPostsExport;

/// <summary>Limpieza de HTML y conversión a bloques estructurados.</summary>
public static class HtmlProcessing
{
    private static readonly HashSet<string> RemovedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "iframe", "form", "svg"
    };

    private static readonly HashSet<string> ContainerTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "figure", "div", "section", "article", "main", "header", "footer", "figcaption"
    };

    private static readonly Regex Whitespace = new(
        @"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Convierte HTML (incluido HTML escapado) en texto plano de una línea.</summary>
    public static string StripHtml(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }
        var text = HtmlEntity.DeEntitize(value);
        if (text.Contains('<') && text.Contains('>'))
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(text);
            text = doc.DocumentNode.InnerText;
            text = HtmlEntity.DeEntitize(text);
        }
        return Whitespace.Replace(text, " ").Trim();
    }

    /// <summary>Limpia HTML y devuelve (html_limpio, urls_de_imágenes).</summary>
    public static (string Html, List<string> ImageUrls) CleanHtml(string? rawHtml, string baseUrl)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(rawHtml ?? "");

        foreach (var node in doc.DocumentNode.Descendants()
                     .Where(n => RemovedTags.Contains(n.Name))
                     .ToList())
        {
            node.Remove();
        }

        var imageUrls = new List<string>();
        var index = 0;
        foreach (var img in doc.DocumentNode.Descendants("img").ToList())
        {
            var src = GetAttribute(img, "data-orig-file")
                      ?? GetAttribute(img, "src")
                      ?? GetAttribute(img, "data-src")
                      ?? "";
            if (string.IsNullOrWhiteSpace(src))
            {
                continue;
            }

            src = ResolveUrl(baseUrl, WebUtility.HtmlDecode(src.Trim()));
            if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                src = "https://" + src[7..];
            }

            var alt = GetAttribute(img, "alt") ?? "";
            index++;
            imageUrls.Add(src);
            img.SetAttributeValue("alt", string.IsNullOrWhiteSpace(alt) ? $"Imagen {index}" : alt);
            img.SetAttributeValue("src", src);
            foreach (var attr in new[] { "srcset", "data-src", "data-orig-file", "class" })
            {
                img.Attributes.Remove(attr);
            }
        }

        foreach (var a in doc.DocumentNode.Descendants("a"))
        {
            var href = GetAttribute(a, "href");
            if (!string.IsNullOrWhiteSpace(href))
            {
                a.SetAttributeValue("href", ResolveUrl(baseUrl, WebUtility.HtmlDecode(href.Trim())));
            }
        }

        return (doc.DocumentNode.InnerHtml, imageUrls);
    }

    /// <summary>Convierte HTML limpio en bloques (títulos, párrafos, listas, tablas...).</summary>
    public static List<Block> HtmlToBlocks(string? html)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html ?? "");
        foreach (var node in doc.DocumentNode.Descendants()
                     .Where(n => RemovedTags.Contains(n.Name))
                     .ToList())
        {
            node.Remove();
        }

        var blocks = new List<Block>();
        Walk(doc.DocumentNode, blocks);

        // Fusionar párrafos sueltos consecutivos que procedan de estilos inline.
        var merged = new List<Block>();
        foreach (var block in blocks)
        {
            if (merged.Count > 0
                && block.Kind == "p"
                && merged[^1].Kind == "p"
                && block.Text != "\n"
                && merged[^1].Text != "\n")
            {
                merged[^1] = merged[^1] with { Text = merged[^1].Text + " " + block.Text };
            }
            else
            {
                merged.Add(block);
            }
        }
        return merged;
    }

    private static void Walk(HtmlNode node, List<Block> blocks)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child is HtmlCommentNode)
            {
                continue;
            }
            if (child is HtmlTextNode textNode)
            {
                var text = CleanText(textNode.Text);
                if (text.Length > 0)
                {
                    blocks.Add(Block.Paragraph(text));
                }
                continue;
            }
            if (child.NodeType != HtmlNodeType.Element)
            {
                continue;
            }

            var name = child.Name.ToLowerInvariant();
            if (name.Length == 2 && name[0] == 'h' && name[1] >= '1' && name[1] <= '6')
            {
                var text = TextOf(child);
                if (text.Length > 0)
                {
                    blocks.Add(Block.Heading(name, text));
                }
            }
            else if (name == "p")
            {
                var text = TextOf(child);
                if (text.Length > 0)
                {
                    blocks.Add(Block.Paragraph(text));
                }
            }
            else if (name is "ul" or "ol")
            {
                WalkList(child, blocks);
            }
            else if (name == "li")
            {
                var text = ItemText(child);
                if (text.Length > 0)
                {
                    blocks.Add(Block.Bullet(text));
                }
            }
            else if (name == "blockquote")
            {
                var text = TextOf(child);
                if (text.Length > 0)
                {
                    blocks.Add(Block.Quote(text));
                }
            }
            else if (name == "img")
            {
                var url = GetAttribute(child, "src") ?? GetAttribute(child, "data-orig-file") ?? "";
                if (!string.IsNullOrWhiteSpace(url))
                {
                    blocks.Add(Block.Image(WebUtility.HtmlDecode(url), GetAttribute(child, "alt") ?? ""));
                }
            }
            else if (name == "hr")
            {
                blocks.Add(Block.Hr());
            }
            else if (name == "br")
            {
                blocks.Add(Block.Paragraph("\n"));
            }
            else if (name == "pre")
            {
                blocks.Add(Block.Pre(HtmlEntity.DeEntitize(child.InnerText).Trim('\r', '\n')));
            }
            else if (name == "table")
            {
                foreach (var row in child.Descendants("tr"))
                {
                    var cells = row.ChildNodes
                        .Where(n => n.NodeType == HtmlNodeType.Element && (n.Name is "th" or "td"))
                        .Select(TextOf)
                        .ToList();
                    if (cells.Any(c => c.Length > 0))
                    {
                        blocks.Add(Block.Paragraph(string.Join(" | ", cells)));
                    }
                }
            }
            else if (ContainerTags.Contains(name))
            {
                Walk(child, blocks);
            }
            else
            {
                Walk(child, blocks);
            }
        }
    }

    private static void WalkList(HtmlNode listTag, List<Block> blocks)
    {
        var ordered = listTag.Name.Equals("ol", StringComparison.OrdinalIgnoreCase);
        var number = 1;
        foreach (var li in listTag.Elements("li"))
        {
            var text = ItemText(li);
            if (text.Length > 0)
            {
                blocks.Add(ordered ? Block.Ordered(text, number.ToString()) : Block.Bullet(text));
            }
            number++;
            foreach (var sub in li.ChildNodes
                         .Where(n => n.NodeType == HtmlNodeType.Element && (n.Name is "ul" or "ol")))
            {
                WalkList(sub, blocks);
            }
        }
    }

    private static string ItemText(HtmlNode li)
    {
        var clone = li.CloneNode(true);
        foreach (var sub in clone.Descendants().Where(n => n.Name is "ul" or "ol").ToList())
        {
            sub.Remove();
        }
        return TextOf(clone);
    }

    private static string TextOf(HtmlNode node) => CleanText(HtmlEntity.DeEntitize(node.InnerText));

    private static string CleanText(string? text) =>
        Whitespace.Replace(text ?? "", " ").Trim();

    private static string? GetAttribute(HtmlNode node, string name)
    {
        var attr = node.Attributes[name];
        return attr?.Value;
    }

    /// <summary>Resuelve una URL relativa contra la URL base.</summary>
    public static string ResolveUrl(string baseUrl, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }
        if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("#", StringComparison.Ordinal))
        {
            return value;
        }
        if (value.StartsWith("//", StringComparison.Ordinal))
        {
            var scheme = Uri.TryCreate(baseUrl, UriKind.Absolute, out var b) ? b.Scheme : "https";
            return $"{scheme}:{value}";
        }
        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            return absolute.ToString();
        }
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri)
            && Uri.TryCreate(baseUri, value, out var resolved))
        {
            return resolved.ToString();
        }
        return value;
    }
}
