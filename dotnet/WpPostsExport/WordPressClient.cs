using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace WpPostsExport;

/// <summary>Error controlado de la API REST.</summary>
public sealed class ApiException : Exception
{
    public ApiException(string message) : base(message) { }
}

/// <summary>Cliente REST compatible con WordPress.com y WordPress autoalojado.</summary>
public sealed class WordPressClient : IDisposable
{
    public const string UserAgent = "wp-posts-export/1.1.0 (+https://github.com/BENDER35/wp-posts-export)";

    private readonly HttpClient _http;
    private readonly string? _bearer;
    private readonly (string User, string Password)? _basic;
    private readonly string _siteHost;
    private readonly int _timeout;
    private readonly Dictionary<string, List<string>> _termCache = new(StringComparer.Ordinal);

    public WordPressClient(CliOptions options, HttpMessageHandler? handler = null)
    {
        handler ??= new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All
        };
        _http = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        _bearer = string.IsNullOrWhiteSpace(options.Token) ? null : options.Token;
        var password = options.ResolvedPassword;
        _basic = !string.IsNullOrWhiteSpace(options.Username) && !string.IsNullOrEmpty(password)
            ? (options.Username!, password!)
            : null;
        _siteHost = Uri.TryCreate(NormalizeSite(options.Site), UriKind.Absolute, out var uri)
            ? uri.Host.ToLowerInvariant()
            : "";

