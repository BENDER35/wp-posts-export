namespace WpPostsExport;

/// <summary>Opciones de línea de comandos.</summary>
public sealed class CliOptions
{
    public const string Version = "1.1.0";
    public const int DefaultPerPage = 100;
    public const int DefaultTimeout = 30;
    public const double DefaultDelay = 0.2;

    public string Site { get; set; } = "";
    public string Source { get; set; } = "auto";
    public List<string> Formats { get; } = new() { "pdf", "docx" };
    public string Output { get; set; } = "export";
    public int PerPage { get; set; } = DefaultPerPage;
    public int Limit { get; set; }
    public string? After { get; set; }
    public string? Before { get; set; }
    public string? Status { get; set; }
    public string? Token { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string PasswordEnv { get; set; } = "WP_APP_PASSWORD";
    public double Delay { get; set; } = DefaultDelay;
    public int Timeout { get; set; } = DefaultTimeout;
    public bool Manifest { get; set; }
    public string Font { get; set; } = "";
    public string FontCjk { get; set; } = "";
    public string FontCyrillic { get; set; } = "";
    public string FontArabic { get; set; } = "";
    public bool Verbose { get; set; }
    public bool ShowHelp { get; set; }
    public bool ShowVersion { get; set; }

    public HashSet<string> NormalizedFormats =>
        Formats.Select(f => f.Trim().TrimStart('.').ToLowerInvariant())
               .Where(f => f.Length > 0)
               .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public string? ResolvedPassword
    {
        get
        {
            if (!string.IsNullOrEmpty(Password))
            {
                return Password;
            }
            if (!string.IsNullOrWhiteSpace(PasswordEnv))
            {
                var fromEnv = Environment.GetEnvironmentVariable(PasswordEnv);
                if (!string.IsNullOrEmpty(fromEnv))
                {
                    return fromEnv;
                }
            }
            return null;
        }
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Site))
        {
            throw new ArgumentException("Falta --site (URL del blog).");
        }
        if (Source is not ("auto" or "wordpress_com" or "self_hosted"))
        {
            throw new ArgumentException("--source debe ser auto, wordpress_com o self_hosted.");
        }
        PerPage = Math.Clamp(PerPage, 1, 100);
        Limit = Math.Max(0, Limit);
        Timeout = Math.Max(1, Timeout);
        Delay = Math.Max(0, Delay);
        var invalid = NormalizedFormats.Except(new[] { "pdf", "docx" }, StringComparer.OrdinalIgnoreCase).ToList();
        if (invalid.Count > 0)
        {
            throw new ArgumentException($"Formatos no soportados: {string.Join(", ", invalid)} (usa pdf, docx).");
        }
        if (NormalizedFormats.Count == 0)
        {
            throw new ArgumentException("Debes indicar al menos un formato: pdf o docx.");
        }
    }
}
