using System.Text.Json;
using System.Text.Json.Nodes;

namespace TriCoreDb;

// The vector family: collections of fixed-dimension embeddings with metadata,
// searched by similarity.

public sealed partial class TriCoreClient
{
    /// <summary>Create a vector collection.</summary>
    /// <param name="dimension">every vector in the collection must have exactly this length.</param>
    /// <param name="quantization">index-level compression. The durable vectors keep full
    /// <c>f32</c> precision either way, so this trades recall for memory, never data.</param>
    public Task<Response> VectorCreateCollectionAsync(
        string collection,
        int dimension,
        VectorMetric metric = VectorMetric.Cosine,
        VectorQuantization quantization = VectorQuantization.None,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        if (dimension <= 0)
            throw new ArgumentOutOfRangeException(nameof(dimension), "dimension must be positive");
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["dimension"] = dimension,
            ["metric"] = metric.Wire(),
            ["quantization"] = quantization.Wire(),
        };
        return RequestAsync(Wire.Op("Vector", "CreateCollection", body), database, cancellationToken);
    }

    /// <summary>Insert or replace one vector. An existing id is overwritten wholesale —
    /// metadata is replaced, not merged.</summary>
    public Task<Response> VectorUpsertAsync(
        string collection,
        string id,
        IReadOnlyList<float> vector,
        IReadOnlyDictionary<string, object?>? metadata = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        Wire.RequireNotNull(vector, nameof(vector));
        var arr = new JsonArray();
        foreach (var f in vector) arr.Add(f);
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["vector"] = arr,
            ["metadata"] = metadata is null ? new JsonObject() : Wire.ObjectNode(metadata),
        };
        return RequestAsync(Wire.Op("Vector", "Upsert", body), database, cancellationToken);
    }

    /// <summary>The stored vector, or null when no vector has that id.</summary>
    public async Task<VectorItem?> VectorGetAsync(
        string collection, string id, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["id"] = Wire.Require(id, nameof(id)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "Get", body), database, cancellationToken).ConfigureAwait(false);
        // A miss is a `Json(null)` payload, not an error: absence is a normal answer.
        var json = Wire.Json(resp);
        return json.ValueKind == JsonValueKind.Null ? null : VectorItem.Parse(json);
    }

    public Task<Response> VectorDeleteAsync(
        string collection, string id, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["id"] = Wire.Require(id, nameof(id)),
        };
        return RequestAsync(Wire.Op("Vector", "Delete", body), database, cancellationToken);
    }

    /// <summary>
    /// Nearest neighbours of <paramref name="vector"/>, best first.
    /// </summary>
    /// <param name="filter">exact-equality metadata predicates (top-level fields only —
    /// the server supports no ranges and no nesting here). Null for no filtering.</param>
    public async Task<IReadOnlyList<VectorMatch>> VectorSearchAsync(
        string collection,
        IReadOnlyList<float> vector,
        int topK,
        IReadOnlyDictionary<string, object?>? filter = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        Wire.RequireNotNull(vector, nameof(vector));
        if (topK <= 0) throw new ArgumentOutOfRangeException(nameof(topK), "topK must be positive");
        var arr = new JsonArray();
        foreach (var f in vector) arr.Add(f);
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["vector"] = arr,
            ["top_k"] = topK,
            ["filter"] = filter is null ? null : Wire.ObjectNode(filter),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "Search", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<VectorMatch>();
        foreach (var el in Wire.Items(Wire.Json(resp), "results")) list.Add(VectorMatch.Parse(el));
        return list;
    }

    public async Task<IReadOnlyList<string>> VectorListCollectionsAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Vector", "ListCollections"), database, cancellationToken).ConfigureAwait(false);
        return Wire.Strings(Wire.Json(resp), "collections");
    }

    /// <summary>Catalog metadata: dimension, metric, quantization and stored count.</summary>
    public async Task<VectorCollectionInfo> VectorDescribeCollectionAsync(
        string collection, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Vector", "DescribeCollection", new JsonObject { ["collection"] = Wire.Require(collection, nameof(collection)) }),
            database, cancellationToken).ConfigureAwait(false);
        return VectorCollectionInfo.Parse(Wire.Json(resp));
    }

    /// <summary>One page of a collection's vectors. The server clamps
    /// <paramref name="limit"/>; check <c>Truncated</c> rather than assuming the page ended
    /// the collection.</summary>
    public async Task<VectorPage> VectorListVectorsAsync(
        string collection,
        int? limit = null,
        int? offset = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["limit"] = limit,
            ["offset"] = offset,
        };
        var resp = await RequestAsync(Wire.Op("Vector", "ListVectors", body), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        var items = new List<VectorItem>();
        foreach (var el in Wire.Items(json, "vectors")) items.Add(VectorItem.Parse(el));
        return new VectorPage(
            Wire.Str(json, "collection"), items, Wire.BoolOr(json, "truncated", false), Wire.NumOr(json, "total", items.Count));
    }

    public Task<Response> VectorDropCollectionAsync(
        string collection, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(
            Wire.Op("Vector", "DropCollection", new JsonObject { ["collection"] = Wire.Require(collection, nameof(collection)) }),
            database, cancellationToken);

    // -- added for server 0.1.0-rc.3 ---------------------------------------------------
    //
    // An older server answers each of these with an error naming the unknown operation.

    /// <summary>Embed texts with the server's built-in embedder (deterministic feature hashing: lexical, no
    /// model) and return the vectors, one per text. Nothing is stored.</summary>
    public async Task<IReadOnlyList<float[]>> VectorEmbedAsync(
        IEnumerable<string> texts, int dimension,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["texts"] = Wire.StringArray(texts, nameof(texts)),
            ["dimension"] = dimension,
        };
        var resp = await RequestAsync(Wire.Op("Vector", "Embed", body), database, cancellationToken).ConfigureAwait(false);
        var vectors = new List<float[]>();
        foreach (var el in Wire.Items(Wire.Json(resp), "vectors")) vectors.Add(Wire.FloatsOf(el));
        return vectors;
    }

    /// <summary>Embed each text at the collection's dimension and upsert the vectors as one atomic batch.
    /// The text is kept in the metadata under text. Returns how many were written.</summary>
    public async Task<long> VectorUpsertTextAsync(
        string collection, IEnumerable<VectorText> items,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["items"] = Wire.Array(items, x => x.ToWire(), nameof(items)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "UpsertText", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "upserted");
    }

    /// <summary>Point an alias at a collection; an absent collection removes the alias. Every operation
    /// naming the alias acts on the collection it points at.</summary>
    public Task<Response> VectorSetAliasAsync(
        string alias, string? collection,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["alias"] = Wire.Require(alias, nameof(alias)),
            ["collection"] = collection,
        };
        return RequestAsync(Wire.Op("Vector", "SetAlias", body), database, cancellationToken);
    }

    /// <summary>Every alias and the collection it names.</summary>
    public async Task<IReadOnlyList<VectorAlias>> VectorListAliasesAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Vector", "ListAliases"), database, cancellationToken).ConfigureAwait(false);
        var list = new List<VectorAlias>();
        foreach (var el in Wire.Items(Wire.Json(resp), "aliases")) list.Add(VectorAlias.Parse(el));
        return list;
    }

    /// <summary>Declare a named vector on a collection: a second vector per item, with its own dimension and
    /// metric.</summary>
    public Task<Response> VectorAddNamedVectorAsync(
        string collection, string name, int dimension, VectorMetric metric,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["name"] = Wire.Require(name, nameof(name)),
            ["dimension"] = dimension,
            ["metric"] = metric.Wire(),
        };
        return RequestAsync(Wire.Op("Vector", "AddNamedVector", body), database, cancellationToken);
    }

    /// <summary>Write an item's vectors by name (default is the collection's own), each with the same
    /// metadata.</summary>
    public Task<Response> VectorUpsertNamedAsync(
        string collection, string id, IReadOnlyDictionary<string, IReadOnlyList<float>> vectors,
        IReadOnlyDictionary<string, object?>? metadata = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["vectors"] = Wire.VectorMap(vectors, nameof(vectors)),
        };
        if (metadata is not null) body["metadata"] = Wire.ObjectNode(metadata);
        return RequestAsync(Wire.Op("Vector", "UpsertNamed", body), database, cancellationToken);
    }

    /// <summary>Write many vectors in one request, as one atomic batch. Every item is validated before any
    /// is written, and a repeated id is refused. Returns how many were written.</summary>
    public async Task<long> VectorUpsertManyAsync(
        string collection, IEnumerable<VectorItem> items,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["items"] = Wire.Array(items, Wire.ItemInput, nameof(items)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "UpsertMany", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "upserted");
    }

    /// <summary>Delete many vectors by id, as one atomic batch. Returns how many of the ids were present.</summary>
    public async Task<long> VectorDeleteManyAsync(
        string collection, IEnumerable<string> ids,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["ids"] = Wire.StringArray(ids, nameof(ids)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "DeleteMany", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "deleted");
    }

    /// <summary>Run several query vectors against one collection in one request. Answers positionally: one
    /// result list per query, in the order asked, each what a single search with the same arguments
    /// returns.</summary>
    public async Task<IReadOnlyList<IReadOnlyList<VectorMatch>>> VectorSearchBatchAsync(
        string collection, IEnumerable<IReadOnlyList<float>> vectors, int topK,
        VectorSearchOptions? options = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["vectors"] = Wire.Array(vectors, v => Wire.FloatArray(v, nameof(vectors)), nameof(vectors)),
            ["top_k"] = topK,
        };
        options?.AddTo(body);
        var resp = await RequestAsync(Wire.Op("Vector", "SearchBatch", body), database, cancellationToken).ConfigureAwait(false);
        var batches = new List<IReadOnlyList<VectorMatch>>();
        foreach (var batch in Wire.Items(Wire.Json(resp), "results"))
        {
            if (batch.ValueKind != JsonValueKind.Array)
                throw new ProtocolException("expected each batch result to be an array of hits");
            var hits = new List<VectorMatch>(batch.GetArrayLength());
            foreach (var el in batch.EnumerateArray()) hits.Add(VectorMatch.Parse(el));
            batches.Add(hits);
        }
        return batches;
    }

    /// <summary>Delete every vector whose metadata matches the filter, as one atomic batch. A filter is
    /// required. Returns how many were deleted.</summary>
    public async Task<long> VectorDeleteByFilterAsync(
        string collection, IReadOnlyDictionary<string, object?> filter,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = Wire.ObjectNode(Wire.RequireNotNull(filter, nameof(filter))),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "DeleteByFilter", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "deleted");
    }

    /// <summary>Merge top-level metadata fields into every vector matching the filter, as one atomic batch;
    /// vectors are never touched. Returns how many were updated.</summary>
    public async Task<long> VectorUpdateByFilterAsync(
        string collection, IReadOnlyDictionary<string, object?> filter,
        IReadOnlyDictionary<string, object?> set,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = Wire.ObjectNode(Wire.RequireNotNull(filter, nameof(filter))),
            ["set"] = Wire.ObjectNode(Wire.RequireNotNull(set, nameof(set))),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "UpdateByFilter", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "updated");
    }

    /// <summary>How many vectors a collection holds or, with a filter, how many match it. An exact count,
    /// not an estimate.</summary>
    public async Task<long> VectorCountAsync(
        string collection, IReadOnlyDictionary<string, object?>? filter = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = filter is null ? null : Wire.ObjectNode(filter),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "Count", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "count");
    }

    /// <summary>The partitions of a collection: each distinct value of the metadata field (_namespace or
    /// _tenant) with its vector count.</summary>
    public async Task<VectorPartitions> VectorListPartitionsAsync(
        string collection, string field = "_namespace",
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["field"] = field,
        };
        var resp = await RequestAsync(Wire.Op("Vector", "ListPartitions", body), database, cancellationToken).ConfigureAwait(false);
        return VectorPartitions.Parse(Wire.Json(resp));
    }

    /// <summary>Rename a collection, moving its catalog record and every vector with it in one atomic batch.
    /// Refused when the new name already exists.</summary>
    public Task<Response> VectorRenameCollectionAsync(
        string collection, string to,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["to"] = Wire.Require(to, nameof(to)),
        };
        return RequestAsync(Wire.Op("Vector", "RenameCollection", body), database, cancellationToken);
    }

    /// <summary>Rebuild the collection's ANN index from its stored vectors and persist it, clearing every
    /// tombstone. Returned as the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> VectorRebuildIndexAsync(
        string collection,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "RebuildIndex", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>The shape of the collection's ANN index: layers, degrees, tombstones, reachability and
    /// memory. Returned as the server's own JSON object, whose fields depend on the kind of index.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> VectorIndexStatsAsync(
        string collection,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "IndexStats", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Measure the ANN index's recall: sampled stored vectors are each searched through the index
    /// and by an exact scan, and the overlap is reported. Returned as the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> VectorMeasureRecallAsync(
        string collection, int? sample = null, int? topK = null, int? efSearch = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["sample"] = sample,
            ["top_k"] = topK,
            ["ef_search"] = efSearch,
        };
        var resp = await RequestAsync(Wire.Op("Vector", "MeasureRecall", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Search with several query vectors and return one fused ranking.</summary>
    public async Task<IReadOnlyList<VectorMatch>> VectorSearchMultiAsync(
        string collection, IEnumerable<IReadOnlyList<float>> vectors, int topK,
        VectorFusion fusion = VectorFusion.Rrf, IReadOnlyDictionary<string, object?>? filter = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["vectors"] = Wire.Array(vectors, v => Wire.FloatArray(v, nameof(vectors)), nameof(vectors)),
            ["top_k"] = topK,
            ["fusion"] = fusion.Wire(),
            ["filter"] = filter is null ? null : Wire.ObjectNode(filter),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "SearchMulti", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<VectorMatch>();
        foreach (var el in Wire.Items(Wire.Json(resp), "results")) list.Add(VectorMatch.Parse(el));
        return list;
    }

    /// <summary>Change a collection's configuration; give at least one setting. normalize can only be set on
    /// an empty collection; m and efConstruction take effect at the next index build, which this
    /// forces. Returns the configuration now in force as the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> VectorSetCollectionConfigAsync(
        string collection, bool? normalize = null, int? m = null, int? efConstruction = null,
        bool? multiTenant = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["normalize"] = normalize,
            ["m"] = m,
            ["ef_construction"] = efConstruction,
            ["multi_tenant"] = multiTenant,
        };
        var resp = await RequestAsync(Wire.Op("Vector", "SetCollectionConfig", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Copy a collection, with its configuration and every vector, to a new name. Refused when the
    /// new name exists. Returns how many vectors were copied.</summary>
    public async Task<long> VectorCopyCollectionAsync(
        string collection, string to,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["to"] = Wire.Require(to, nameof(to)),
        };
        var resp = await RequestAsync(Wire.Op("Vector", "CopyCollection", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "copied");
    }

    /// <summary>Search with a query built from examples: the sum of the positive examples minus the sum of
    /// the negative ones. Examples named by id are left out of the results unless excludeExamples
    /// is false.</summary>
    public async Task<IReadOnlyList<VectorMatch>> VectorSearchByExamplesAsync(
        string collection, IEnumerable<VectorExample> positive, int topK,
        IEnumerable<VectorExample>? negative = null, bool excludeExamples = true,
        VectorSearchOptions? options = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["positive"] = Wire.Array(positive, x => x.ToWire(), nameof(positive)),
            ["negative"] = Wire.Array(negative, x => x.ToWire(), nameof(negative)),
            ["top_k"] = topK,
            ["exclude_examples"] = excludeExamples,
        };
        options?.AddTo(body);
        var resp = await RequestAsync(Wire.Op("Vector", "SearchByExamples", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<VectorMatch>();
        foreach (var el in Wire.Items(Wire.Json(resp), "results")) list.Add(VectorMatch.Parse(el));
        return list;
    }
}
