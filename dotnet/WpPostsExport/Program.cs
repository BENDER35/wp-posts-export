using System.Text;
using WpPostsExport;

// En Windows la consola puede usar una página de códigos heredada; forzar UTF-8
// evita que los acentos y otros caracteres Unicode se muestren como «?».
try
{
    Console.OutputEncoding = new UTF8Encoding(false);
}
catch (IOException)
{
    // Sin consola interactiva (por ejemplo, salida redirigida) no es crítico.
}

Log.Verbose = args.Contains("-v") || args.Contains("--verbose");

CliOptions options;
try
{
    options = Cli.Parse(args);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    Console.Error.WriteLine("Usa --help para ver las opciones.");
    return 2;
}

if (options.ShowHelp)
{
    Console.WriteLine(Cli.HelpText);
    return 0;
}
if (options.ShowVersion)
{
    Console.WriteLine($"WpPostsExport {CliOptions.Version}");
    return 0;
}

try
{
    options.Validate();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    Console.Error.WriteLine("Usa --help para ver las opciones.");
    return 2;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cts.Cancel();
};

try
{
    using var client = new WordPressClient(options);
    string source;
    string apiBase;

    if (options.Source == "auto")
    {
        (source, apiBase) = await client.DetectSourceAsync(options.Site, cts.Token);
    }
    else if (options.Source == "wordpress_com")
    {
        var host = new Uri(WordPressClient.NormalizeSite(options.Site)).Host.ToLowerInvariant();
        source = "wordpress_com";
        apiBase = $"https://public-api.wordpress.com/wp/v2/sites/{host}";
    }
    else
    {
        var site = WordPressClient.NormalizeSite(options.Site);
        source = "self_hosted";
        apiBase = $"{site}/wp-json/wp/v2";
    }

    Log.Info($"Fuente detectada: {source} -> {apiBase}");
    var posts = await client.FetchPostsAsync(source, apiBase, options, cts.Token);
    if (posts.Count == 0)
    {
        Log.Warn("No se encontraron entradas que exportar");
        return 0;
    }

    return await Exporter.ExportAsync(posts, options, client, cts.Token);
}
catch (OperationCanceledException)
{
    Log.Warn("Interrumpido por el usuario");
    return 130;
}
catch (Exception ex) when (ex is ApiException or ArgumentException or HttpRequestException or IOException or UriFormatException)
{
    Log.Error(ex.Message);
    return 2;
}
