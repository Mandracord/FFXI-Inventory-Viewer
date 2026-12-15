using System.Collections.Concurrent;
using System.Text.Json;

namespace FFXIInventoryViewer.Core;

public sealed record AuctionPrice(long? SingleMedianPrice, long? StackMedianPrice, DateTimeOffset? UpdatedAt);

public sealed class AuctionHouseClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private readonly ConcurrentDictionary<(string Server, ushort ItemId), CacheEntry> _cache = new();

    public async Task<AuctionPrice?> GetPriceAsync(string server, ushort itemId, CancellationToken cancellationToken = default)
    {
        var normalizedServer = server.Trim();
        if (normalizedServer.Length == 0) return null;

        var key = (normalizedServer.ToUpperInvariant(), itemId);
        if (_cache.TryGetValue(key, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
            return cached.Price;

        var url = $"https://vana-portal.com/api/v1/ah/servers/{Uri.EscapeDataString(normalizedServer)}/items/{itemId}";
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _cache[key] = new CacheEntry(DateTimeOffset.UtcNow + CacheDuration, null);
            return null;
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!document.RootElement.TryGetProperty("listing", out var listing) || listing.ValueKind != JsonValueKind.Object)
            return null;

        var price = new AuctionPrice(
            ReadInt64(listing, "single_median_price"),
            ReadInt64(listing, "stack_median_price"),
            ReadDateTimeOffset(listing, "updated_at"));
        if (price.SingleMedianPrice is null && price.StackMedianPrice is null) return null;

        _cache[key] = new CacheEntry(DateTimeOffset.UtcNow + CacheDuration, price);
        return price;
    }

    private static long? ReadInt64(JsonElement value, string propertyName)
        => value.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt64(out var number) ? number : null;

    private static DateTimeOffset? ReadDateTimeOffset(JsonElement value, string propertyName)
        => value.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            && property.TryGetDateTimeOffset(out var date) ? date : null;

    private sealed record CacheEntry(DateTimeOffset ExpiresAt, AuctionPrice? Price);
}
