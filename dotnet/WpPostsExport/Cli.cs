using System.Globalization;

namespace WpPostsExport;

/// <summary>Registro sencillo por stderr, con marcas de tiempo como la versión Python.</summary>
public static class Log
{
    public static bool Verbose { get; set; }

    public static void Debug(string message)
    {
        if (Verbose)
        {
            Write("DEBUG", message);
        }
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARNING", message);
    public static void Error(string message) => Write("ERROR", message);

    private static void Write(string level, string message)
    {
        Console.Error.WriteLine($"{DateTime.Now:HH:mm:ss} {level} {message}");
    }
}

/// <summary>Interpretación de argumentos sin dependencias externas.</summary>
public static class Cli
{
    public static CliOptions Parse(string[] args)
    {
        var options = new CliOptions();
        var formatsSpecified = false;

        for (var i = 0; i < args.Length; i++)
        {
            var raw = args[i];
            string? inline = null;
            var name = raw;

            if (raw.StartsWith("--", StringComparison.Ordinal))
            {
                var eq = raw.IndexOf('=');
                if (eq > 2)
                {
                    name = raw[..eq];
                    inline = raw[(eq + 1)..];
                }
            }

            string NextValue(string option)
            {
                if (inline is not null)
                {
                    return inline;
                }
                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException($"Falta el valor de {option}.");
                }
                return args[++i];
            }

            switch (name)
            {
                case "-h":
                case "--help":
                    options.ShowHelp = true;
                    return options;
                case "--version":
                    options.ShowVersion = true;
                    return options;
                case "-s":
                case "--site":
                    options.Site = NextValue(name);
                    break;
                case "--source":
                    options.Source = NextValue(name).Trim().ToLowerInvariant();
                    break;
                case "-f":
                case "--formats":
                    options.Formats.Clear();
                    formatsSpecified = true;
                    if (inline is not null)
                    {
                        AddFormats(options.Formats, inline);
                    }
                    else
                    {
                        while (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                        {
                            AddFormats(options.Formats, args[++i]);
                        }
                    }
                    if (options.Formats.Count == 0)
                    {
                        throw new ArgumentException("--formats necesita al menos un valor (pdf, docx).");
                    }
                    break;
                case "-o":
                case "--output":
                    options.Output = NextValue(name);
                    break;
                case "--per-page":
                    options.PerPage = ParseInt(name, NextValue(name));
                    break;
                case "--limit":
                    options.Limit = ParseInt(name, NextValue(name));
                    break;
                case "--after":
                    options.After = NextValue(name);
                    break;
                case "--before":
                    options.Before = NextValue(name);
                    break;
                case "--status":
                    options.Status = NextValue(name);
                    break;
                case "--token":
                    options.Token = NextValue(name);
                    break;
                case "--username":
                    options.Username = NextValue(name);
                    break;
                case "--password":
                    options.Password = NextValue(name);
                    Log.Warn("Se ha usado --password; para evitar el historial usa --password-env.");
                    break;
                case "--password-env":
                    options.PasswordEnv = NextValue(name);
                    break;
                case "--delay":
                    options.Delay = ParseDouble(name, NextValue(name));
                    break;
                case "--timeout":
                    options.Timeout = ParseInt(name, NextValue(name));
                    break;
                case "--manifest":
                    options.Manifest = true;
                    break;
                case "--font":
                    options.Font = NextValue(name);
                    break;
                case "--font-cjk":
                    options.FontCjk = NextValue(name);
                    break;
                case "--font-cyrillic":
                    options.FontCyrillic = NextValue(name);
                    break;
                case "--font-arabic":
                    options.FontArabic = NextValue(name);
                    break;
                case "-v":
                case "--verbose":
                    options.Verbose = true;
                    break;
                default:
                    throw new ArgumentException($"Opción desconocida: {raw}");
            }
        }

        if (!formatsSpecified)
        {
            options.Formats.Clear();
            options.Formats.Add("pdf");
            options.Formats.Add("docx");
        }

        return options;
    }

    private static void AddFormats(List<string> formats, string value)
    {
        foreach (var part in value.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            formats.Add(part);
        }
    }

    private static int ParseInt(string option, string value)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
        {
            throw new ArgumentException($"Valor no válido para {option}: {value}");
        }
        return result;
    }

    private static double ParseDouble(string option, string value)
    {
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
        {
            throw new ArgumentException($"Valor no válido para {option}: {value}");
        }
        return result;
    }

    public static string HelpText => """
        WpPostsExport .NET 1.1.0
        Exporta TODAS las entradas de un blog WordPress (WordPress.com gratuito/de pago
        o instalación autoalojada) a PDF y/o DOCX usando su API REST.

        USO:
          WpPostsExport --site URL [opciones]

        OPCIONES PRINCIPALES:
          -s, --site URL            URL del blog (obligatorio)
              --source TIPO         auto (por defecto), wordpress_com o self_hosted
          -f, --formats LISTA       Formatos: pdf docx (por defecto ambos)
          -o, --output DIR          Directorio de salida (por defecto: export)
              --per-page N          Entradas por petición, 1-100 (por defecto: 100)
              --limit N             Limitar número de entradas (0 = todas)
              --after FECHA         Solo entradas posteriores a ISO 8601
              --before FECHA        Solo entradas anteriores a ISO 8601
              --status ESTADO       Filtrar por estado (publish, draft, private...)
              --manifest            Escribir manifest.tsv con el índice
              --delay SEGUNDOS      Pausa entre páginas (por defecto: 0.2)
              --timeout SEGUNDOS    Timeout HTTP (por defecto: 30)

        AUTENTICACIÓN:
              --token TOKEN         Token OAuth/Bearer (WordPress.com o autoalojado)
              --username USUARIO    Usuario para autenticación básica
              --password CLAVE      Contraseña de aplicación (evita el historial)
              --password-env VAR    Variable de entorno con la contraseña
                                    (por defecto: WP_APP_PASSWORD)

        FUENTES Y OTROS:
              --font RUTA           TTF para Unicode en PDF
              --font-cjk RUTA       TTF para chino, japonés o coreano
              --font-cyrillic RUTA  TTF para cirílico
              --font-arabic RUTA    TTF para árabe
          -v, --verbose             Registro detallado
              --version             Mostrar versión
          -h, --help                Mostrar esta ayuda

        EJEMPLOS:
          WpPostsExport --site https://en.blog.wordpress.com --output salida
          WpPostsExport --site https://wordpress.org/news --formats pdf --limit 5
          WpPostsExport --site https://mi-blog.com --after 2024-01-01T00:00:00 --manifest
          WpPostsExport --site https://mi-blog.com --username yo --password-env WP_APP_PASSWORD

        NOTAS:
          - Sin autenticación solo se obtiene contenido público.
          - Las entradas protegidas por contraseña no se incluyen.
          - Requiere .NET 10 para compilar; el ZIP de Windows es autocontenido.
        """;
}
