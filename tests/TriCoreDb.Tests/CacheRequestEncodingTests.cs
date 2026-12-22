using TriCoreDb.Tests.Support;

namespace TriCoreDb.Tests;

/// <summary>
/// The request each cache method added for server 0.1.0-rc.3 puts on the wire, field for field.
/// The peer answers with a payload captured from a real server, so the same call also
/// proves the method can read what the server sends back.
/// </summary>
public class CacheRequestEncodingTests
{
    [Fact]
    public async Task SetFresh_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"freshUntilMs":1791870377760,"set":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetFreshAsync("s_namespace", "s_key", new byte[] { 1, 2 }, 7L, ttlMs: 7L);
        peer.AssertSent("""{"Cache":{"SetFresh":{"namespace":"s_namespace","key":"s_key","value":[1,2],"fresh_ms":7,"ttl_ms":7}}}""");
    }

    [Fact]
    public async Task SetFresh_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"freshUntilMs":1791870377760,"set":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetFreshAsync("s_namespace", "s_key", new byte[] { 1, 2 }, 7L);
        peer.AssertSent("""{"Cache":{"SetFresh":{"namespace":"s_namespace","key":"s_key","value":[1,2],"fresh_ms":7,"ttl_ms":null}}}""");
    }

    [Fact]
    public async Task GetFresh_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"refresh":true,"state":"stale","value":"v"}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetFreshAsync("s_namespace", "s_key", "s_owner", 7L);
        peer.AssertSent("""{"Cache":{"GetFresh":{"namespace":"s_namespace","key":"s_key","owner":"s_owner","lease_ms":7}}}""");
    }

    [Fact]
    public async Task SetMissing_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"set":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetMissingAsync("s_namespace", "s_key", 7L);
        peer.AssertSent("""{"Cache":{"SetMissing":{"namespace":"s_namespace","key":"s_key","ttl_ms":7}}}""");
    }

    [Fact]
    public async Task Warm_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"alreadyCached":1,"written":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheWarmAsync("s_namespace", new[] { new CacheEntry("k1", new byte[] { 1, 2 }) }, ttlMs: 7L);
        peer.AssertSent("""{"Cache":{"Warm":{"namespace":"s_namespace","entries":[{"key":"k1","value":[1,2]}],"ttl_ms":7}}}""");
    }

    [Fact]
    public async Task Warm_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"alreadyCached":1,"written":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheWarmAsync("s_namespace", new[] { new CacheEntry("k1", new byte[] { 1, 2 }) });
        peer.AssertSent("""{"Cache":{"Warm":{"namespace":"s_namespace","entries":[{"key":"k1","value":[1,2]}],"ttl_ms":null}}}""");
    }

    [Fact]
    public async Task MGet_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValues":[[97],null,[98],[97]]}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheMGetAsync("s_namespace", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"MGet":{"namespace":"s_namespace","keys":["a","b"]}}}""");
    }

    [Fact]
    public async Task MSet_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"set":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheMSetAsync("s_namespace", new[] { new CacheEntry("k1", new byte[] { 1, 2 }) }, ttlMs: 7L);
        peer.AssertSent("""{"Cache":{"MSet":{"namespace":"s_namespace","entries":[{"key":"k1","value":[1,2]}],"ttl_ms":7}}}""");
    }

    [Fact]
    public async Task MSet_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"set":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheMSetAsync("s_namespace", new[] { new CacheEntry("k1", new byte[] { 1, 2 }) });
        peer.AssertSent("""{"Cache":{"MSet":{"namespace":"s_namespace","entries":[{"key":"k1","value":[1,2]}],"ttl_ms":null}}}""");
    }

    [Fact]
    public async Task SetIf_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"set":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetIfAsync("s_namespace", "s_key", new byte[] { 1, 2 }, CacheSetCondition.IfAbsent, CacheExpiry.Set(9000));
        peer.AssertSent("""{"Cache":{"SetIf":{"namespace":"s_namespace","key":"s_key","value":[1,2],"condition":"IfAbsent","expiry":{"Set":{"ttl_ms":9000}}}}}""");
    }

    [Fact]
    public async Task ZAdd_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"added":3,"updated":0}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZAddAsync("s_namespace", "s_key", new[] { new ScoredMember(1.5, new byte[] { 1, 2 }) });
        peer.AssertSent("""{"Cache":{"ZAdd":{"namespace":"s_namespace","key":"s_key","members":[{"score":1.5,"member":[1,2]}]}}}""");
    }

    [Fact]
    public async Task ZRem_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"removed":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZRemAsync("s_namespace", "s_key", new[] { new byte[] { 1 }, new byte[] { 2 } });
        peer.AssertSent("""{"Cache":{"ZRem":{"namespace":"s_namespace","key":"s_key","members":[[1],[2]]}}}""");
    }

    [Fact]
    public async Task ZScore_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"score":1.0}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZScoreAsync("s_namespace", "s_key", new byte[] { 1, 2 });
        peer.AssertSent("""{"Cache":{"ZScore":{"namespace":"s_namespace","key":"s_key","member":[1,2]}}}""");
    }

    [Fact]
    public async Task ZCard_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"cardinality":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZCardAsync("s_namespace", "s_key");
        peer.AssertSent("""{"Cache":{"ZCard":{"namespace":"s_namespace","key":"s_key"}}}""");
    }

    [Fact]
    public async Task ZRank_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"rank":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZRankAsync("s_namespace", "s_key", new byte[] { 1, 2 }, true);
        peer.AssertSent("""{"Cache":{"ZRank":{"namespace":"s_namespace","key":"s_key","member":[1,2],"rev":true}}}""");
    }

    [Fact]
    public async Task ZRange_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"members":[{"member":[97],"score":1.0},{"member":[98],"score":2.5}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZRangeAsync("s_namespace", "s_key", 0L, -1L, true, true);
        peer.AssertSent("""{"Cache":{"ZRange":{"namespace":"s_namespace","key":"s_key","start":0,"stop":-1,"rev":true,"with_scores":true}}}""");
    }

    [Fact]
    public async Task ZRangeByScore_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"members":[[97],[98]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZRangeByScoreAsync("s_namespace", "s_key", new ScoreBound(1.5, true), new ScoreBound(1.5, true), true, true, limitOffset: 2L, limitCount: 10L);
        peer.AssertSent("""{"Cache":{"ZRangeByScore":{"namespace":"s_namespace","key":"s_key","min":{"value":1.5,"exclusive":true},"max":{"value":1.5,"exclusive":true},"rev":true,"with_scores":true,"limit":[2,10]}}}""");
    }

    [Fact]
    public async Task ZRangeByScore_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"members":[[97],[98]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZRangeByScoreAsync("s_namespace", "s_key", new ScoreBound(1.5, true), new ScoreBound(1.5, true), true, true);
        peer.AssertSent("""{"Cache":{"ZRangeByScore":{"namespace":"s_namespace","key":"s_key","min":{"value":1.5,"exclusive":true},"max":{"value":1.5,"exclusive":true},"rev":true,"with_scores":true,"limit":null}}}""");
    }

    [Fact]
    public async Task ZIncrBy_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"score":2.5}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheZIncrByAsync("s_namespace", "s_key", new byte[] { 1, 2 }, 1.5);
        peer.AssertSent("""{"Cache":{"ZIncrBy":{"namespace":"s_namespace","key":"s_key","member":[1,2],"by":1.5}}}""");
    }

    [Fact]
    public async Task LockAcquire_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"acquired":true,"expiresAtMs":1791870378335,"holder":"o1","token":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheLockAcquireAsync("s_namespace", "s_key", "s_owner", 7L);
        peer.AssertSent("""{"Cache":{"LockAcquire":{"namespace":"s_namespace","key":"s_key","owner":"s_owner","ttl_ms":7}}}""");
    }

    [Fact]
    public async Task LockRenew_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"expiresAtMs":null,"renewed":false,"token":null}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheLockRenewAsync("s_namespace", "s_key", "s_owner", 7L);
        peer.AssertSent("""{"Cache":{"LockRenew":{"namespace":"s_namespace","key":"s_key","owner":"s_owner","ttl_ms":7}}}""");
    }

    [Fact]
    public async Task LockRelease_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"released":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheLockReleaseAsync("s_namespace", "s_key", "s_owner");
        peer.AssertSent("""{"Cache":{"LockRelease":{"namespace":"s_namespace","key":"s_key","owner":"s_owner"}}}""");
    }

    [Fact]
    public async Task SetBit_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"previous":0}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetBitAsync("s_namespace", "s_key", 7L, true);
        peer.AssertSent("""{"Cache":{"SetBit":{"namespace":"s_namespace","key":"s_key","offset":7,"value":true}}}""");
    }

    [Fact]
    public async Task GetBit_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"bit":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetBitAsync("s_namespace", "s_key", 7L);
        peer.AssertSent("""{"Cache":{"GetBit":{"namespace":"s_namespace","key":"s_key","offset":7}}}""");
    }

    [Fact]
    public async Task BitCount_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBitCountAsync("s_namespace", "s_key", rangeStart: 0L, rangeEnd: -1L);
        peer.AssertSent("""{"Cache":{"BitCount":{"namespace":"s_namespace","key":"s_key","range":[0,-1]}}}""");
    }

    [Fact]
    public async Task BitCount_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBitCountAsync("s_namespace", "s_key");
        peer.AssertSent("""{"Cache":{"BitCount":{"namespace":"s_namespace","key":"s_key","range":null}}}""");
    }

    [Fact]
    public async Task BitPos_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"position":7}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBitPosAsync("s_namespace", "s_key", true, rangeStart: 0L, rangeEnd: -1L);
        peer.AssertSent("""{"Cache":{"BitPos":{"namespace":"s_namespace","key":"s_key","bit":true,"range":[0,-1]}}}""");
    }

    [Fact]
    public async Task BitPos_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"position":7}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBitPosAsync("s_namespace", "s_key", true);
        peer.AssertSent("""{"Cache":{"BitPos":{"namespace":"s_namespace","key":"s_key","bit":true,"range":null}}}""");
    }

    [Fact]
    public async Task BitOp_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"length":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBitOpAsync("s_namespace", CacheBitOp.Or, "s_dest", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"BitOp":{"namespace":"s_namespace","op":"Or","dest":"s_dest","keys":["a","b"]}}}""");
    }

    [Fact]
    public async Task PfAdd_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"changed":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePfAddAsync("s_namespace", "s_key", new[] { new byte[] { 1 }, new byte[] { 2 } });
        peer.AssertSent("""{"Cache":{"PfAdd":{"namespace":"s_namespace","key":"s_key","elements":[[1],[2]]}}}""");
    }

    [Fact]
    public async Task PfCount_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":4}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePfCountAsync("s_namespace", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"PfCount":{"namespace":"s_namespace","keys":["a","b"]}}}""");
    }

    [Fact]
    public async Task PfMerge_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"merged":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePfMergeAsync("s_namespace", "s_dest", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"PfMerge":{"namespace":"s_namespace","dest":"s_dest","sources":["a","b"]}}}""");
    }

    [Fact]
    public async Task LMove_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValue":[97]}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheLMoveAsync("s_namespace", "s_source", "s_destination", CacheListEnd.Right, CacheListEnd.Right);
        peer.AssertSent("""{"Cache":{"LMove":{"namespace":"s_namespace","source":"s_source","destination":"s_destination","from":"Right","to":"Right"}}}""");
    }

    [Fact]
    public async Task ExpireAt_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"deleted":false,"updated":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheExpireAtAsync("s_namespace", "s_key", 7L);
        peer.AssertSent("""{"Cache":{"ExpireAt":{"namespace":"s_namespace","key":"s_key","at_ms":7}}}""");
    }

    [Fact]
    public async Task Stats_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"eviction":{"evicted":0,"policy":"lru"},"hitRatio":0.72,"hits":18,"memory":{"enabled":true,"lowWaterBytes":241591860,"maxBytes":268435456,"measurements":0,"residentBytes":null},"misses":7}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheStatsAsync();
        peer.AssertSent("""{"Cache":"Stats"}""");
    }

    [Fact]
    public async Task FlushDatabase_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"cleared":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheFlushDatabaseAsync();
        peer.AssertSent("""{"Cache":"FlushDatabase"}""");
    }

    [Fact]
    public async Task Append_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"length":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheAppendAsync("s_namespace", "s_key", new byte[] { 1, 2 });
        peer.AssertSent("""{"Cache":{"Append":{"namespace":"s_namespace","key":"s_key","value":[1,2]}}}""");
    }

    [Fact]
    public async Task CompareAndSwap_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"current":"cd","swapped":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheCompareAndSwapAsync("s_namespace", "s_key", new byte[] { 1, 2 }, new byte[] { 3, 4 }, ttlMs: 7L);
        peer.AssertSent("""{"Cache":{"CompareAndSwap":{"namespace":"s_namespace","key":"s_key","expected":[1,2],"value":[3,4],"ttl_ms":7}}}""");
    }

    [Fact]
    public async Task CompareAndSwap_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"current":"cd","swapped":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheCompareAndSwapAsync("s_namespace", "s_key", new byte[] { 1, 2 }, new byte[] { 3, 4 });
        peer.AssertSent("""{"Cache":{"CompareAndSwap":{"namespace":"s_namespace","key":"s_key","expected":[1,2],"value":[3,4],"ttl_ms":null}}}""");
    }

    [Fact]
    public async Task GetDel_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValue":[99,100]}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetDelAsync("s_namespace", "s_key");
        peer.AssertSent("""{"Cache":{"GetDel":{"namespace":"s_namespace","key":"s_key"}}}""");
    }

    [Fact]
    public async Task GetSet_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValue":null}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetSetAsync("s_namespace", "s_key", new byte[] { 1, 2 }, ttlMs: 7L);
        peer.AssertSent("""{"Cache":{"GetSet":{"namespace":"s_namespace","key":"s_key","value":[1,2],"ttl_ms":7}}}""");
    }

    [Fact]
    public async Task GetSet_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValue":null}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetSetAsync("s_namespace", "s_key", new byte[] { 1, 2 });
        peer.AssertSent("""{"Cache":{"GetSet":{"namespace":"s_namespace","key":"s_key","value":[1,2],"ttl_ms":null}}}""");
    }

    [Fact]
    public async Task GetEx_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValue":[50]}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetExAsync("s_namespace", "s_key", CacheExpiry.Set(9000));
        peer.AssertSent("""{"Cache":{"GetEx":{"namespace":"s_namespace","key":"s_key","expiry":{"Set":{"ttl_ms":9000}}}}}""");
    }

    [Fact]
    public async Task LTrim_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"length":1,"removed":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheLTrimAsync("s_namespace", "s_key", 0L, -1L);
        peer.AssertSent("""{"Cache":{"LTrim":{"namespace":"s_namespace","key":"s_key","start":0,"stop":-1}}}""");
    }

    [Fact]
    public async Task SUnion_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":3,"members":[[97],[98],[99]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSUnionAsync("s_namespace", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"SUnion":{"namespace":"s_namespace","keys":["a","b"]}}}""");
    }

    [Fact]
    public async Task SInter_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"members":[[98]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSInterAsync("s_namespace", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"SInter":{"namespace":"s_namespace","keys":["a","b"]}}}""");
    }

    [Fact]
    public async Task SDiff_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"members":[[97]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSDiffAsync("s_namespace", new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"SDiff":{"namespace":"s_namespace","keys":["a","b"]}}}""");
    }

    [Fact]
    public async Task SRandMember_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"members":[[98]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSRandMemberAsync("s_namespace", "s_key", count: -3L);
        peer.AssertSent("""{"Cache":{"SRandMember":{"namespace":"s_namespace","key":"s_key","count":-3}}}""");
    }

    [Fact]
    public async Task SRandMember_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"members":[[98]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSRandMemberAsync("s_namespace", "s_key");
        peer.AssertSent("""{"Cache":{"SRandMember":{"namespace":"s_namespace","key":"s_key","count":null}}}""");
    }

    [Fact]
    public async Task HIncrBy_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"value":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheHIncrByAsync("s_namespace", "s_key", new byte[] { 1, 2 }, 7L);
        peer.AssertSent("""{"Cache":{"HIncrBy":{"namespace":"s_namespace","key":"s_key","field":[1,2],"by":7}}}""");
    }

    [Fact]
    public async Task Pipeline_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"results":[{"ok":{"Json":{"set":true}}},{"ok":{"CacheValue":[49]}},{"error":"invalid request: wrong type"},{"ok":{"Message":"pong"}}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePipelineAsync(new[] { CacheCommand.Set("n", "k", new byte[] { 1 }), CacheCommand.Unit("Ping") });
        peer.AssertSent("""{"Cache":{"Pipeline":{"ops":[{"Set":{"namespace":"n","key":"k","value":[1],"ttl_ms":null}},"Ping"]}}}""");
    }

    [Fact]
    public async Task Transaction_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"results":[{"ok":{"Json":{"set":true}}},{"ok":{"Json":{"value":3}}},{"ok":{"CacheValue":[51]}}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheTransactionAsync(new[] { CacheCommand.Set("n", "k", new byte[] { 1 }), CacheCommand.Unit("Ping") });
        peer.AssertSent("""{"Cache":{"Transaction":{"ops":[{"Set":{"namespace":"n","key":"k","value":[1],"ttl_ms":null}},"Ping"]}}}""");
    }

    [Fact]
    public async Task ScriptLoad_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"loaded":"s","ops":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheScriptLoadAsync("s_name", new[] { CacheCommand.Set("n", "k", new byte[] { 1 }), CacheCommand.Unit("Ping") });
        peer.AssertSent("""{"Cache":{"ScriptLoad":{"name":"s_name","ops":[{"Set":{"namespace":"n","key":"k","value":[1],"ttl_ms":null}},"Ping"]}}}""");
    }

    [Fact]
    public async Task ScriptRun_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"ops":[{"Get":{"key":"sk","namespace":"n"}}],"results":[{"ok":{"CacheValue":[115,118]}}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheScriptRunAsync("s_name", args: new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"ScriptRun":{"name":"s_name","args":["a","b"]}}}""");
    }

    [Fact]
    public async Task ScriptRun_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"ops":[{"Get":{"key":"sk","namespace":"n"}}],"results":[{"ok":{"CacheValue":[115,118]}}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheScriptRunAsync("s_name");
        peer.AssertSent("""{"Cache":{"ScriptRun":{"name":"s_name","args":[]}}}""");
    }

    [Fact]
    public async Task HotKeys_sends_every_field()
    {
        await using var peer = RecordingPeer.Refusing();
        await using var db = await peer.ConnectAsync();
        await Assert.ThrowsAsync<TriCoreException>(() => db.CacheHotKeysAsync(limit: 3));
        peer.AssertSent("""{"Cache":{"HotKeys":{"limit":3}}}""");
    }

    [Fact]
    public async Task HotKeys_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Refusing();
        await using var db = await peer.ConnectAsync();
        await Assert.ThrowsAsync<TriCoreException>(() => db.CacheHotKeysAsync());
        peer.AssertSent("""{"Cache":{"HotKeys":{"limit":null}}}""");
    }

    [Fact]
    public async Task PurgeExpired_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"purged":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePurgeExpiredAsync();
        peer.AssertSent("""{"Cache":"PurgeExpired"}""");
    }

    [Fact]
    public async Task BLPop_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValues":[[108,50],[97]]}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBLPopAsync("s_namespace", new[] { "a", "b" }, 7L);
        peer.AssertSent("""{"Cache":{"BLPop":{"namespace":"s_namespace","keys":["a","b"],"timeout_ms":7}}}""");
    }

    [Fact]
    public async Task BRPop_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"CacheValues":[null,null]}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheBRPopAsync("s_namespace", new[] { "a", "b" }, 7L);
        peer.AssertSent("""{"Cache":{"BRPop":{"namespace":"s_namespace","keys":["a","b"],"timeout_ms":7}}}""");
    }

    [Fact]
    public async Task SetNamespaceLimit_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"bytes":0,"keys":0,"max_bytes":1000,"max_keys":2,"namespace":"n"}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetNamespaceLimitAsync("s_namespace", maxKeys: 7L, maxBytes: 7L);
        peer.AssertSent("""{"Cache":{"SetNamespaceLimit":{"namespace":"s_namespace","max_keys":7,"max_bytes":7}}}""");
    }

    [Fact]
    public async Task SetNamespaceLimit_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"bytes":0,"keys":0,"max_bytes":1000,"max_keys":2,"namespace":"n"}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheSetNamespaceLimitAsync("s_namespace");
        peer.AssertSent("""{"Cache":{"SetNamespaceLimit":{"namespace":"s_namespace","max_keys":null,"max_bytes":null}}}""");
    }

    [Fact]
    public async Task GetNamespaceLimit_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"bytes":2,"keys":2,"max_bytes":null,"max_keys":null,"namespace":"n"}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGetNamespaceLimitAsync("s_namespace");
        peer.AssertSent("""{"Cache":{"GetNamespaceLimit":{"namespace":"s_namespace"}}}""");
    }

    [Fact]
    public async Task Publish_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"channel":"c","id":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePublishAsync("s_channel", "s_message");
        peer.AssertSent("""{"Cache":{"Publish":{"channel":"s_channel","message":"s_message"}}}""");
    }

    [Fact]
    public async Task Poll_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"messages":[{"at_ms":1791870319843,"channel":"c","id":5,"message":"hello"}],"next":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePollAsync(new[] { "a", "b" }, after: 7L, limit: 3);
        peer.AssertSent("""{"Cache":{"Poll":{"channels":["a","b"],"after":7,"limit":3}}}""");
    }

    [Fact]
    public async Task Poll_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"messages":[{"at_ms":1791870319843,"channel":"c","id":5,"message":"hello"}],"next":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.CachePollAsync(new[] { "a", "b" });
        peer.AssertSent("""{"Cache":{"Poll":{"channels":["a","b"],"after":0,"limit":100}}}""");
    }

    [Fact]
    public async Task GeoAdd_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"added":1,"updated":0}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGeoAddAsync("s_namespace", "s_key", new[] { new GeoMember(new byte[] { 97 }, 1.5, 2.5) });
        peer.AssertSent("""{"Cache":{"GeoAdd":{"namespace":"s_namespace","key":"s_key","members":[{"member":[97],"lon":1.5,"lat":2.5}]}}}""");
    }

    [Fact]
    public async Task GeoPos_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"positions":[{"lon":1.5,"lat":2.5},null]}}""");
        await using var db = await peer.ConnectAsync();
        var positions = await db.CacheGeoPositionsAsync("s_namespace", "s_key", new[] { new byte[] { 97 }, new byte[] { 98 } });
        Assert.Null(positions[1]);
        peer.AssertSent("""{"Cache":{"GeoPos":{"namespace":"s_namespace","key":"s_key","members":[[97],[98]]}}}""");
    }

    [Fact]
    public async Task GeoDist_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"distance_m":1234.5}}""");
        await using var db = await peer.ConnectAsync();
        var d = await db.CacheGeoDistanceAsync("s_namespace", "s_key", new byte[] { 97 }, new byte[] { 98 });
        Assert.Equal(1234.5, d);
        peer.AssertSent("""{"Cache":{"GeoDist":{"namespace":"s_namespace","key":"s_key","from":[97],"to":[98]}}}""");
    }

    [Fact]
    public async Task GeoSearch_by_radius_around_a_point_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"members":[{"member":[97],"distance_m":12.0,"lon":1.5,"lat":2.5}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGeoSearchAsync("s_namespace", "s_key", GeoCenter.Point(1.5, 2.5), GeoShape.Radius(500.0), limit: 10);
        peer.AssertSent("""{"Cache":{"GeoSearch":{"namespace":"s_namespace","key":"s_key","from":{"Point":{"lon":1.5,"lat":2.5}},"within":{"Radius":{"radius_m":500.0}},"farthest_first":false,"limit":10}}}""");
    }

    [Fact]
    public async Task GeoSearch_by_box_around_a_member_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":0,"members":[]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheGeoSearchAsync("s_namespace", "s_key", GeoCenter.Member(new byte[] { 97 }), GeoShape.Box(10.0, 20.0), farthestFirst: true);
        peer.AssertSent("""{"Cache":{"GeoSearch":{"namespace":"s_namespace","key":"s_key","from":{"Member":[97]},"within":{"Box":{"width_m":10.0,"height_m":20.0}},"farthest_first":true,"limit":null}}}""");
    }

    [Fact]
    public async Task XGroupCreate_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"created":true,"group":"g","last":"0-0"}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheStreamGroupCreateAsync("s_namespace", "s_key", "g");
        peer.AssertSent("""{"Cache":{"XGroupCreate":{"namespace":"s_namespace","key":"s_key","group":"g","start":"$"}}}""");
    }

    [Fact]
    public async Task XReadGroup_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"entries":[{"id":"1-0","fields":[[[102],[118]]]}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.CacheStreamReadGroupAsync("s_namespace", "s_key", "g", "c", count: 2);
        peer.AssertSent("""{"Cache":{"XReadGroup":{"namespace":"s_namespace","key":"s_key","group":"g","consumer":"c","count":2}}}""");
    }

    [Fact]
    public async Task XAck_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"acknowledged":2}}""");
        await using var db = await peer.ConnectAsync();
        var acked = await db.CacheStreamAckAsync("s_namespace", "s_key", "g", new[] { "1-0", "2-0" });
        Assert.Equal(2, acked);
        peer.AssertSent("""{"Cache":{"XAck":{"namespace":"s_namespace","key":"s_key","group":"g","ids":["1-0","2-0"]}}}""");
    }

    [Fact]
    public async Task XPending_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"group":"g","count":1,"pending":[{"id":"1-0","consumer":"c","deliveries":3}]}}""");
        await using var db = await peer.ConnectAsync();
        var pending = await db.CacheStreamPendingAsync("s_namespace", "s_key", "g");
        Assert.Single(pending.Pending);
        Assert.Equal(3, pending.Pending[0].Deliveries);
        peer.AssertSent("""{"Cache":{"XPending":{"namespace":"s_namespace","key":"s_key","group":"g"}}}""");
    }
}