        _timeout = Math.Clamp(options.Timeout, 1, 600);
    }

    /// <summary>Normaliza la URL del sitio y conserva el puerto si existe.</summary>
    public static string NormalizeSite(string site)
    {
        site = (site ?? "").Trim();
        if (site.Length == 0)
        {
            throw new ArgumentException("La URL del sitio está vacía.");
        }
        if (!site.Contains("://", StringComparison.Ordinal))
        {
            site = "https://" + site;
        }
        if (!Uri.TryCreate(site, UriKind.Absolute, out var uri))
        {
            throw new ArgumentException($"No se puede interpretar la URL del sitio: {site}");
        }
        var scheme = uri.Scheme is "http" or "https" ? uri.Scheme : "https";
        var authority = uri.GetLeftPart(UriPartial.Authority);
        if (scheme != uri.Scheme)
        {
            authority = scheme + authority[uri.Scheme.Length..];
        }
        return authority + uri.AbsolutePath.TrimEnd('/');
    }

    public async Task<(string Source, string ApiBase)> DetectSourceAsync(string site, CancellationToken ct = default)
    {
        var clean = NormalizeSite(site);
        var uri = new Uri(clean);
        var host = uri.Host.ToLowerInvariant();

        // 1) WordPress.com por nombre de host.
        if (host.EndsWith(".wordpress.com", StringComparison.Ordinal) || host == "wordpress.com")
        {
            return ("wordpress_com", $"https://public-api.wordpress.com/wp/v2/sites/{host}");
        }

        // 2) Autoalojado: probar primero para no confundir dominios propios.
        var apiBase = $"{clean}/wp-json/wp/v2";
        try
        {
            using var resp = await SendAsync($"{apiBase}/posts?per_page=1&_fields=id", publicOnly: false, ct: ct);
            if (resp.StatusCode == HttpStatusCode.OK)
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    Log.Info($"Sitio {clean} detectado como WordPress autoalojado");
                    return ("self_hosted", apiBase);
                }
            }
            if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                Log.Info($"Sitio {clean} requiere autenticación (autoalojado)");
                return ("self_hosted", apiBase);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            Log.Debug($"Detección autoalojada falló para {clean}: {ex.Message}");
        }

        // 3) Dominio propio de WordPress.com. Sin credenciales de terceros.
        try
        {
            var publicUrl = $"https://public-api.wordpress.com/wp/v2/sites/{host}/posts?number=1&_fields=ID,URL";
            using var resp = await SendAsync(publicUrl, publicOnly: true, timeoutSeconds: Math.Min(_timeout, 12), ct: ct);
            if (resp.StatusCode == HttpStatusCode.OK)
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Array
                    && doc.RootElement.GetArrayLength() > 0
                    && doc.RootElement[0].ValueKind == JsonValueKind.Object
                    && (doc.RootElement[0].TryGetProperty("ID", out var id) || doc.RootElement[0].TryGetProperty("id", out id))
                    && !string.IsNullOrEmpty(id.ToString()))
                {
                    Log.Info($"Dominio {host} detectado como WordPress.com");
                    return ("wordpress_com", $"https://public-api.wordpress.com/wp/v2/sites/{host}");
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            Log.Debug($"Detección WordPress.com falló para {host}: {ex.Message}");
        }

        // 4) Último intento: página principal con huellas de WordPress.
        try
        {
            using var resp = await SendAsync(clean, publicOnly: false, ct: ct);
            if (resp.StatusCode == HttpStatusCode.OK)
            {
                var html = await resp.Content.ReadAsStringAsync(ct);
                if (html.Contains("wp-content", StringComparison.OrdinalIgnoreCase)
                    || html.Contains("wp-includes", StringComparison.OrdinalIgnoreCase))
                {
                    Log.Info($"Sitio {clean} parece WordPress (API no visible sin autenticación)");
                    return ("self_hosted", apiBase);
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Log.Debug($"Comprobación de portada falló para {clean}: {ex.Message}");
        }

        throw new ApiException(
            $"No se pudo detectar una API WordPress en {site}. " +
            "Comprueba la URL o usa --source wordpress_com/self_hosted.");
    }

    public async Task<List<Post>> FetchPostsAsync(string source, string apiBase, CliOptions options, CancellationToken ct = default)
    {
        return source == "wordpress_com"
            ? await FetchWordPressComAsync(apiBase, options, ct)
            : await FetchSelfHostedAsync(apiBase, options, ct);
    }

    private async Task<List<Post>> FetchSelfHostedAsync(string apiBase, CliOptions options, CancellationToken ct)
    {
        var url = $"{apiBase}/posts";
        var posts = new List<Post>();
        var page = 1;
        var totalPages = 1;

        while (true)
        {
            var query = new List<string>
            {
                $"per_page={options.PerPage}",
                $"page={page}",
                "orderby=date",
                "order=asc",
                "context=view",
                "_embed=1"
            };
            AddParam(query, "status", options.Status, splitCommas: true);
            AddParam(query, "after", options.After);
            AddParam(query, "before", options.Before);

            var response = await GetJsonAsync($"{url}?{string.Join("&", query)}", ct);
            var root = response.Root;
            if (root.ValueKind != JsonValueKind.Array)
            {
                throw new ApiException($"Respuesta inesperada de {url}: {root.ValueKind}");
            }
            var count = root.GetArrayLength();
            if (count == 0)
            {
                break;
            }

            foreach (var raw in root.EnumerateArray())
            {
                posts.Add(ParseSelfHostedPost(raw));
            }

            totalPages = response.TotalPages ?? page;
            Log.Info($"Página {page}/{totalPages}: {count} entradas (total acumulado: {posts.Count})");

            if (options.Limit > 0 && posts.Count >= options.Limit)
            {
                posts = posts.Take(options.Limit).ToList();
                break;
            }
            if (page >= totalPages)
            {
                break;
            }

            page++;
            await DelayAsync(options.Delay, ct);
        }

        if (options.Limit > 0 && posts.Count < options.Limit)
        {
            Log.Warn($"Se obtuvieron {posts.Count} entradas; se solicitó un límite de {options.Limit}");
        }
        return posts;
    }

    private async Task<List<Post>> FetchWordPressComAsync(string apiBase, CliOptions options, CancellationToken ct)
    {
        var url = $"{apiBase}/posts";
        var posts = new List<Post>();
        var offset = 0;
        var page = 1;

        while (true)
        {
            var query = new List<string>
            {
                $"number={options.PerPage}",
                $"offset={offset}",
                "order_by=date",
                "order=asc"
            };
            AddParam(query, "status", options.Status, splitCommas: false);
            AddParam(query, "after", options.After);
            AddParam(query, "before", options.Before);

            var response = await GetJsonAsync($"{url}?{string.Join("&", query)}", ct);
            var root = response.Root;
            if (root.ValueKind != JsonValueKind.Array)
            {
                break;
            }
            var count = root.GetArrayLength();
            if (count == 0)
            {
                break;
            }

            foreach (var raw in root.EnumerateArray())
            {
                posts.Add(await ParseWordPressComPostAsync(raw, apiBase, options, ct));
            }

            Log.Info($"Página {page} (offset={offset}): {count} entradas (total acumulado: {posts.Count})");

            if (options.Limit > 0 && posts.Count >= options.Limit)
            {
                posts = posts.Take(options.Limit).ToList();
                break;
            }
            if (count < options.PerPage)
            {
                break;
            }

            offset += count;
            page++;
            await DelayAsync(options.Delay, ct);
        }

        return posts;
    }

    private static Post ParseSelfHostedPost(JsonElement raw)
    {
        return new Post
        {
            Id = GetId(raw, "id") ?? GetId(raw, "ID") ?? "",
            Title = HtmlProcessing.StripHtml(Field(raw, "title", "(sin título)")),
            Url = raw.TryGetProperty("link", out var link) ? link.ToString() : "",
            Date = raw.TryGetProperty("date", out var date) ? date.ToString() : "",
            Modified = raw.TryGetProperty("modified", out var modified) ? modified.ToString() : "",
            Status = raw.TryGetProperty("status", out var status) ? status.ToString() : "publish",
            Excerpt = HtmlProcessing.StripHtml(Field(raw, "excerpt")),
            Html = Field(raw, "content"),
            Author = EmbeddedAuthor(raw),
            Tags = ExtractTerms(raw, "tags"),
            Categories = ExtractTerms(raw, "categories")
        };
    }

    private async Task<Post> ParseWordPressComPostAsync(JsonElement raw, string apiBase, CliOptions options, CancellationToken ct)
    {
        var tagValues = StringList(raw, "tags");
        var catValues = StringList(raw, "categories");

        var tags = tagValues.Count > 0 && tagValues.All(IsNumeric)
            ? await ResolveTermsAsync(apiBase, "tags", tagValues, options, ct)
            : ExtractTerms(raw, "tags");
        var categories = catValues.Count > 0 && catValues.All(IsNumeric)
            ? await ResolveTermsAsync(apiBase, "categories", catValues, options, ct)
            : ExtractTerms(raw, "categories");

        return new Post
        {
            Id = GetId(raw, "id") ?? GetId(raw, "ID") ?? "",
            Title = HtmlProcessing.StripHtml(Field(raw, "title", "(sin título)")),
            Url = raw.TryGetProperty("link", out var link) ? link.ToString()
                : raw.TryGetProperty("URL", out var url) ? url.ToString() : "",
            Date = raw.TryGetProperty("date", out var date) ? date.ToString() : "",
            Modified = raw.TryGetProperty("modified", out var modified) ? modified.ToString() : "",
            Status = raw.TryGetProperty("status", out var status) ? status.ToString() : "publish",
            Excerpt = HtmlProcessing.StripHtml(Field(raw, "excerpt")),
            Html = Field(raw, "content"),
            Author = EmbeddedAuthor(raw),
            Tags = tags,
            Categories = categories
        };
    }

    private async Task<List<string>> ResolveTermsAsync(
        string apiBase, string taxonomy, List<string> ids, CliOptions options, CancellationToken ct)
    {
        var numericIds = ids.Where(IsNumeric).ToList();
        if (numericIds.Count == 0)
        {
            return new List<string>();
        }

        var cacheKey = $"{apiBase}|{taxonomy}|{string.Join(",", numericIds)}";
        if (_termCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var names = new List<string>();
        for (var i = 0; i < numericIds.Count; i += 100)
        {
            var chunk = numericIds.Skip(i).Take(100).ToList();
            try
            {
                var include = string.Join(",", chunk);
                var response = await GetJsonAsync(
                    $"{apiBase}/{taxonomy}?include={include}&per_page=100&_fields=id,name", ct);
                if (response.Root.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in response.Root.EnumerateArray())
                    {
                        names.Add(WebUtility.HtmlDecode(Field(item, "name")));
                    }
                }
            }
            catch (ApiException ex)
            {
                Log.Debug($"No se pudieron resolver {taxonomy} {string.Join(",", chunk.Take(3))}: {ex.Message}");
            }
        }

        _termCache[cacheKey] = names;
        return names;
    }

    private async Task<JsonResponse> GetJsonAsync(string url, CancellationToken ct, int retries = 3)
    {
        Exception? last = null;
        for (var attempt = 0; attempt < retries; attempt++)
        {
            try
            {
                using var resp = await SendAsync(url, publicOnly: false, ct: ct);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500)
                {
                    var wait = resp.Headers.RetryAfter?.Delta?.TotalSeconds ?? Math.Pow(2, attempt);
                    wait = Math.Clamp(wait, 0, 30);
                    Log.Warn($"HTTP {(int)resp.StatusCode} en {url}; reintentando en {wait:0.0}s");
                    await Task.Delay(TimeSpan.FromSeconds(wait), ct);
                    last = new ApiException($"HTTP {(int)resp.StatusCode}");
                    continue;
                }
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    throw new ApiException($"HTTP {(int)resp.StatusCode} en {url}: {Truncate(body, 200)}");
                }

                var text = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(text);
                var totalPages = resp.Headers.TryGetValues("X-WP-TotalPages", out var values)
                    && int.TryParse(values.FirstOrDefault(), out var parsed)
                    ? parsed
                    : (int?)null;
                return new JsonResponse(doc.RootElement.Clone(), totalPages);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                last = ex;
                if (attempt + 1 < retries)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1 + attempt), ct);
                }
            }
        }
        throw new ApiException($"Fallaron {retries} intentos para {url}: {last?.Message}");
    }

    private async Task<HttpResponseMessage> SendAsync(
        string url, bool publicOnly = false, int? timeoutSeconds = null, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!publicOnly)
        {
            if (_bearer is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _bearer);
            }
            else if (_basic is not null)
            {
                var raw = Encoding.UTF8.GetBytes($"{_basic.Value.User}:{_basic.Value.Password}");
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(raw));
            }
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds ?? _timeout));
        return await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cts.Token);
    }

    /// <summary>Descarga una imagen; solo envía credenciales al mismo host del blog.</summary>
    public async Task<byte[]?> DownloadImageAsync(string url, CancellationToken ct = default)
    {
        try
        {
            if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                return DecodeDataUri(url);
            }

            var sameHost = Uri.TryCreate(url, UriKind.Absolute, out var uri)
                           && uri.Host.Equals(_siteHost, StringComparison.OrdinalIgnoreCase);
            using var resp = await SendAsync(url, publicOnly: !sameHost, ct: ct);
            if (!resp.IsSuccessStatusCode)
            {
                Log.Debug($"Imagen omitida {url}: HTTP {(int)resp.StatusCode}");
                return null;
            }
            var contentType = resp.Content.Headers.ContentType?.MediaType ?? "";
            var data = await resp.Content.ReadAsByteArrayAsync(ct);
            if (data.Length < 100)
            {
                Log.Debug($"Imagen omitida {url}: {data.Length} bytes");
                return null;
            }
            if (contentType.Length > 0 && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug($"Imagen omitida {url}: tipo {contentType}");
                return null;
            }
            return data;
        }
        catch (Exception ex)
        {
            Log.Debug($"Imagen omitida {url}: {ex.Message}");
            return null;
        }
    }

    private static byte[]? DecodeDataUri(string url)
    {
        var comma = url.IndexOf(',');
        if (comma < 0 || !url[..comma].Contains(";base64", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        try
        {
            return Convert.FromBase64String(url[(comma + 1)..]);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string EmbeddedAuthor(JsonElement raw)
    {
        if (raw.TryGetProperty("_embedded", out var embedded)
            && embedded.ValueKind == JsonValueKind.Object
            && embedded.TryGetProperty("author", out var authors)
            && authors.ValueKind == JsonValueKind.Array
            && authors.GetArrayLength() > 0)
        {
            return WebUtility.HtmlDecode(Field(authors[0], "name"));
        }
        return "";
    }

    private static List<string> ExtractTerms(JsonElement raw, string taxonomy)
    {
        var names = new List<string>();
        if (!raw.TryGetProperty(taxonomy, out var rawTerms) || rawTerms.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var item in rawTerms.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object)
            {
                names.Add(WebUtility.HtmlDecode(Field(item, "name")));
            }
            else if (item.ValueKind == JsonValueKind.String)
            {
                names.Add(WebUtility.HtmlDecode(item.GetString() ?? ""));
            }
            else if (item.ValueKind == JsonValueKind.Number)
            {
                names.Add(item.ToString());
            }
        }

        var byId = new Dictionary<string, string>(StringComparer.Ordinal);
        if (raw.TryGetProperty("_embedded", out var embedded)
            && embedded.ValueKind == JsonValueKind.Object
            && embedded.TryGetProperty("wp:term", out var wpTerms)
            && wpTerms.ValueKind == JsonValueKind.Array)
        {
            foreach (var group in wpTerms.EnumerateArray())
            {
                if (group.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }
                foreach (var term in group.EnumerateArray())
                {
                    if (term.ValueKind == JsonValueKind.Object && term.TryGetProperty("id", out var id))
                    {
                        byId[id.ToString()] = WebUtility.HtmlDecode(Field(term, "name"));
                    }
                }
            }
        }

        if (byId.Count > 0)
        {
            names = names.Select(n => byId.TryGetValue(n, out var value) ? value : n).ToList();
        }
        return names.Where(n => n.Length > 0).ToList();
    }

    private static List<string> StringList(JsonElement raw, string property)
    {
        var result = new List<string>();
        if (raw.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                result.Add(item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : item.ToString());
            }
        }
        return result;
    }

    private static bool IsNumeric(string value) => long.TryParse(value, out _);

    public static string Field(JsonElement item, string key, string def = "")
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(key, out var value))
        {
            return def;
        }
        if (value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("rendered", out var rendered))
        {
            return rendered.ValueKind == JsonValueKind.String ? rendered.GetString() ?? def : rendered.ToString();
        }
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? def,
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null or JsonValueKind.Undefined => def,
            _ => value.ToString()
        };
    }

    private static string? GetId(JsonElement raw, string key)
    {
        if (!raw.TryGetProperty(key, out var value))
        {
            return null;
        }
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
    }

    private static void AddParam(List<string> query, string key, string? value, bool splitCommas = false)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }
        var values = splitCommas
            ? value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : new[] { value };
        foreach (var item in values)
        {
            query.Add($"{key}={Uri.EscapeDataString(item)}");
        }
    }

    private static async Task DelayAsync(double seconds, CancellationToken ct)
    {
        if (seconds > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Min(seconds, 60)), ct);
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max] + "…";

    public void Dispose() => _http.Dispose();

    private sealed record JsonResponse(JsonElement Root, int? TotalPages);
}
