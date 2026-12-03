using System.Text.RegularExpressions;

namespace WpPostsExport;

/// <summary>Entrada normalizada, independiente del proveedor.</summary>
public sealed class Post
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Url { get; init; } = "";
    public string Date { get; init; } = "";
    public string Modified { get; init; } = "";
    public string Status { get; init; } = "publish";
    public string Excerpt { get; init; } = "";
    public string Html { get; init; } = "";
    public string Author { get; init; } = "";
    public List<string> Tags { get; init; } = new();
    public List<string> Categories { get; init; } = new();

    private static readonly Regex InvalidChars = new(
        @"[^\w\-ÁÉÍÓÚáéíóúÑñÜüÇç .()]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex MultiSpace = new(
        @"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Nombre de archivo seguro, similar a la versión Python.</summary>
    public string SafeFileName
    {
        get
        {
            var title = Title ?? "";
            var value = InvalidChars.Replace(title, "").Trim();
            value = MultiSpace.Replace(value, " ").Trim();
            if (value.Length > 80)
            {
                value = value[..80].TrimEnd();
            }
            if (value.Length == 0)
            {
                value = $"post-{Id}";
            }
            var id = string.IsNullOrWhiteSpace(Id) ? "post" : Id;
            return $"{id}-{value}".Replace(' ', '_');
        }
    }
}

/// <summary>Bloque de contenido listo para DOCX/PDF.</summary>
public sealed record Block(string Kind, string Text = "", string Url = "", string Number = "")
{
    public static Block Heading(string kind, string text) => new(kind, text);
    public static Block Paragraph(string text) => new("p", text);
    public static Block Bullet(string text) => new("li", text);
    public static Block Ordered(string text, string number) => new("oli", text, Number: number);
    public static Block Quote(string text) => new("quote", text);
    public static Block Pre(string text) => new("pre", text);
    public static Block Image(string url, string alt) => new("image", alt, url);
    public static Block Hr() => new("hr");
}
