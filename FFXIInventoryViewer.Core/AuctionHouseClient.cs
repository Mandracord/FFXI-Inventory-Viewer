using System.Collections.Concurrent;
using System.Text.Json;
using System.Text;

namespace FFXIInventoryViewer.Core;

public sealed record AuctionPrice(long? SingleMedianPrice, long? StackMedianPrice, DateTimeOffset? UpdatedAt);

public sealed class AuctionHouseClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions CacheJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly ConcurrentDictionary<(string Server, ushort ItemId), CacheEntry> _cache = new();
    private readonly string? _persistentCachePath;
    private readonly object _persistScheduleLock = new();
    private readonly SemaphoreSlim _persistSemaphore = new(1, 1);
    private CancellationTokenSource? _persistDelay;

    public AuctionHouseClient(string? persistentCachePath = null)
    {
        _persistentCachePath = persistentCachePath;
        LoadPersistentCache();
    }

    private void LoadPersistentCache()
    {
        if (_persistentCachePath is null || !File.Exists(_persistentCachePath)) return;
        try
        {
            using var stream = File.OpenRead(_persistentCachePath);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return;
            foreach (var row in document.RootElement.EnumerateArray())
            {
                if (!TryGetPropertyIgnoreCase(row, "server", out var serverValue) || serverValue.ValueKind != JsonValueKind.String
                    || !TryGetPropertyIgnoreCase(row, "itemId", out var idValue) || !idValue.TryGetUInt16(out var itemId)
                    || !TryGetPropertyIgnoreCase(row, "expiresAt", out var expiresValue) || !expiresValue.TryGetDateTimeOffset(out var expiresAt)
                    || !TryGetPropertyIgnoreCase(row, "price", out var priceValue)) continue;
                AuctionPrice? price = null;
                if (priceValue.ValueKind == JsonValueKind.Object)
                    price = new AuctionPrice(ReadInt64(priceValue, "singleMedianPrice"), ReadInt64(priceValue, "stackMedianPrice"), ReadDateTimeOffset(priceValue, "updatedAt"));
                _cache[(serverValue.GetString()!.ToUpperInvariant(), itemId)] = new CacheEntry(expiresAt, price);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void SchedulePersistentCacheSave()
    {
        if (_persistentCachePath is null) return;
        lock (_persistScheduleLock)
        {
            _persistDelay?.Cancel();
            _persistDelay?.Dispose();
            _persistDelay = new CancellationTokenSource();
            _ = SavePersistentCacheAfterDelayAsync(_persistDelay.Token);
        }
    }

    private async Task SavePersistentCacheAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(750), cancellationToken);
            await _persistSemaphore.WaitAsync(cancellationToken);
            try
            {
                var directory = Path.GetDirectoryName(_persistentCachePath!);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                var rows = _cache.Select(entry => new PersistentEntry(entry.Key.Server, entry.Key.ItemId, entry.Value.ExpiresAt, entry.Value.Price)).ToArray();
                var temporaryPath = _persistentCachePath + ".tmp";
                await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(rows, CacheJsonOptions), new UTF8Encoding(false), cancellationToken);
                File.Move(temporaryPath, _persistentCachePath!, true);
            }
            finally { _persistSemaphore.Release(); }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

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
            return CachePrice(key, null);
        }

        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!TryGetPropertyIgnoreCase(document.RootElement, "listing", out var listing) || listing.ValueKind != JsonValueKind.Object)
            return CachePrice(key, null);

        var price = new AuctionPrice(
            ReadInt64(listing, "single_median_price"),
            ReadInt64(listing, "stack_median_price"),
            ReadDateTimeOffset(listing, "updated_at"));
        if (price.SingleMedianPrice is null && price.StackMedianPrice is null)
            return CachePrice(key, null);

        return CachePrice(key, price);
    }

    private AuctionPrice? CachePrice((string Server, ushort ItemId) key, AuctionPrice? price)
    {
        _cache[key] = new CacheEntry(DateTimeOffset.UtcNow + CacheDuration, price);
        SchedulePersistentCacheSave();
        return price;
    }

    public bool TryGetCachedPrice(string server, ushort itemId, out AuctionPrice? price)
    {
        var key = (server.Trim().ToUpperInvariant(), itemId);
        if (_cache.TryGetValue(key, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            price = cached.Price;
            return true;
        }
        price = null;
        return false;
    }

    private static long? ReadInt64(JsonElement value, string propertyName)
        => TryGetPropertyIgnoreCase(value, propertyName, out var property) && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt64(out var number) ? number : null;

    private static DateTimeOffset? ReadDateTimeOffset(JsonElement value, string propertyName)
        => TryGetPropertyIgnoreCase(value, propertyName, out var property) && property.ValueKind == JsonValueKind.String
            && property.TryGetDateTimeOffset(out var date) ? date : null;

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement property)
    {
        foreach (var candidate in element.EnumerateObject())
        {
            if (string.Equals(candidate.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                property = candidate.Value;
                return true;
            }
        }
        property = default;
        return false;
    }

    private sealed record CacheEntry(DateTimeOffset ExpiresAt, AuctionPrice? Price);
    private sealed record PersistentEntry(string Server, ushort ItemId, DateTimeOffset ExpiresAt, AuctionPrice? Price);
}
