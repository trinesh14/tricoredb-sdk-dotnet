using System.Text;
using TriCoreDb.Tests.Support;

namespace TriCoreDb.Tests.Live;

/// <summary>
/// The operations added for server 0.1.0-rc.3, against a real server.
/// </summary>
/// <remarks>
/// They run against the server named by <c>TRICORE_TEST_ADDR</c> (<c>host:port</c>, with
/// <c>TRICORE_TEST_USER</c> and <c>TRICORE_TEST_PASSWORD</c>) when it is set, and against
/// the suite's private server otherwise. A named server may be shared, so every name
/// used here starts with <c>net_</c> and carries a random suffix, and nothing this
/// class did not create is dropped, flushed or purged.
/// </remarks>
[Collection("live")]
[Trait("Category", "Live")]
public class OperationsLiveTests
{
    private readonly LiveServer _live;

    public OperationsLiveTests(LiveServer live) => _live = live;

    private Task<TriCoreClient> ConnectAsync() => LiveTarget.ConnectAsync(_live);

    private static byte[] B(string s) => Encoding.UTF8.GetBytes(s);

    private static string S(byte[]? b) => b is null ? "<null>" : Encoding.UTF8.GetString(b);

    // A JSON number in a decoded document or report: this driver hands every one back as a double.
    private static double Num(object? value) => Convert.ToDouble(value);

    private static Dictionary<string, object?> Doc(params (string Key, object? Value)[] fields) =>
        fields.ToDictionary(f => f.Key, f => f.Value);

    // -- cache -----------------------------------------------------------------------------

    [LiveTargetFact]
    public async Task Sorted_sets_rank_and_range()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_z");
        var added = await db.CacheZAddAsync(ns, "board", new[]
        {
            ScoredMember.OfText(1, "ann"), ScoredMember.OfText(2.5, "bob"), ScoredMember.OfText(3, "cy"),
        });
        Assert.Equal(new CacheZAddResult(3, 0), added);
        Assert.Equal(new CacheZAddResult(0, 1), await db.CacheZAddAsync(ns, "board", new[] { ScoredMember.OfText(9, "ann") }));
        Assert.Equal(3, await db.CacheZCardAsync(ns, "board"));
        Assert.Equal(9, await db.CacheZScoreAsync(ns, "board", B("ann")));
        Assert.Null(await db.CacheZScoreAsync(ns, "board", B("nobody")));
        Assert.Equal(2, await db.CacheZRankAsync(ns, "board", B("ann"), rev: false));
        Assert.Equal(0, await db.CacheZRankAsync(ns, "board", B("ann"), rev: true));
        Assert.Null(await db.CacheZRankAsync(ns, "board", B("nobody"), rev: false));

        var all = await db.CacheZRangeAsync(ns, "board", 0, -1, rev: false, withScores: true);
        Assert.Equal(new[] { "bob", "cy", "ann" }, all.Select(m => S(m.Member)));
        Assert.Equal(new double?[] { 2.5, 3, 9 }, all.Select(m => m.Score));
        var bare = await db.CacheZRangeAsync(ns, "board", 0, 0, rev: true, withScores: false);
        Assert.Equal("ann", S(Assert.Single(bare).Member));
        Assert.Null(bare[0].Score);

        var mid = await db.CacheZRangeByScoreAsync(
            ns, "board", ScoreBound.ExclusiveOf(2.5), ScoreBound.Max, rev: false, withScores: true);
        Assert.Equal(new[] { "cy", "ann" }, mid.Select(m => S(m.Member)));
        var paged = await db.CacheZRangeByScoreAsync(
            ns, "board", ScoreBound.Min, ScoreBound.Max, rev: false, withScores: false, limitOffset: 1, limitCount: 1);
        Assert.Equal("cy", S(Assert.Single(paged).Member));

