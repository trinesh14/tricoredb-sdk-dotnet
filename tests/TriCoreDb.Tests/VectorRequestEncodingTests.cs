using TriCoreDb.Tests.Support;

namespace TriCoreDb.Tests;

/// <summary>
/// The request each vector method added for server 0.1.0-rc.3 puts on the wire, field for field.
/// The peer answers with a payload captured from a real server, so the same call also
/// proves the method can read what the server sends back.
/// </summary>
public class VectorRequestEncodingTests
{
    [Fact]
    public async Task Embed_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"dimension":4,"embedder":"hash-v1","sparse":[{"indices":[822003],"values":[1.0]}],"vectors":[[0.5,0.5,0.0,-0.5]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorEmbedAsync(new[] { "a", "b" }, 4);
        peer.AssertSent("""{"Vector":{"Embed":{"texts":["a","b"],"dimension":4}}}""");
    }

    [Fact]
    public async Task UpsertText_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"embedder":"hash-v1","upserted":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorUpsertTextAsync("s_collection", new[] { new VectorText("a", "hello", new Dictionary<string, object?> { ["k"] = "v" }) });
        peer.AssertSent("""{"Vector":{"UpsertText":{"collection":"s_collection","items":[{"id":"a","text":"hello","metadata":{"k":"v"}}]}}}""");
    }

    [Fact]
    public async Task SetAlias_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"alias":"a","collection":"c"}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSetAliasAsync("s_alias", "s_collection");
        peer.AssertSent("""{"Vector":{"SetAlias":{"alias":"s_alias","collection":"s_collection"}}}""");
    }

    [Fact]
    public async Task ListAliases_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"aliases":[{"alias":"a","collection":"c"}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorListAliasesAsync();
        peer.AssertSent("""{"Vector":"ListAliases"}""");
    }

    [Fact]
    public async Task AddNamedVector_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","dimension":2,"name":"title"}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorAddNamedVectorAsync("s_collection", "s_name", 3, VectorMetric.Dot);
        peer.AssertSent("""{"Vector":{"AddNamedVector":{"collection":"s_collection","name":"s_name","dimension":3,"metric":"dot"}}}""");
    }

    [Fact]
    public async Task UpsertNamed_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"id":"n1","vectors":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorUpsertNamedAsync("s_collection", "s_id", new Dictionary<string, IReadOnlyList<float>> { ["default"] = new[] { 0.5f, 0.25f } }, metadata: new Dictionary<string, object?> { ["k"] = "v" });
        peer.AssertSent("""{"Vector":{"UpsertNamed":{"collection":"s_collection","id":"s_id","vectors":{"default":[0.5,0.25]},"metadata":{"k":"v"}}}}""");
    }

    [Fact]
    public async Task UpsertNamed_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"id":"n1","vectors":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorUpsertNamedAsync("s_collection", "s_id", new Dictionary<string, IReadOnlyList<float>> { ["default"] = new[] { 0.5f, 0.25f } });
        peer.AssertSent("""{"Vector":{"UpsertNamed":{"collection":"s_collection","id":"s_id","vectors":{"default":[0.5,0.25]}}}}""");
    }

    [Fact]
    public async Task UpsertMany_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"upserted":4}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorUpsertManyAsync("s_collection", new[] { new VectorItem("a", new[] { 0.5f, 0.25f }, new Dictionary<string, object?> { ["k"] = "v" }) });
        peer.AssertSent("""{"Vector":{"UpsertMany":{"collection":"s_collection","items":[{"id":"a","vector":[0.5,0.25],"metadata":{"k":"v"}}]}}}""");
    }

    [Fact]
    public async Task DeleteMany_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"deleted":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorDeleteManyAsync("s_collection", new[] { "a", "b" });
        peer.AssertSent("""{"Vector":{"DeleteMany":{"collection":"s_collection","ids":["a","b"]}}}""");
    }

    [Fact]
    public async Task SearchBatch_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"results":[[{"id":"a","metadata":{"tier":"gold"},"score":1.0}],[{"id":"b","score":0.25}]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchBatchAsync("s_collection", new[] { new[] { 0.5f, 0.25f }, new[] { 0.75f, 0.5f } }, 3, options: new VectorSearchOptions { Filter = new Dictionary<string, object?> { ["k"] = "v" }, MinScore = 0.25, IncludeVectors = true, Offset = 3, IncludeMetadata = false, MaxDistance = 1.5, EfSearch = 50, Exact = true, Using = "title", Tenant = "t1", Namespace = "n1" });
        peer.AssertSent("""{"Vector":{"SearchBatch":{"collection":"s_collection","vectors":[[0.5,0.25],[0.75,0.5]],"top_k":3,"filter":{"k":"v"},"min_score":0.25,"include_vectors":true,"offset":3,"include_metadata":false,"max_distance":1.5,"ef_search":50,"exact":true,"using":"title","tenant":"t1","namespace":"n1"}}}""");
    }

    [Fact]
    public async Task SearchBatch_sends_the_newest_options()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"results":[[]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchBatchAsync("s_collection", new[] { new[] { 0.5f, 0.25f } }, 3, options: new VectorSearchOptions { ScoreMetric = VectorMetric.Linf, FilterStrategy = VectorFilterStrategy.Exact, HybridAlpha = 0.25, Explain = true, ScoreExpr = "score * 2" });
        peer.AssertSent("""{"Vector":{"SearchBatch":{"collection":"s_collection","vectors":[[0.5,0.25]],"top_k":3,"score_metric":"linf","filter_strategy":"exact","hybrid_alpha":0.25,"explain":true,"score_expr":"score * 2"}}}""");
    }

    [Fact]
    public async Task CreateCollection_sends_l1_and_binary_and_describe_reads_them_back()
    {
        await using (var peer = RecordingPeer.Answering("""{"Json":{"created":true}}"""))
        {
            await using var db = await peer.ConnectAsync();
            await db.VectorCreateCollectionAsync("s_collection", 4, VectorMetric.L1, VectorQuantization.Binary);
            peer.AssertSent("""{"Vector":{"CreateCollection":{"collection":"s_collection","dimension":4,"metric":"l1","quantization":"binary"}}}""");
        }
        await using (var peer = RecordingPeer.Answering("""{"Json":{"collection":"s_collection","dimension":4,"metric":"linf","quantization":"binary","count":0}}"""))
        {
            await using var db = await peer.ConnectAsync();
            var info = await db.VectorDescribeCollectionAsync("s_collection");
            Assert.Equal(VectorMetric.Linf, info.Metric);
            Assert.Equal(VectorQuantization.Binary, info.Quantization);
        }
    }

    [Fact]
    public async Task SearchBatch_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"results":[[{"id":"a","metadata":{"tier":"gold"},"score":1.0}],[{"id":"b","score":0.25}]]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchBatchAsync("s_collection", new[] { new[] { 0.5f, 0.25f }, new[] { 0.75f, 0.5f } }, 3);
        peer.AssertSent("""{"Vector":{"SearchBatch":{"collection":"s_collection","vectors":[[0.5,0.25],[0.75,0.5]],"top_k":3}}}""");
    }

    [Fact]
    public async Task DeleteByFilter_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"deleted":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorDeleteByFilterAsync("s_collection", new Dictionary<string, object?> { ["k"] = "v" });
        peer.AssertSent("""{"Vector":{"DeleteByFilter":{"collection":"s_collection","filter":{"k":"v"}}}}""");
    }

    [Fact]
    public async Task UpdateByFilter_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"updated":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorUpdateByFilterAsync("s_collection", new Dictionary<string, object?> { ["k"] = "v" }, new Dictionary<string, object?> { ["seen"] = true });
        peer.AssertSent("""{"Vector":{"UpdateByFilter":{"collection":"s_collection","filter":{"k":"v"},"set":{"seen":true}}}}""");
    }

    [Fact]
    public async Task Count_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":4,"filtered":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorCountAsync("s_collection", filter: new Dictionary<string, object?> { ["k"] = "v" });
        peer.AssertSent("""{"Vector":{"Count":{"collection":"s_collection","filter":{"k":"v"}}}}""");
    }

    [Fact]
    public async Task Count_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":4,"filtered":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorCountAsync("s_collection");
        peer.AssertSent("""{"Vector":{"Count":{"collection":"s_collection","filter":null}}}""");
    }

    [Fact]
    public async Task ListPartitions_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"field":"_namespace","partitions":[{"count":1,"name":"p1"}],"unpartitioned":3}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorListPartitionsAsync("s_collection", field: "_tenant");
        peer.AssertSent("""{"Vector":{"ListPartitions":{"collection":"s_collection","field":"_tenant"}}}""");
    }

    [Fact]
    public async Task ListPartitions_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"field":"_namespace","partitions":[{"count":1,"name":"p1"}],"unpartitioned":3}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorListPartitionsAsync("s_collection");
        peer.AssertSent("""{"Vector":{"ListPartitions":{"collection":"s_collection","field":"_namespace"}}}""");
    }

    [Fact]
    public async Task RenameCollection_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"from":"a","moved":1,"renamed":true,"to":"b"}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorRenameCollectionAsync("s_collection", "s_to");
        peer.AssertSent("""{"Vector":{"RenameCollection":{"collection":"s_collection","to":"s_to"}}}""");
    }

    [Fact]
    public async Task RebuildIndex_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"build_ms":9,"persisted":true,"rebuilt":true,"tombstones_cleared":0,"vectors":4}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorRebuildIndexAsync("s_collection");
        peer.AssertSent("""{"Vector":{"RebuildIndex":{"collection":"s_collection"}}}""");
    }

    [Fact]
    public async Task IndexStats_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","flat_scan_threshold":256,"index":"flat","stored":4}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorIndexStatsAsync("s_collection");
        peer.AssertSent("""{"Vector":{"IndexStats":{"collection":"s_collection"}}}""");
    }

    [Fact]
    public async Task MeasureRecall_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","index":"flat","measured":false,"reason":"small","recall":1.0}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorMeasureRecallAsync("s_collection", sample: 3, topK: 3, efSearch: 3);
        peer.AssertSent("""{"Vector":{"MeasureRecall":{"collection":"s_collection","sample":3,"top_k":3,"ef_search":3}}}""");
    }

    [Fact]
    public async Task MeasureRecall_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","index":"flat","measured":false,"reason":"small","recall":1.0}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorMeasureRecallAsync("s_collection");
        peer.AssertSent("""{"Vector":{"MeasureRecall":{"collection":"s_collection","sample":null,"top_k":null,"ef_search":null}}}""");
    }

    [Fact]
    public async Task SearchMulti_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"depth":12,"fusion":"rrf","queries":2,"results":[{"id":"a","matched":2,"metadata":{"tier":"gold"},"score":0.5}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchMultiAsync("s_collection", new[] { new[] { 0.5f, 0.25f }, new[] { 0.75f, 0.5f } }, 3, fusion: VectorFusion.Max, filter: new Dictionary<string, object?> { ["k"] = "v" });
        peer.AssertSent("""{"Vector":{"SearchMulti":{"collection":"s_collection","vectors":[[0.5,0.25],[0.75,0.5]],"top_k":3,"fusion":"max","filter":{"k":"v"}}}}""");
    }

    [Fact]
    public async Task SearchMulti_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"depth":12,"fusion":"rrf","queries":2,"results":[{"id":"a","matched":2,"metadata":{"tier":"gold"},"score":0.5}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchMultiAsync("s_collection", new[] { new[] { 0.5f, 0.25f }, new[] { 0.75f, 0.5f } }, 3);
        peer.AssertSent("""{"Vector":{"SearchMulti":{"collection":"s_collection","vectors":[[0.5,0.25],[0.75,0.5]],"top_k":3,"fusion":"rrf","filter":null}}}""");
    }

    [Fact]
    public async Task SetCollectionConfig_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","ef_construction":100,"m":8,"multi_tenant":false,"named":[],"normalize":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSetCollectionConfigAsync("s_collection", normalize: true, m: 3, efConstruction: 3, multiTenant: true);
        peer.AssertSent("""{"Vector":{"SetCollectionConfig":{"collection":"s_collection","normalize":true,"m":3,"ef_construction":3,"multi_tenant":true}}}""");
    }

    [Fact]
    public async Task SetCollectionConfig_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","ef_construction":100,"m":8,"multi_tenant":false,"named":[],"normalize":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSetCollectionConfigAsync("s_collection");
        peer.AssertSent("""{"Vector":{"SetCollectionConfig":{"collection":"s_collection","normalize":null,"m":null,"ef_construction":null,"multi_tenant":null}}}""");
    }

    [Fact]
    public async Task CopyCollection_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"copied":1,"to":"b"}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorCopyCollectionAsync("s_collection", "s_to");
        peer.AssertSent("""{"Vector":{"CopyCollection":{"collection":"s_collection","to":"s_to"}}}""");
    }

    [Fact]
    public async Task SearchByExamples_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"examples":{"negative":1,"positive":2},"index":"flat","results":[{"id":"d","metadata":{"tier":"gold"},"score":0.5}],"top_k":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchByExamplesAsync("s_collection", new[] { VectorExample.Id("a"), VectorExample.Vector(new[] { 0.5f, 0.25f }) }, 3, negative: new[] { VectorExample.Id("a"), VectorExample.Vector(new[] { 0.5f, 0.25f }) }, excludeExamples: false, options: new VectorSearchOptions { Filter = new Dictionary<string, object?> { ["k"] = "v" }, MinScore = 0.25, IncludeVectors = true, Offset = 3, IncludeMetadata = false, MaxDistance = 1.5, EfSearch = 50, Exact = true, Using = "title", Tenant = "t1", Namespace = "n1" });
        peer.AssertSent("""{"Vector":{"SearchByExamples":{"collection":"s_collection","positive":["a",[0.5,0.25]],"negative":["a",[0.5,0.25]],"top_k":3,"exclude_examples":false,"filter":{"k":"v"},"min_score":0.25,"include_vectors":true,"offset":3,"include_metadata":false,"max_distance":1.5,"ef_search":50,"exact":true,"using":"title","tenant":"t1","namespace":"n1"}}}""");
    }

    [Fact]
    public async Task SearchByExamples_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"examples":{"negative":1,"positive":2},"index":"flat","results":[{"id":"d","metadata":{"tier":"gold"},"score":0.5}],"top_k":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.VectorSearchByExamplesAsync("s_collection", new[] { VectorExample.Id("a"), VectorExample.Vector(new[] { 0.5f, 0.25f }) }, 3);
        peer.AssertSent("""{"Vector":{"SearchByExamples":{"collection":"s_collection","positive":["a",[0.5,0.25]],"negative":[],"top_k":3,"exclude_examples":true}}}""");
    }
}
