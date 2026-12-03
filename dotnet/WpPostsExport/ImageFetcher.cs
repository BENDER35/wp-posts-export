namespace WpPostsExport;

/// <summary>Caché de imágenes compartida por los exportadores PDF y DOCX.</summary>
public sealed class ImageFetcher
{
    private readonly WordPressClient _client;
    private readonly Dictionary<string, byte[]?> _cache = new(StringComparer.Ordinal);

    public ImageFetcher(WordPressClient client)
    {
        _client = client;
    }

    public async Task<byte[]?> GetAsync(string url, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }
        if (_cache.TryGetValue(url, out var cached))
        {
            return cached;
        }
        var data = await _client.DownloadImageAsync(url, ct);
        _cache[url] = data;
        return data;
    }
}
