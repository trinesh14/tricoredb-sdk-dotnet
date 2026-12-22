using System.Text;
using TriCoreDb.Tests.Support;

namespace TriCoreDb.Tests;

/// <summary>
/// queryCached's cache-aside behaviour, read back from a recording peer. A hit decodes
/// the stored rows without running the SQL; invalidate deletes the entry. No server.
/// </summary>
public class QueryCacheTests
{
    [Fact]
    public async Task A_cache_hit_returns_the_stored_rows_without_running_the_sql()
    {
        var payload = Encoding.UTF8.GetBytes("""{"columns":["id"],"rows":[["1"],["2"]]}""");
        var bytes = "[" + string.Join(",", payload) + "]";
        await using var peer = RecordingPeer.Answering($$"""{"CacheValue":{{bytes}}}""");
        await using var db = await peer.ConnectAsync();

        var rows = await db.QueryCachedAsync(
            "SELECT id FROM t", null, 30_000, new QueryCacheOptions { Key = "mykey" });

        Assert.Equal(new[] { "id" }, rows.Columns);
        Assert.Equal(2, rows.Count);
        Assert.Equal("1", rows[0][0]);
        Assert.Equal("2", rows[1][0]);
        peer.AssertSent("""{"Cache":{"Get":{"namespace":"query_cache","key":"mykey"}}}""");
    }

    [Fact]
    public async Task Invalidate_deletes_the_entry()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"deleted":true}}""");
        await using var db = await peer.ConnectAsync();

        var removed = await db.QueryCacheInvalidateAsync(
            "SELECT id FROM t", options: new QueryCacheOptions { Key = "mykey" });

        Assert.True(removed);
        peer.AssertSent("""{"Cache":{"Delete":{"namespace":"query_cache","key":"mykey"}}}""");
    }

    [Fact]
    public async Task A_non_positive_ttl_is_refused()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValue":null}""");
        await using var db = await peer.ConnectAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => db.QueryCachedAsync("SELECT 1", null, 0));
    }
}