        Assert.Equal(4.5, await db.CacheZIncrByAsync(ns, "board", B("cy"), 1.5));
        Assert.Equal(1, await db.CacheZRemAsync(ns, "board", new[] { B("cy"), B("nobody") }));
        Assert.Equal(2, await db.CacheZCardAsync(ns, "board"));
        await db.CacheClearNamespaceAsync(ns);
    }

    [LiveTargetFact]
    public async Task Locks_fence_with_a_rising_token()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_lock");
        var first = await db.CacheLockAcquireAsync(ns, "job", "worker-1", 60_000);
        Assert.True(first.Acquired);
        Assert.NotNull(first.Token);
        Assert.Equal("worker-1", first.Holder);

        var blocked = await db.CacheLockAcquireAsync(ns, "job", "worker-2", 60_000);
        Assert.False(blocked.Acquired);
        Assert.Null(blocked.Token);
        Assert.Equal("worker-1", blocked.Holder);

        var again = await db.CacheLockAcquireAsync(ns, "job", "worker-1", 60_000);
        Assert.Equal(first.Token, again.Token);

        var renewed = await db.CacheLockRenewAsync(ns, "job", "worker-1", 60_000);
        Assert.True(renewed.Renewed);
        Assert.Equal(first.Token, renewed.Token);
        Assert.False((await db.CacheLockRenewAsync(ns, "job", "worker-2", 60_000)).Renewed);

        Assert.False(await db.CacheLockReleaseAsync(ns, "job", "worker-2"));
        Assert.True(await db.CacheLockReleaseAsync(ns, "job", "worker-1"));
        var next = await db.CacheLockAcquireAsync(ns, "job", "worker-2", 60_000);
        Assert.True(next.Acquired);
        Assert.True(next.Token > first.Token, $"{next.Token} must be above {first.Token}");
        Assert.True(await db.CacheLockReleaseAsync(ns, "job", "worker-2"));
        await db.CacheClearNamespaceAsync(ns);
    }

    [LiveTargetFact]
    public async Task Bitmaps_and_hyperloglogs()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_bits");
        Assert.False(await db.CacheSetBitAsync(ns, "a", 7, true));
        Assert.True(await db.CacheSetBitAsync(ns, "a", 7, true));
        Assert.True(await db.CacheGetBitAsync(ns, "a", 7));
        Assert.False(await db.CacheGetBitAsync(ns, "a", 6));
        Assert.False(await db.CacheGetBitAsync(ns, "a", 4096));
        Assert.Equal(new byte[] { 1 }, await db.CacheGetAsync(ns, "a"));
        await db.CacheSetBitAsync(ns, "b", 0, true);
        Assert.Equal(1, await db.CacheBitCountAsync(ns, "a"));
        Assert.Equal(1, await db.CacheBitCountAsync(ns, "a", rangeStart: 0, rangeEnd: -1));
        Assert.Equal(7, await db.CacheBitPosAsync(ns, "a", true));
        Assert.Equal(1, await db.CacheBitOpAsync(ns, CacheBitOp.Or, "both", new[] { "a", "b" }));
        Assert.Equal(new byte[] { 0x81 }, await db.CacheGetAsync(ns, "both"));
        Assert.Equal(2, await db.CacheBitCountAsync(ns, "both"));

        Assert.True(await db.CachePfAddAsync(ns, "h1", new[] { B("a"), B("b"), B("c") }));
        Assert.True(await db.CachePfAddAsync(ns, "h2", new[] { B("c"), B("d") }));
        Assert.Equal(3, await db.CachePfCountAsync(ns, new[] { "h1" }));
        Assert.Equal(4, await db.CachePfCountAsync(ns, new[] { "h1", "h2" }));
        await db.CachePfMergeAsync(ns, "h3", new[] { "h1", "h2" });
        Assert.Equal(4, await db.CachePfCountAsync(ns, new[] { "h3" }));
        await db.CacheClearNamespaceAsync(ns);
    }

    [LiveTargetFact]
    public async Task Many_keys_in_one_request()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_multi");
        Assert.Equal(2, await db.CacheMSetAsync(ns, new[] { CacheEntry.OfText("a", "1"), CacheEntry.OfText("b", "2") }));
        var values = await db.CacheMGetAsync(ns, new[] { "a", "missing", "b", "a" });
        Assert.Equal(new[] { "1", "<null>", "2", "1" }, values.Select(S));

        var warmed = await db.CacheWarmAsync(ns, new[] { CacheEntry.OfText("a", "x"), CacheEntry.OfText("c", "3") });
        Assert.Equal(new CacheWarmResult(1, 1), warmed);
        Assert.Equal("1", await db.CacheGetTextAsync(ns, "a"));

        Assert.False(await db.CacheSetIfAsync(ns, "a", B("z"), CacheSetCondition.IfAbsent, CacheExpiry.Clear));
        Assert.True(await db.CacheSetIfAsync(ns, "a", B("z"), CacheSetCondition.IfPresent, CacheExpiry.Set(60_000)));
        Assert.NotNull(await db.CacheTtlAsync(ns, "a"));
        Assert.True(await db.CacheSetIfAsync(ns, "a", B("y"), CacheSetCondition.Always, CacheExpiry.Keep));
        Assert.NotNull(await db.CacheTtlAsync(ns, "a"));
        Assert.Equal("y", S(await db.CacheGetExAsync(ns, "a", CacheExpiry.Clear)));
        Assert.Null(await db.CacheTtlAsync(ns, "a"));

        Assert.Equal(2, await db.CacheAppendAsync(ns, "buf", B("ab")));
        Assert.Equal(4, await db.CacheAppendAsync(ns, "buf", B("cd")));
        Assert.True((await db.CacheCompareAndSwapAsync(ns, "buf", B("abcd"), B("next"))).Swapped);
        var lost = await db.CacheCompareAndSwapAsync(ns, "buf", B("abcd"), B("other"));
        Assert.False(lost.Swapped);
        Assert.Equal("next", lost.Current);
        Assert.True((await db.CacheCompareAndSwapAsync(ns, "fresh-key", null, B("made"))).Swapped);
        Assert.True((await db.CacheCompareAndSwapAsync(ns, "fresh-key", B("made"), null)).Swapped);
        Assert.False(await db.CacheExistsAsync(ns, "fresh-key"));

        Assert.Null(await db.CacheGetSetAsync(ns, "gs", B("1")));
        Assert.Equal("1", S(await db.CacheGetSetAsync(ns, "gs", B("2"), ttlMs: 60_000)));
        Assert.Equal("2", S(await db.CacheGetDelAsync(ns, "gs")));
        Assert.Null(await db.CacheGetDelAsync(ns, "gs"));

        var deadline = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 600_000;
        Assert.Equal(new CacheExpireAtResult(true, false), await db.CacheExpireAtAsync(ns, "b", deadline));
        Assert.Equal(new CacheExpireAtResult(false, false), await db.CacheExpireAtAsync(ns, "missing", deadline));

        Assert.Equal(5, await db.CacheHIncrByAsync(ns, "hash", B("n"), 5));
        Assert.Equal(3, await db.CacheHIncrByAsync(ns, "hash", B("n"), -2));
        await db.CacheClearNamespaceAsync(ns);
    }

    [LiveTargetFact]
    public async Task Lists_and_sets()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_coll");
        await db.CacheRPushAsync(ns, "src", new[] { B("a"), B("b"), B("c") });
        Assert.Equal("a", S(await db.CacheLMoveAsync(ns, "src", "dst", CacheListEnd.Left, CacheListEnd.Right)));
        Assert.Null(await db.CacheLMoveAsync(ns, "empty", "dst", CacheListEnd.Left, CacheListEnd.Right));
        Assert.Equal(new CacheTrimResult(1, 1), await db.CacheLTrimAsync(ns, "src", 0, 0));
        Assert.Equal(new[] { "b" }, (await db.CacheLRangeAsync(ns, "src", 0, -1)).Select(S));

        var popped = await db.CacheBLPopAsync(ns, new[] { "empty", "dst" }, 200);
        Assert.NotNull(popped);
        Assert.Equal("dst", popped!.Key);
        Assert.Equal("a", S(popped.Value));
        Assert.Null(await db.CacheBRPopAsync(ns, new[] { "empty" }, 100));
        Assert.Equal("b", S((await db.CacheBRPopAsync(ns, new[] { "src" }, 100))!.Value));

        await db.CacheSAddAsync(ns, "s1", new[] { B("a"), B("b") });
        await db.CacheSAddAsync(ns, "s2", new[] { B("b"), B("c") });
        Assert.Equal(new[] { "a", "b", "c" }, (await db.CacheSUnionAsync(ns, new[] { "s1", "s2" })).Select(S));
        Assert.Equal(new[] { "b" }, (await db.CacheSInterAsync(ns, new[] { "s1", "s2" })).Select(S));
        Assert.Equal(new[] { "a" }, (await db.CacheSDiffAsync(ns, new[] { "s1", "s2" })).Select(S));
        Assert.Single(await db.CacheSRandMemberAsync(ns, "s1"));
        var sampled = await db.CacheSRandMemberAsync(ns, "s1", count: -5);
        Assert.Equal(5, sampled.Count);
        Assert.All(sampled, m => Assert.Contains(S(m), new[] { "a", "b" }));
        await db.CacheClearNamespaceAsync(ns);
    }

    [LiveTargetFact]
    public async Task Pipelines_transactions_and_scripts()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_batch");
        var piped = await db.CachePipelineAsync(new[]
        {
            CacheCommand.Set(ns, "n", B("1")),
            CacheCommand.Get(ns, "n"),
            CacheCommand.Incr(ns, "n", 2),
            CacheCommand.Of("LPush", new Dictionary<string, object?> { ["namespace"] = ns, ["key"] = "n", ["values"] = new[] { B("x") } }),
            CacheCommand.Unit("Ping"),
        });
        Assert.Equal(new[] { true, true, true, false, true }, piped.Select(r => r.Ok));
        Assert.Equal("1", S(piped[1].Value));
        Assert.Equal(3, Num(piped[2].Json!["value"]));
        Assert.Contains("lpush", piped[3].Error);

        var txn = await db.CacheTransactionAsync(new[]
        {
            CacheCommand.Set(ns, "t", B("5")), CacheCommand.Incr(ns, "t"), CacheCommand.Get(ns, "t"),
        });
        Assert.All(txn, r => Assert.True(r.Ok));
        Assert.Equal("6", S(txn[2].Value));

        var script = Names.Unique("net_script");
        Assert.Equal(2, await db.CacheScriptLoadAsync(script, new[]
        {
            CacheCommand.Set(ns, "$1", B("$2")), CacheCommand.Get(ns, "$1"),
        }));
        var ran = await db.CacheScriptRunAsync(script, new[] { "greeting", "hello" });
        Assert.Equal("hello", S(ran[1].Value));
        Assert.Equal("hello", await db.CacheGetTextAsync(ns, "greeting"));
        var missing = await Assert.ThrowsAsync<TriCoreException>(() => db.CacheScriptRunAsync(Names.Unique("net_noscript")));
        Assert.Contains("no cache script", missing.Message);
        await db.CacheClearNamespaceAsync(ns);
    }

    [LiveTargetFact]
    public async Task Publish_and_poll()
    {
        await using var db = await ConnectAsync();
        var channel = Names.Unique("net_ch");
        var first = await db.CachePublishAsync(channel, "one");
        var second = await db.CachePublishAsync(channel, "two");
        Assert.True(second > first);

        var all = await db.CachePollAsync(new[] { channel });
        Assert.Equal(new[] { "one", "two" }, all.Messages.Select(m => m.Message));
        Assert.Equal(new[] { first, second }, all.Messages.Select(m => m.Id));
        Assert.All(all.Messages, m => Assert.Equal(channel, m.Channel));
        Assert.Equal(second, all.Next);

        var later = await db.CachePollAsync(new[] { channel }, after: first, limit: 10);
        Assert.Equal("two", Assert.Single(later.Messages).Message);
        Assert.Empty((await db.CachePollAsync(new[] { channel }, after: second)).Messages);
    }

    [LiveTargetFact]
    public async Task Freshness_limits_stats_and_database_wide_purges()
    {
        await using var db = await ConnectAsync();
        var ns = Names.Unique("net_fresh");
        var freshUntil = await db.CacheSetFreshAsync(ns, "page", B("body"), 60_000);
        Assert.True(freshUntil > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var hit = await db.CacheGetFreshAsync(ns, "page", "reader", 1_000);
        Assert.Equal("fresh", hit.State);
        Assert.Equal("body", hit.Value);

        var miss = await db.CacheGetFreshAsync(ns, "absent", "reader-1", 5_000);
        Assert.Equal("miss", miss.State);
        Assert.True(miss.Lease);
        var waiting = await db.CacheGetFreshAsync(ns, "absent", "reader-2", 5_000);
        Assert.False(waiting.Lease);
        Assert.NotNull(waiting.RetryAfterMs);

        await db.CacheSetMissingAsync(ns, "gone", 60_000);
        Assert.Equal("missing", (await db.CacheGetFreshAsync(ns, "gone", "reader", 1_000)).State);

        await db.CacheSetFreshAsync(ns, "bin", new byte[] { 0xff, 0xfe }, 60_000);
        var binary = await db.CacheGetFreshAsync(ns, "bin", "reader", 1_000);
        Assert.Null(binary.Value);
        Assert.Equal("fffe", binary.ValueHex);

        var limited = Names.Unique("net_lim");
        var limit = await db.CacheSetNamespaceLimitAsync(limited, maxKeys: 1, maxBytes: 1_000);
        Assert.Equal(1, limit.MaxKeys);
        Assert.Equal(1_000, limit.MaxBytes);
        await db.CacheSetAsync(limited, "a", B("1"));
        var refused = await Assert.ThrowsAsync<TriCoreException>(() => db.CacheSetAsync(limited, "b", B("1")));
        Assert.Contains("limited to 1", refused.Message);
        var held = await db.CacheGetNamespaceLimitAsync(limited);
        Assert.Equal(1, held.Keys);
        Assert.Equal(limited, held.Namespace);
        Assert.Null((await db.CacheSetNamespaceLimitAsync(limited)).MaxKeys);
        await db.CacheClearNamespaceAsync(limited);
        await db.CacheClearNamespaceAsync(ns);

        var stats = await db.CacheStatsAsync();
        Assert.Contains("hits", stats.Keys);
        Assert.Contains("misses", stats.Keys);

        // Database-wide, so they run in a database nothing else uses.
        var own = Names.Unique("net_db");
        await db.CacheSetAsync("n", "keep", B("1"), database: own);
        await db.CacheSetAsync("n", "brief", B("1"), ttlMs: 1, database: own);
        await Task.Delay(50);
        Assert.Equal(1, await db.CachePurgeExpiredAsync(own));
        Assert.Equal(1, await db.CacheFlushDatabaseAsync(own));
        Assert.Null(await db.CacheGetAsync("n", "keep", own));
    }

    [LiveTargetFact]
    public async Task Hot_keys_is_refused_until_the_server_tracks_them()
    {
        await using var db = await ConnectAsync();
        try
        {
            await db.CacheHotKeysAsync(5);
        }
        catch (TriCoreException e)
        {
            Assert.Contains("hot_keys", e.Message);
        }
    }

    // -- document --------------------------------------------------------------------------

    [LiveTargetFact]
    public async Task Documents_in_bulk()
    {
        await using var db = await ConnectAsync();
        var coll = Names.Unique("net_docs");
        await db.DocumentCreateCollectionAsync(coll);
        try
        {
            var ids = await db.DocumentInsertManyAsync(coll, new[]
            {
                Doc(("_id", "a"), ("n", 1), ("city", "Pune")),
                Doc(("_id", "b"), ("n", 2), ("city", "Delhi")),
                Doc(("n", 3), ("city", "Pune")),
            });
            Assert.Equal(3, ids.Count);
            Assert.Equal(new[] { "a", "b" }, ids.Take(2));
            var duplicate = await Assert.ThrowsAsync<TriCoreException>(() =>
                db.DocumentInsertManyAsync(coll, new[] { Doc(("_id", "z"), ("n", 9)), Doc(("_id", "a"), ("n", 9)) }));
            Assert.NotNull(duplicate.Message);
            Assert.Null(await db.DocumentGetAsync(coll, "z"));

            var replaced = await db.DocumentReplaceAsync(coll, "a", Doc(("n", 10)), returnDocument: ReturnDocument.After);
            Assert.True(replaced.Replaced);
            Assert.False(replaced.Inserted);
            Assert.Equal(10, Num(replaced.Document!["n"]));
            Assert.False(replaced.Document.ContainsKey("city"));
            var before = await db.DocumentReplaceAsync(coll, "a", Doc(("n", 11)), returnDocument: ReturnDocument.Before);
            Assert.Equal(10, Num(before.Document!["n"]));
            var upserted = await db.DocumentReplaceAsync(coll, "new", Doc(("n", 12)), upsert: true);
            Assert.True(upserted.Inserted);
            Assert.Null(upserted.Document);
            await Assert.ThrowsAsync<TriCoreException>(() => db.DocumentReplaceAsync(coll, "nope", Doc(("n", 1))));

            var plan = await db.DocumentExplainAsync(coll, DocumentFilter.Eq("city", "Pune"),
                limit: 5, sort: new[] { new SortKey("n", true) });
            Assert.Equal(false, plan["index_used"]);
            Assert.Contains("rows_examined", plan.Keys);

            await db.DocumentCreateIndexAsync(coll, "by_n", "n");
            var rebuilt = await db.DocumentRebuildIndexAsync(coll, "by_n");
            Assert.Equal("by_n", rebuilt.Rebuilt);
            Assert.Equal(4, rebuilt.Documents);
            Assert.Equal(0, (await db.DocumentPurgeExpiredAsync(coll)).Purged);

            Assert.Equal(1, await db.DocumentDeleteManyAsync(coll, DocumentFilter.Eq("city", "Pune")));
            Assert.Equal(0, await db.DocumentDeleteManyAsync(coll, DocumentFilter.Eq("city", "Pune")));

            var bulk = await db.DocumentBulkWriteAsync(coll, new[]
            {
                BulkOp.Insert(Doc(("n", 1)), "k1"),
                BulkOp.Insert(Doc(("n", 2))),
                BulkOp.UpdateOne("k1", DocumentUpdate.Set("n", 5)),
                BulkOp.Replace("k2", Doc(("n", 7)), upsert: true),
                BulkOp.Delete("b"),
            });
            Assert.Equal(2, bulk.Inserted);
            Assert.Equal(1, bulk.Updated);
            Assert.Equal(1, bulk.Upserted);
            Assert.Equal(1, bulk.Deleted);
            Assert.Equal("k1", bulk.InsertedIds[0]);
            Assert.Equal(5, Num((await db.DocumentGetAsync(coll, "k1"))!["n"]));
            Assert.Null(await db.DocumentGetAsync(coll, "b"));

            // One bad operation refuses the whole batch.
            await Assert.ThrowsAsync<TriCoreException>(() => db.DocumentBulkWriteAsync(coll, new[]
            {
                BulkOp.Insert(Doc(("n", 1)), "k9"), BulkOp.Insert(Doc(("n", 1)), "k1"),
            }));
            Assert.Null(await db.DocumentGetAsync(coll, "k9"));

            var renamed = coll + "_r";
            await db.DocumentRenameCollectionAsync(coll, renamed);
            coll = renamed;
            Assert.Equal(5, Num((await db.DocumentGetAsync(coll, "k1"))!["n"]));
        }
        finally
        {
            await db.DocumentDropCollectionAsync(coll);
        }
    }

    [LiveTargetFact]
    public async Task Collection_options_validate_default_and_version()
    {
        await using var db = await ConnectAsync();
        var coll = Names.Unique("net_opts");
        await db.DocumentCreateCollectionAsync(coll);
        try
        {
            var none = await db.DocumentGetCollectionOptionsAsync(coll);
            Assert.Null(none.Schema);
            Assert.False(none.Versioned);

            await db.DocumentInsertAsync(coll, Doc(("n", 1)), "a");
            var schema = new Dictionary<string, object?>
            {
                ["required"] = new[] { "n" },
                ["fields"] = new Dictionary<string, object?>
                {
                    ["n"] = new Dictionary<string, object?> { ["type"] = "number", ["minimum"] = 0 },
                },
            };
            var defaults = new Dictionary<string, object?> { ["tier"] = "free" };
            Assert.Equal(1, await db.DocumentSetCollectionOptionsAsync(coll, new CollectionOptions(schema, defaults, true)));

            var read = await db.DocumentGetCollectionOptionsAsync(coll);
            Assert.True(read.Versioned);
            Assert.Equal("free", read.Defaults!["tier"]);
            Assert.Equal(new object?[] { "n" }, (List<object?>)read.Schema!["required"]!);

            await Assert.ThrowsAsync<TriCoreException>(() => db.DocumentInsertAsync(coll, Doc(("n", -1)), "bad"));
            await db.DocumentInsertAsync(coll, Doc(("n", 2)), "b");
            var stored = await db.DocumentGetAsync(coll, "b");
            Assert.Equal("free", stored!["tier"]);
            Assert.Equal(1, Num(stored["_version"]));

            var swapped = await db.DocumentReplaceAsync(coll, "b", Doc(("n", 3)),
                returnDocument: ReturnDocument.After, expectedVersion: 1);
            Assert.Equal(2, Num(swapped.Document!["_version"]));
            var stale = await Assert.ThrowsAsync<TriCoreException>(() =>
                db.DocumentReplaceAsync(coll, "b", Doc(("n", 4)), expectedVersion: 1));
            Assert.Contains("version", stale.Message);
            await Assert.ThrowsAsync<TriCoreException>(() => db.DocumentBulkWriteAsync(coll, new[]
            {
                BulkOp.UpdateOne("b", DocumentUpdate.Set("n", 6), expectedVersion: 99),
            }));
            Assert.Equal(3, Num((await db.DocumentGetAsync(coll, "b"))!["n"]));
        }
        finally
        {
            await db.DocumentDropCollectionAsync(coll);
        }
    }

    [LiveTargetFact]
    public async Task Document_transactions_span_requests()
    {
        await using var db = await ConnectAsync();
        await using var other = await ConnectAsync();
        var coll = Names.Unique("net_dtx");
        await db.DocumentCreateCollectionAsync(coll);
        try
        {
            var txn = await db.DocumentBeginTransactionAsync();
            db.RequestTxn = txn;
            await db.DocumentInsertAsync(coll, Doc(("n", 1)), "t1");
            Assert.NotNull(await db.DocumentGetAsync(coll, "t1"));
            Assert.Null(await other.DocumentGetAsync(coll, "t1"));
            Assert.True(await db.DocumentCommitTransactionAsync(txn) >= 1);
            Assert.Null(db.RequestTxn);
            Assert.NotNull(await other.DocumentGetAsync(coll, "t1"));

            var second = await db.DocumentBeginTransactionAsync(serializable: true);
            db.RequestTxn = second;
            await db.DocumentInsertAsync(coll, Doc(("n", 2)), "t2");
            await db.DocumentRollbackTransactionAsync(second);
            Assert.Null(db.RequestTxn);
            Assert.Null(await db.DocumentGetAsync(coll, "t2"));
        }
        finally
        {
            db.RequestTxn = null;
            await db.DocumentDropCollectionAsync(coll);
        }
    }

    // -- vector ----------------------------------------------------------------------------

    private static Dictionary<string, object?> Meta(string tier) => new() { ["tier"] = tier };

    [LiveTargetFact]
    public async Task Vectors_in_batches_with_filters_and_counts()
    {
        await using var db = await ConnectAsync();
        var coll = Names.Unique("net_vec");
        await db.VectorCreateCollectionAsync(coll, 3, VectorMetric.Cosine);
        try
        {
            Assert.Equal(4, await db.VectorUpsertManyAsync(coll, new[]
            {
                new VectorItem("a", new[] { 1f, 0f, 0f }, Meta("gold")),
                new VectorItem("b", new[] { 0f, 1f, 0f }, Meta("free")),
                new VectorItem("c", new[] { 0f, 0f, 1f }, Meta("free")),
                new VectorItem("d", new[] { 0.9f, 0.1f, 0f }, new Dictionary<string, object?> { ["tier"] = "gold", ["_namespace"] = "p1" }),
            }));
            Assert.Equal(4, await db.VectorCountAsync(coll));
            Assert.Equal(2, await db.VectorCountAsync(coll, Meta("gold")));

            var batches = await db.VectorSearchBatchAsync(coll, new[] { new[] { 1f, 0f, 0f }, new[] { 0f, 1f, 0f } }, 2);
            Assert.Equal(2, batches.Count);
            Assert.Equal(new[] { "a", "d" }, batches[0].Select(m => m.Id));
            Assert.Equal("b", batches[1][0].Id);
            var filtered = await db.VectorSearchBatchAsync(coll, new[] { new[] { 0f, 1f, 0f } }, 3,
                new VectorSearchOptions { Filter = Meta("gold"), MinScore = 0.05, Exact = true });
            Assert.Equal(new[] { "d" }, filtered[0].Select(m => m.Id));

            var fused = await db.VectorSearchMultiAsync(coll, new[] { new[] { 1f, 0f, 0f }, new[] { 0f, 1f, 0f } }, 3,
                VectorFusion.Max, Meta("gold"));
            Assert.Equal(new[] { "a", "d" }, fused.Select(m => m.Id));

            var like = await db.VectorSearchByExamplesAsync(coll, new[] { VectorExample.Id("a") }, 2);
            Assert.Equal("d", like[0].Id);
            Assert.DoesNotContain(like, m => m.Id == "a");
            var withExample = await db.VectorSearchByExamplesAsync(
                coll, new[] { VectorExample.Vector(new[] { 1f, 0f, 0f }) }, 1,
                negative: new[] { VectorExample.Id("c") }, excludeExamples: false);
            Assert.Equal("a", withExample[0].Id);

            Assert.Equal(2, await db.VectorUpdateByFilterAsync(coll, Meta("gold"), new Dictionary<string, object?> { ["seen"] = true }));
            Assert.Equal(true, (await db.VectorGetAsync(coll, "a"))!.Metadata["seen"]);

            var partitions = await db.VectorListPartitionsAsync(coll);
            Assert.Equal("_namespace", partitions.Field);
            Assert.Equal(new VectorPartition("p1", 1), Assert.Single(partitions.Partitions));
            Assert.Equal(3, partitions.Unpartitioned);

            Assert.Equal(1, await db.VectorDeleteManyAsync(coll, new[] { "c", "nope" }));
            Assert.Equal(1, await db.VectorDeleteByFilterAsync(coll, Meta("free")));
            Assert.Equal(2, await db.VectorCountAsync(coll));

            Assert.Equal(true, (await db.VectorRebuildIndexAsync(coll))["rebuilt"]);
            Assert.Equal(coll, (await db.VectorIndexStatsAsync(coll))["collection"]);
            Assert.Contains("recall", (await db.VectorMeasureRecallAsync(coll, sample: 2, topK: 2)).Keys);
            Assert.Equal(8, Num((await db.VectorSetCollectionConfigAsync(coll, m: 8))["m"]));

            var copy = coll + "_copy";
            Assert.Equal(2, await db.VectorCopyCollectionAsync(coll, copy));
            var moved = coll + "_moved";
            await db.VectorRenameCollectionAsync(copy, moved);
            Assert.Equal(2, await db.VectorCountAsync(moved));
            await db.VectorDropCollectionAsync(moved);
        }
        finally
        {
            await db.VectorDropCollectionAsync(coll);
        }
    }

    [LiveTargetFact]
    public async Task Named_vectors_aliases_and_text()
    {
        await using var db = await ConnectAsync();
        var coll = Names.Unique("net_named");
        await db.VectorCreateCollectionAsync(coll, 3, VectorMetric.Cosine);
        try
        {
            await db.VectorAddNamedVectorAsync(coll, "title", 2, VectorMetric.Dot);
            await db.VectorUpsertNamedAsync(coll, "n1", new Dictionary<string, IReadOnlyList<float>>
            {
                ["default"] = new[] { 1f, 0f, 0f }, ["title"] = new[] { 1f, 0f },
            }, new Dictionary<string, object?> { ["k"] = 1 });
            await db.VectorUpsertNamedAsync(coll, "n2", new Dictionary<string, IReadOnlyList<float>>
            {
                ["default"] = new[] { 0f, 1f, 0f }, ["title"] = new[] { 0f, 1f },
            });
            Assert.Equal(2, await db.VectorCountAsync(coll));
            var config = await db.VectorSetCollectionConfigAsync(coll, efConstruction: 100);
            var named = Assert.Single((List<object?>)config["named"]!);
            Assert.Equal("title", ((Dictionary<string, object?>)named!)["name"]);

            var alias = Names.Unique("net_alias");
            await db.VectorSetAliasAsync(alias, coll);
            Assert.Contains(new VectorAlias(alias, coll), await db.VectorListAliasesAsync());
            Assert.Equal(2, await db.VectorCountAsync(alias));
            await db.VectorSetAliasAsync(alias, null);
            Assert.DoesNotContain(await db.VectorListAliasesAsync(), a => a.Alias == alias);
        }
        finally
        {
            await db.VectorDropCollectionAsync(coll);
        }

        var embedded = await db.VectorEmbedAsync(new[] { "hello world", "goodbye" }, 4);
        Assert.Equal(2, embedded.Count);
        Assert.All(embedded, v => Assert.Equal(4, v.Length));

        var texts = Names.Unique("net_text");
        await db.VectorCreateCollectionAsync(texts, 8, VectorMetric.Cosine);
        try
        {
            Assert.Equal(2, await db.VectorUpsertTextAsync(texts, new[]
            {
                new VectorText("t1", "hello world", new Dictionary<string, object?> { ["lang"] = "en" }),
                new VectorText("t2", "goodbye"),
            }));
            var stored = await db.VectorGetAsync(texts, "t1");
            Assert.Equal(8, stored!.Dimension);
            Assert.Equal("hello world", stored.Metadata["text"]);
            Assert.Equal("en", stored.Metadata["lang"]);
        }
        finally
        {
            await db.VectorDropCollectionAsync(texts);
        }
    }

    // -- graph -----------------------------------------------------------------------------

    private static readonly IReadOnlyDictionary<string, object?> NoProps = new Dictionary<string, object?>();

    private static GraphNode Node(string id, string name, params string[] labels) =>
        new(id, labels, new Dictionary<string, object?> { ["name"] = name });

    private static GraphEdge Edge(string id, string from, string to, string label = "K", double? weight = null) =>
        new(id, from, to, label, weight is null ? NoProps : new Dictionary<string, object?> { ["weight"] = weight });

    private static async Task<string> SeedGraphAsync(TriCoreClient db)
    {
        var graph = Names.Unique("net_g");
        await db.GraphCreateAsync(graph);
        var written = await db.GraphAddManyAsync(graph,
            new[] { Node("a", "A", "P"), Node("b", "B", "P"), Node("c", "C", "P", "Q"), Node("d", "D"), Node("e", "E") },
            new[] { Edge("ab", "a", "b", weight: 2), Edge("bc", "b", "c"), Edge("ca", "c", "a"), Edge("ac", "a", "c", "L"), Edge("cd", "c", "d") });
        Assert.Equal(new GraphBatchResult(5, 5), written);
        return graph;
    }

    [LiveTargetFact]
    public async Task Graph_batches_and_updates()
    {
        await using var db = await ConnectAsync();
        var graph = await SeedGraphAsync(db);
        try
        {
            // An edge to a node that is neither stored nor in the batch refuses the batch.
            await Assert.ThrowsAsync<TriCoreException>(() =>
                db.GraphAddManyAsync(graph, new[] { Node("x", "X") }, new[] { Edge("xz", "x", "nowhere") }));
            Assert.Null(await db.GraphGetNodeAsync(graph, "x"));

            var node = await db.GraphUpdateNodeAsync(graph, "a",
                new Dictionary<string, object?> { ["name"] = null, ["city"] = "Pune" },
                addLabels: new[] { "R" }, removeLabels: new[] { "P" });
            Assert.Equal(new[] { "R" }, node.Labels);
            Assert.Equal("Pune", node.Properties["city"]);
            Assert.False(node.Properties.ContainsKey("name"));

            var edge = await db.GraphUpdateEdgeAsync(graph, "ab", new Dictionary<string, object?> { ["weight"] = 3 }, label: "M");
            Assert.Equal("M", edge.Label);
            Assert.Equal(3, Num(edge.Properties["weight"]));
            Assert.Equal("a", edge.From);

            var copy = graph + "_copy";
            Assert.Equal(new GraphBatchResult(5, 5), await db.GraphCopyAsync(graph, copy));
            Assert.Equal(new GraphRemoveResult(1, 4), await db.GraphRemoveManyAsync(copy, new[] { "c", "nope" }, detach: true));
            Assert.Equal(new GraphRemoveResult(0, 1), await db.GraphRemoveManyAsync(copy, Array.Empty<string>(), new[] { "ab" }));
            Assert.Equal(4, (await db.GraphListNodesAsync(copy)).Total);
            await db.GraphDropAsync(copy);

            var imported = await db.GraphImportCsvAsync(graph,
                nodes: "id,labels,name\nx1,P,Xavier\nx2,P,Yann\n", edges: "id,from,to,label\nx1x2,x1,x2,K\n");
            Assert.Equal(new GraphBatchResult(2, 1), imported);
            Assert.Equal("Xavier", (await db.GraphGetNodeAsync(graph, "x1"))!.Properties["name"]);
        }
        finally
        {
            await db.GraphDropAsync(graph);
        }
    }

    [LiveTargetFact]
    public async Task Graph_traversals_and_algorithms()
    {
        await using var db = await ConnectAsync();
        var graph = await SeedGraphAsync(db);
        try
        {
            var walk = await db.GraphDfsAsync(graph, "a");
            Assert.Equal("a", walk.Nodes[0].Id);
            Assert.Equal(new[] { "a", "b", "c", "d" }, walk.Nodes.Select(n => n.Id).Order());
            Assert.Equal(2, walk.Nodes.Single(n => n.Id == "d").Depth);
            Assert.True((await db.GraphDfsAsync(graph, "a", GraphDirection.Both, "K", maxDepth: 2, limit: 2)).Truncated);

            var weak = await db.GraphConnectedComponentsAsync(graph);
            Assert.Equal(2, weak.Count);
            Assert.Equal(4, weak.Largest);
            Assert.Equal(new[] { "a", "b", "c", "d" }, weak.Components[0].Nodes);
            var strong = await db.GraphConnectedComponentsAsync(graph, GraphComponentKind.Strong, "K");
            Assert.Equal(3, strong.Count);
            Assert.Equal(3, strong.Components[0].Size);

            var cycle = await db.GraphDetectCycleAsync(graph);
            Assert.True(cycle.HasCycle);
            Assert.Equal(3, cycle.Cycle!.Nodes.Count);
            var none = await db.GraphDetectCycleAsync(graph, directed: false, label: "L");
            Assert.False(none.HasCycle);
            Assert.Null(none.Cycle);

            var stats = await db.GraphStatsAsync(graph);
            Assert.Equal(5, Num(stats["nodes"]));
            Assert.Equal(5, Num(stats["edges"]));
            Assert.Equal(5, Num((await db.GraphSchemaAsync(graph))["nodes"]));
            Assert.Equal(true, (await db.GraphCheckConsistencyAsync(graph))["consistent"]);

            var near = await db.GraphSubgraphAsync(graph, new[] { "a" });
            Assert.Equal(new[] { "a", "b", "c" }, near.Nodes.Select(n => n.Id).Order());
            Assert.Equal(new[] { "ab", "ac", "bc", "ca" }, near.Edges.Select(e => e.Id).Order());
            Assert.False(near.NodesTruncated);

            var shortest = await db.GraphKShortestPathsAsync(graph, "a", "c");
            Assert.Equal(2, shortest.Count);
            Assert.Equal(new[] { "a", "c" }, shortest[0].Nodes);
            Assert.Equal(1, shortest[0].Hops);
            Assert.Equal(new[] { "ab", "bc" }, shortest[1].Edges);
            var weighted = await db.GraphKShortestPathsAsync(graph, "a", "c", k: 1, label: "K", weightProperty: "weight");
            Assert.Equal(3.0, Assert.Single(weighted).Cost);
            Assert.Empty(await db.GraphKShortestPathsAsync(graph, "a", "e"));

            var paths = await db.GraphAllPathsAsync(graph, "a", "c");
            Assert.True(paths.Complete);
            Assert.Equal(2, paths.Paths.Count);
            Assert.Null(paths.StoppedBy);

            foreach (var measure in Enum.GetValues<GraphCentralityMeasure>())
            {
                var scores = await db.GraphCentralityAsync(graph, measure);
                Assert.Equal(5, scores.Count);
                Assert.Equal("c", scores[0].Id);
            }
            Assert.Equal(2, (await db.GraphCentralityAsync(graph, GraphCentralityMeasure.Eigenvector, directed: false, limit: 2, iterations: 10, tolerance: 0.001)).Count);

            var communities = await db.GraphCommunitiesAsync(graph);
            Assert.Equal(5, communities.Communities.Sum(c => c.Size));
            Assert.True(communities.Count >= 2);

            var triangles = await db.GraphTriangleCountAsync(graph);
            Assert.Equal(1, triangles.Triangles);
            Assert.Equal(1, triangles.Nodes.Single(n => n.Id == "a").Triangles);
            Assert.Equal(2, (await db.GraphTriangleCountAsync(graph, limit: 2)).Nodes.Count);

            var similar = await db.GraphNodeSimilarityAsync(graph, "a");
            Assert.NotEmpty(similar);
            Assert.All(similar, s => Assert.InRange(s.Score, 0.0, 1.0));
            Assert.True((await db.GraphNodeSimilarityAsync(graph, "a", metric: GraphSimilarityMetric.Overlap, limit: 1)).Count <= 1);

            var ranks = await db.GraphPageRankAsync(graph);
            Assert.Equal(5, ranks.Count);
            Assert.Equal("c", ranks[0].Id);
            Assert.Equal(1.0, ranks.Sum(r => r.Score), 6);
            Assert.Equal(2, (await db.GraphPageRankAsync(graph, damping: 0.5, iterations: 5, limit: 2)).Count);
        }
        finally
        {
            await db.GraphDropAsync(graph);
        }
    }

    [LiveTargetFact]
    public async Task Graph_schema_objects_cypher_writes_and_transactions()
    {
        await using var db = await ConnectAsync();
        var graph = await SeedGraphAsync(db);
        try
        {
            await db.GraphCreateNodeIndexAsync(graph, "by_name", new[] { "name" }, label: "P");
            await db.GraphCreateConstraintAsync(graph, "uniq_name", "P", "name", GraphConstraintKind.Unique);
            await db.GraphCreateConstraintAsync(graph, "req_w", "Z", "weight", GraphConstraintKind.Required, GraphConstraintTarget.Edge);
            var objects = await db.GraphListSchemaObjectsAsync(graph);
            Assert.Equal(new[] { "name" }, Assert.Single(objects.Indexes).Properties);
            Assert.Equal("P", objects.Indexes[0].Label);
            Assert.Equal(new[] { "uniq_name", "req_w" }, objects.Constraints.Select(c => c.Name));
            Assert.Equal("edge", objects.Constraints[1].Target);

            var found = await db.GraphFindNodesAsync(graph, "P", new Dictionary<string, object?> { ["name"] = "B" });
            Assert.Equal("b", Assert.Single(found.Nodes).Id);
            Assert.Contains("by_name", found.Plan);
            Assert.Equal(5, (await db.GraphFindNodesAsync(graph)).Nodes.Count);
            Assert.True((await db.GraphFindNodesAsync(graph, limit: 2)).Truncated);

            // The constraint now refuses a second P named B.
            await Assert.ThrowsAsync<TriCoreException>(() => db.GraphAddManyAsync(graph, new[] { Node("b2", "B", "P") }));

            await db.GraphDropSchemaObjectAsync(graph, "req_w");
            Assert.Single((await db.GraphListSchemaObjectsAsync(graph)).Constraints);
            await Assert.ThrowsAsync<TriCoreException>(() => db.GraphDropSchemaObjectAsync(graph, "nope"));

            var created = await db.GraphExecuteAsync(graph, "CREATE (n:P {name: 'Zed'})");
            Assert.Equal(1, Num(created["nodesCreated"]));
            Assert.Equal(1, Num((await db.GraphExecuteAsync(graph, "MATCH (n:P {name: 'Zed'}) SET n.age = 3"))["propertiesSet"]));

            var named = new Dictionary<string, object?> { ["name"] = "Tx1" };
            var txn = await db.GraphBeginTransactionAsync(graph);
            db.RequestTxn = txn;
            var queued = await db.GraphExecuteAsync(graph, "CREATE (n:P {name: 'Tx1'})");
            Assert.Equal(1, Num(queued["queued"]));
            db.RequestTxn = null;
            Assert.Empty((await db.GraphFindNodesAsync(graph, properties: named)).Nodes);
            db.RequestTxn = txn;
            Assert.Equal(1, Num((await db.GraphCommitTransactionAsync(graph, txn))["nodesCreated"]));
            Assert.Null(db.RequestTxn);
            Assert.Single((await db.GraphFindNodesAsync(graph, properties: named)).Nodes);

            var second = await db.GraphBeginTransactionAsync(graph);
            db.RequestTxn = second;
            await db.GraphExecuteAsync(graph, "CREATE (n:P {name: 'Tx2'})");
            await db.GraphRollbackTransactionAsync(graph, second);
            Assert.Null(db.RequestTxn);
            Assert.Empty((await db.GraphFindNodesAsync(graph, properties: new Dictionary<string, object?> { ["name"] = "Tx2" })).Nodes);
        }
        finally
        {
            db.RequestTxn = null;
            await db.GraphDropAsync(graph);
        }
    }
}
