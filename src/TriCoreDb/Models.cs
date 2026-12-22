using System.Text.Json;

namespace TriCoreDb;

// Typed results for the document, vector and graph families. Records rather than
// loose dictionaries: a misspelled key should not compile, and the wire's snake_case
// stops at this boundary so nothing downstream has to know it.

// -- document ------------------------------------------------------------------------------

/// <summary>How many documents a bulk update matched, and how many it actually changed.
/// They differ when an update sets a field to the value it already held.</summary>
public readonly record struct UpdateManyResult(long Matched, long Modified)
{
    internal static UpdateManyResult Parse(JsonElement e) =>
        new(Wire.Num(e, "matched"), Wire.Num(e, "modified"));
}

/// <summary>A secondary index on one top-level document field.</summary>
public sealed record DocumentIndex(string IndexName, string Field, bool Unique)
{
    internal static DocumentIndex Parse(JsonElement e) =>
        new(Wire.Str(e, "index_name"), Wire.Str(e, "field"), Wire.Bool(e, "unique"));
}

/// <summary>Approximate statistics collected by <c>Analyze</c>, used by the optimizer.</summary>
public sealed record DocumentStats(string Collection, long DocumentCount, long IndexedFields)
{
    internal static DocumentStats Parse(JsonElement e) =>
        new(Wire.Str(e, "analyzed"), Wire.Num(e, "document_count"), Wire.Num(e, "indexed_fields"));
}

// -- vector --------------------------------------------------------------------------------

/// <summary>Distance/similarity metric for a vector collection.</summary>
public enum VectorMetric
{
    /// <summary>Cosine similarity (higher = closer).</summary>
    Cosine,
    /// <summary>Dot product (higher = closer).</summary>
    Dot,
    /// <summary>Squared Euclidean distance. The server negates it so higher is always closer.</summary>
    L2,
    /// <summary>Manhattan distance, the sum of absolute differences; negated, as L2 is.</summary>
    L1,
    /// <summary>Chebyshev distance, the largest absolute difference; negated, as L2 is.</summary>
    Linf,
}

/// <summary>How a collection's ANN index stores vectors in memory. Index-level only:
/// the durable records always keep full <c>f32</c> precision, so <c>Get</c> and
/// <c>ListVectors</c> return identical bytes either way.</summary>
public enum VectorQuantization
{
    /// <summary>Full <c>f32</c> vectors in the graph. The default.</summary>
    None,
    /// <summary>Per-vector int8 quantization, with an exact re-rank against the stored vectors.</summary>
    Int8,
    /// <summary>One sign bit per coordinate plus a per-vector magnitude, about 32x smaller
    /// than <c>f32</c>, with a wider exact re-rank than int8 gets.</summary>
    Binary,
}

/// <summary>How a filtered vector search combines the filter with the index.</summary>
public enum VectorFilterStrategy
{
    /// <summary>The server chooses. Its default.</summary>
    Auto,
    /// <summary>Walk the index and test each candidate against the filter.</summary>
    Graph,
    /// <summary>Score exactly the vectors the filter admits.</summary>
    Exact,
}

internal static class EnumWire
{
    internal static string Wire(this CacheSetCondition v) => v switch
    {
        CacheSetCondition.Always => "Always",
        CacheSetCondition.IfAbsent => "IfAbsent",
        CacheSetCondition.IfPresent => "IfPresent",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this CacheBitOp v) => v switch
    {
        CacheBitOp.And => "And",
        CacheBitOp.Or => "Or",
        CacheBitOp.Xor => "Xor",
        CacheBitOp.Not => "Not",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this CacheListEnd v) => v switch
    {
        CacheListEnd.Left => "Left",
        CacheListEnd.Right => "Right",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this ReturnDocument v) => v switch
    {
        ReturnDocument.None => "None",
        ReturnDocument.Before => "Before",
        ReturnDocument.After => "After",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this VectorFusion v) => v switch
    {
        VectorFusion.Rrf => "rrf",
        VectorFusion.Max => "max",
        VectorFusion.Mean => "mean",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this GraphComponentKind v) => v switch
    {
        GraphComponentKind.Weak => "weak",
        GraphComponentKind.Strong => "strong",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this GraphCentralityMeasure v) => v switch
    {
        GraphCentralityMeasure.Betweenness => "betweenness",
        GraphCentralityMeasure.Closeness => "closeness",
        GraphCentralityMeasure.Eigenvector => "eigenvector",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this GraphSimilarityMetric v) => v switch
    {
        GraphSimilarityMetric.Jaccard => "jaccard",
        GraphSimilarityMetric.Overlap => "overlap",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this GraphConstraintKind v) => v switch
    {
        GraphConstraintKind.Unique => "unique",
        GraphConstraintKind.Required => "required",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this GraphConstraintTarget v) => v switch
    {
        GraphConstraintTarget.Node => "node",
        GraphConstraintTarget.Edge => "edge",
        _ => throw new ArgumentOutOfRangeException(nameof(v)),
    };

    internal static string Wire(this VectorMetric m) => m switch
    {
        VectorMetric.Cosine => "cosine",
        VectorMetric.Dot => "dot",
        VectorMetric.L2 => "l2",
        VectorMetric.L1 => "l1",
        VectorMetric.Linf => "linf",
        _ => throw new ArgumentOutOfRangeException(nameof(m)),
    };

    // Parsed strictly. An unknown spelling means the server and this driver disagree
    // about the protocol, and defaulting would hide that behind plausible-looking data.
    internal static VectorMetric Metric(string s) => s switch
    {
        "cosine" => VectorMetric.Cosine,
        "dot" => VectorMetric.Dot,
        "l2" => VectorMetric.L2,
        "l1" => VectorMetric.L1,
        "linf" => VectorMetric.Linf,
        _ => throw new ProtocolException($"unknown vector metric `{s}`"),
    };

    internal static string Wire(this VectorQuantization q) => q switch
    {
        VectorQuantization.None => "none",
        VectorQuantization.Int8 => "int8",
        VectorQuantization.Binary => "binary",
        _ => throw new ArgumentOutOfRangeException(nameof(q)),
    };

    internal static string Wire(this VectorFilterStrategy f) => f switch
    {
        VectorFilterStrategy.Auto => "auto",
        VectorFilterStrategy.Graph => "graph",
        VectorFilterStrategy.Exact => "exact",
        _ => throw new ArgumentOutOfRangeException(nameof(f)),
    };

    internal static VectorQuantization Quantization(string s) => s switch
    {
        "none" => VectorQuantization.None,
        "int8" => VectorQuantization.Int8,
        "binary" => VectorQuantization.Binary,
        _ => throw new ProtocolException($"unknown vector quantization `{s}`"),
    };

    internal static string Wire(this GraphDirection d) => d switch
    {
        GraphDirection.Outgoing => "outgoing",
        GraphDirection.Incoming => "incoming",
        GraphDirection.Both => "both",
        _ => throw new ArgumentOutOfRangeException(nameof(d)),
    };

    internal static GraphDirection Direction(string s) => s switch
    {
        "outgoing" => GraphDirection.Outgoing,
        "incoming" => GraphDirection.Incoming,
        "both" => GraphDirection.Both,
        _ => throw new ProtocolException($"unknown graph direction `{s}`"),
    };
}

/// <summary>A stored vector with its metadata.</summary>
public sealed record VectorItem(string Id, float[] Vector, IReadOnlyDictionary<string, object?> Metadata)
{
    public int Dimension => Vector.Length;

    internal static VectorItem Parse(JsonElement e) =>
        new(Wire.Str(e, "id"), Wire.Floats(e, "vector"), Wire.Obj(e, "metadata"));

    public override string ToString() => $"VectorItem(id={Id}, dimension={Vector.Length})";
}

/// <summary>One search hit. <c>Score</c> is always "higher is closer", whatever the metric.</summary>
public sealed record VectorMatch(string Id, double Score, IReadOnlyDictionary<string, object?> Metadata)
{
    internal static VectorMatch Parse(JsonElement e) =>
        new(Wire.Str(e, "id"), Wire.Dbl(e, "score"), Wire.Obj(e, "metadata"));
}

/// <summary>A page of vectors. <c>Truncated</c> means the server capped the page —
/// ask again with a larger offset rather than assuming the collection ended.</summary>
public sealed record VectorPage(
    string Collection,
    IReadOnlyList<VectorItem> Vectors,
    bool Truncated,
    long Total);

/// <summary>Catalog metadata for one vector collection.</summary>
public sealed record VectorCollectionInfo(
    string Collection,
    int Dimension,
    VectorMetric Metric,
    long Count,
    VectorQuantization Quantization)
{
    internal static VectorCollectionInfo Parse(JsonElement e) =>
        new(Wire.Str(e, "collection"),
            (int)Wire.Num(e, "dimension"),
            EnumWire.Metric(Wire.Str(e, "metric")),
            Wire.Num(e, "count"),
            EnumWire.Quantization(Wire.OptStr(e, "quantization") ?? "none"));
}

// -- graph ---------------------------------------------------------------------------------

/// <summary>Direction to traverse edges from a node.</summary>
public enum GraphDirection
{
    /// <summary>Edges where the node is the <c>from</c> endpoint.</summary>
    Outgoing,
    /// <summary>Edges where the node is the <c>to</c> endpoint.</summary>
    Incoming,
    /// <summary>Both directions.</summary>
    Both,
}

public sealed record GraphNode(string Id, IReadOnlyList<string> Labels, IReadOnlyDictionary<string, object?> Properties)
{
    internal static GraphNode Parse(JsonElement e) =>
        new(Wire.Str(e, "id"), Wire.Strings(e, "labels"), Wire.Obj(e, "properties"));
}

public sealed record GraphEdge(
    string Id, string From, string To, string Label, IReadOnlyDictionary<string, object?> Properties)
{
    internal static GraphEdge Parse(JsonElement e) =>
        new(Wire.Str(e, "id"), Wire.Str(e, "from"), Wire.Str(e, "to"),
            Wire.Str(e, "label"), Wire.Obj(e, "properties"));
}

/// <summary>A node reachable in one hop, and the edge that reaches it.</summary>
public sealed record GraphNeighbor(string EdgeId, string NodeId, string Label, GraphDirection Direction)
{
    internal static GraphNeighbor Parse(JsonElement e) =>
        new(Wire.Str(e, "edge_id"), Wire.Str(e, "node_id"), Wire.Str(e, "label"),
            EnumWire.Direction(Wire.Str(e, "direction")));
}

/// <summary>
/// The result of a path search.
///
/// "No path within the depth bound" is <c>Found == false</c> on a successful call, not
/// an exception: a graph legitimately has unreachable pairs, and throwing would force
/// callers to use exceptions for control flow.
/// </summary>
public sealed record GraphPath(
    bool Found,
    string From,
    string To,
    GraphDirection Direction,
    long Hops,
    IReadOnlyList<string> NodePath,
    IReadOnlyList<string> EdgePath,
    double? TotalCost,
    string? Message)
{
    internal static GraphPath Parse(JsonElement e)
    {
        double? cost = null;
        if (e.TryGetProperty("total_cost", out var c) && c.ValueKind == JsonValueKind.Number)
            cost = c.GetDouble();
        var found = Wire.Bool(e, "found");
        return new GraphPath(
            found,
            Wire.Str(e, "from"),
            Wire.Str(e, "to"),
            EnumWire.Direction(Wire.Str(e, "direction")),
            Wire.NumOr(e, "hops", 0),
            found ? Wire.Strings(e, "node_path") : Array.Empty<string>(),
            found ? Wire.Strings(e, "edge_path") : Array.Empty<string>(),
            cost,
            Wire.OptStr(e, "message"));
    }
}

/// <summary>One node reached by a traversal, with the hop count that reached it.</summary>
public sealed record GraphTraversalNode(
    string Id, long Depth, IReadOnlyList<string> Labels, IReadOnlyDictionary<string, object?> Properties)
{
    internal static GraphTraversalNode Parse(JsonElement e) =>
        new(Wire.Str(e, "id"), Wire.Num(e, "depth"), Wire.Strings(e, "labels"), Wire.Obj(e, "properties"));
}

/// <summary>
/// A bounded BFS result.
/// </summary>
/// <param name="MaxDepth">the depth actually used — the server clamps the request,
/// so this can be lower than what was asked for.</param>
/// <param name="Limit">the limit actually used, likewise clamped.</param>
/// <param name="Truncated">the walk stopped at the limit or the visited-node cap,
/// so the node set is incomplete.</param>
public sealed record GraphTraversal(
    string Start,
    GraphDirection Direction,
    long MaxDepth,
    long Limit,
    bool Truncated,
    IReadOnlyList<GraphTraversalNode> Nodes);

/// <summary>One page of a node listing. <c>Total</c> counts the graph, not the page.</summary>
public sealed record GraphNodePage(string Graph, IReadOnlyList<GraphNode> Nodes, bool Truncated, long Total);

/// <summary>One page of an edge listing. <c>Total</c> counts the graph, not the page.</summary>
public sealed record GraphEdgePage(string Graph, IReadOnlyList<GraphEdge> Edges, bool Truncated, long Total);

/// <summary>
/// Rows from a read-only Cypher-subset query. Values are decoded JSON (string, long,
/// double, bool, list, dictionary or null) rather than stringified, so a query returning
/// a node's properties hands back a usable map instead of its <c>ToString</c>.
/// </summary>
public sealed record GraphQueryResult(
    string Graph, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows, bool Truncated)
{
    public int Count => Rows.Count;
}

// -- cache ---------------------------------------------------------------------------------

/// <summary>One entry from a stream, with the id the server assigned it.</summary>
public sealed record StreamEntry(string Id, IReadOnlyList<KeyValuePair<byte[], byte[]>> Fields)
{
    /// <summary>The fields decoded as UTF-8 text. Convenient when the stream carries text,
    /// and wrong when it carries binary — <see cref="Fields"/> stays authoritative.</summary>
    public Dictionary<string, string> AsText()
    {
        var map = new Dictionary<string, string>();
        foreach (var kv in Fields)
            map[System.Text.Encoding.UTF8.GetString(kv.Key)] = System.Text.Encoding.UTF8.GetString(kv.Value);
        return map;
    }
}

/// <summary>A live key in a namespace, with its remaining TTL if it has one.</summary>
public sealed record CacheKeyInfo(string Key, long? TtlMs);

// -- added for server 0.1.0-rc.3 ---------------------------------------------------------

/// <summary>When a conditional cache write is allowed to proceed.</summary>
public enum CacheSetCondition
{
    /// <summary>Write unconditionally.</summary>
    Always,
    /// <summary>Write only if the key is absent. An expired key counts as absent.</summary>
    IfAbsent,
    /// <summary>Write only if the key is already present and live.</summary>
    IfPresent,
}

/// <summary>The bitwise operation a cache BitOp applies across its sources.</summary>
public enum CacheBitOp
{
    /// <summary>Bitwise AND of every source.</summary>
    And,
    /// <summary>Bitwise OR of every source.</summary>
    Or,
    /// <summary>Bitwise XOR of every source.</summary>
    Xor,
    /// <summary>Bitwise NOT. Takes exactly one source.</summary>
    Not,
}

/// <summary>Which end of a list an element leaves or joins.</summary>
public enum CacheListEnd
{
    /// <summary>The head of the list.</summary>
    Left,
    /// <summary>The tail of the list.</summary>
    Right,
}

/// <summary>Whether a by-id document write hands back the document it touched, and which version of it.</summary>
public enum ReturnDocument
{
    /// <summary>Return no document. The default.</summary>
    None,
    /// <summary>The document as it was before the write. Absent when there was none.</summary>
    Before,
    /// <summary>The document as it is after the write.</summary>
    After,
}

/// <summary>How a multi-vector search combines its queries' rankings.</summary>
public enum VectorFusion
{
    /// <summary>Reciprocal rank fusion. The default.</summary>
    Rrf,
    /// <summary>The best score any query gave the vector.</summary>
    Max,
    /// <summary>The mean score over all queries.</summary>
    Mean,
}

/// <summary>Which connectivity connected components group nodes by.</summary>
public enum GraphComponentKind
{
    /// <summary>Connected ignoring edge direction. The default.</summary>
    Weak,
    /// <summary>Mutually reachable following edge direction.</summary>
    Strong,
}

/// <summary>Which centrality to compute.</summary>
public enum GraphCentralityMeasure
{
    /// <summary>The share of shortest paths between other nodes that pass through a node.</summary>
    Betweenness,
    /// <summary>How near a node is to the nodes it can reach.</summary>
    Closeness,
    /// <summary>A node is central when central nodes point at it.</summary>
    Eigenvector,
}

/// <summary>How node similarity scores two neighbour sets.</summary>
public enum GraphSimilarityMetric
{
    /// <summary>Shared neighbours over all neighbours of either node. The default.</summary>
    Jaccard,
    /// <summary>Shared neighbours over the smaller neighbour set.</summary>
    Overlap,
}

/// <summary>What a graph constraint enforces.</summary>
public enum GraphConstraintKind
{
    /// <summary>No two records share a value of the property.</summary>
    Unique,
    /// <summary>Every record has the property, and not as null.</summary>
    Required,
}

/// <summary>What a graph constraint's label names.</summary>
public enum GraphConstraintTarget
{
    /// <summary>Node labels. The default.</summary>
    Node,
    /// <summary>Relationship (edge) labels.</summary>
    Edge,
}

/// <summary>What a stale-while-revalidate cache read found.</summary>
/// <param name="State">fresh, stale, missing (a cached absence) or miss.</param>
/// <param name="Value">the value when it is valid UTF-8.</param>
/// <param name="ValueHex">the value in hexadecimal when it is not valid UTF-8.</param>
/// <param name="Refresh">this caller holds the refresh lease of a stale value.</param>
/// <param name="Lease">this caller should compute the missing value.</param>
/// <param name="RetryAfterMs">how long another caller's lease still has to run.</param>
public sealed record CacheFreshRead(
    string State,
    string? Value,
    string? ValueHex,
    bool Refresh,
    bool Lease,
    long? RetryAfterMs)
{
    internal static CacheFreshRead Parse(JsonElement e) =>
        new(Wire.Str(e, "state"),
            Wire.OptStr(e, "value"),
            Wire.OptStr(e, "valueHex"),
            Wire.BoolOr(e, "refresh", false),
            Wire.BoolOr(e, "lease", false),
            Wire.OptNum(e, "retryAfterMs"));
}

/// <summary>The outcome of warming a cache namespace.</summary>
/// <param name="Written">entries written.</param>
/// <param name="AlreadyCached">entries left alone because a live value was there.</param>
public sealed record CacheWarmResult(long Written, long AlreadyCached)
{
    internal static CacheWarmResult Parse(JsonElement e) =>
        new(Wire.Num(e, "written"),
            Wire.Num(e, "alreadyCached"));
}

/// <summary>The outcome of adding members to a sorted set.</summary>
/// <param name="Added">members that were not present.</param>
/// <param name="Updated">members whose score changed.</param>
public sealed record CacheZAddResult(long Added, long Updated)
{
    internal static CacheZAddResult Parse(JsonElement e) =>
        new(Wire.Num(e, "added"),
            Wire.Num(e, "updated"));
}

/// <summary>The outcome of trying to take a cache lock.</summary>
/// <param name="Acquired">whether the caller now holds the lock.</param>
/// <param name="Token">the fencing token, when acquired.</param>
/// <param name="Holder">the owner currently holding the lock.</param>
/// <param name="ExpiresAtMs">when the current lease ends, in Unix milliseconds.</param>
public sealed record CacheLock(bool Acquired, long? Token, string? Holder, long? ExpiresAtMs)
{
    internal static CacheLock Parse(JsonElement e) =>
        new(Wire.BoolOr(e, "acquired", false),
            Wire.OptNum(e, "token"),
            Wire.OptStr(e, "holder"),
            Wire.OptNum(e, "expiresAtMs"));
}

/// <summary>The outcome of renewing a cache lock lease.</summary>
/// <param name="Renewed">whether the lease was extended.</param>
/// <param name="Token">the fencing token, when renewed.</param>
/// <param name="ExpiresAtMs">when the lease now ends, in Unix milliseconds.</param>
public sealed record CacheLockRenewal(bool Renewed, long? Token, long? ExpiresAtMs)
{
    internal static CacheLockRenewal Parse(JsonElement e) =>
        new(Wire.BoolOr(e, "renewed", false),
            Wire.OptNum(e, "token"),
            Wire.OptNum(e, "expiresAtMs"));
}

/// <summary>The outcome of setting an absolute expiry.</summary>
/// <param name="Updated">the key exists and now carries the deadline.</param>
/// <param name="Deleted">the deadline had already passed, so the key was deleted.</param>
public sealed record CacheExpireAtResult(bool Updated, bool Deleted)
{
    internal static CacheExpireAtResult Parse(JsonElement e) =>
        new(Wire.BoolOr(e, "updated", false),
            Wire.BoolOr(e, "deleted", false));
}

/// <summary>The outcome of a compare-and-swap.</summary>
/// <param name="Swapped">whether the write happened.</param>
/// <param name="Current">on a mismatch, the value actually present when it is valid UTF-8.</param>
/// <param name="CurrentIsBinary">on a mismatch, the value present is not valid UTF-8 and must be
/// read back.</param>
public sealed record CacheSwapResult(bool Swapped, string? Current, bool CurrentIsBinary)
{
    internal static CacheSwapResult Parse(JsonElement e) =>
        new(Wire.BoolOr(e, "swapped", false),
            Wire.OptStr(e, "current"),
            Wire.BoolOr(e, "currentIsBinary", false));
}

/// <summary>The outcome of trimming a list.</summary>
/// <param name="Length">elements the list now holds.</param>
/// <param name="Removed">elements dropped.</param>
public sealed record CacheTrimResult(long Length, long Removed)
{
    internal static CacheTrimResult Parse(JsonElement e) =>
        new(Wire.Num(e, "length"),
            Wire.Num(e, "removed"));
}

/// <summary>A cache namespace's limit and what it holds now.</summary>
/// <param name="Namespace">the namespace.</param>
/// <param name="MaxKeys">the cap on live keys, when there is one.</param>
/// <param name="MaxBytes">the cap on value bytes, when there is one.</param>
/// <param name="Keys">live keys held now.</param>
/// <param name="Bytes">value bytes held now.</param>
public sealed record CacheNamespaceLimit(
    string Namespace,
    long? MaxKeys,
    long? MaxBytes,
    long Keys,
    long Bytes)
{
    internal static CacheNamespaceLimit Parse(JsonElement e) =>
        new(Wire.Str(e, "namespace"),
            Wire.OptNum(e, "max_keys"),
            Wire.OptNum(e, "max_bytes"),
            Wire.Num(e, "keys"),
            Wire.Num(e, "bytes"));
}

/// <summary>One published message.</summary>
/// <param name="Id">the message id, increasing.</param>
/// <param name="Channel">the channel it was published to.</param>
/// <param name="Message">the message text.</param>
/// <param name="AtMs">when it was published, in Unix milliseconds.</param>
public sealed record CacheMessage(long Id, string Channel, string Message, long AtMs)
{
    internal static CacheMessage Parse(JsonElement e) =>
        new(Wire.Num(e, "id"),
            Wire.Str(e, "channel"),
            Wire.Str(e, "message"),
            Wire.Num(e, "at_ms"));
}

/// <summary>The messages a poll found.</summary>
/// <param name="Messages">the messages, oldest first.</param>
/// <param name="Next">the id to pass as after on the next poll.</param>
public sealed record CachePollResult(IReadOnlyList<CacheMessage> Messages, long Next)
{
    internal static CachePollResult Parse(JsonElement e) =>
        new(Wire.Items(e, "messages").Select(CacheMessage.Parse).ToList(),
            Wire.Num(e, "next"));
}

/// <summary>The outcome of replacing a document.</summary>
/// <param name="Id">the document id.</param>
/// <param name="Replaced">whether the body was written.</param>
/// <param name="Inserted">whether an upsert created the document.</param>
/// <param name="Document">the document asked for with ReturnDocument, when there is one.</param>
public sealed record DocumentReplaceResult(
    string Id,
    bool Replaced,
    bool Inserted,
    IReadOnlyDictionary<string, object?>? Document)
{
    internal static DocumentReplaceResult Parse(JsonElement e) =>
        new(Wire.Str(e, "id"),
            Wire.BoolOr(e, "replaced", false),
            Wire.BoolOr(e, "inserted", false),
            Wire.OptObj(e, "document"));
}

/// <summary>The outcome of purging expired documents.</summary>
/// <param name="Purged">documents deleted.</param>
/// <param name="More">whether expired documents remain for another call.</param>
public sealed record DocumentPurgeResult(long Purged, bool More)
{
    internal static DocumentPurgeResult Parse(JsonElement e) =>
        new(Wire.Num(e, "purged"),
            Wire.BoolOr(e, "more", false));
}

/// <summary>The outcome of rebuilding a document index.</summary>
/// <param name="Rebuilt">the index name.</param>
/// <param name="Documents">documents read.</param>
/// <param name="Entries">index entries written.</param>
public sealed record DocumentIndexRebuild(string Rebuilt, long Documents, long Entries)
{
    internal static DocumentIndexRebuild Parse(JsonElement e) =>
        new(Wire.Str(e, "rebuilt"),
            Wire.Num(e, "documents"),
            Wire.Num(e, "entries"));
}

/// <summary>The outcome of a document bulk write.</summary>
/// <param name="Inserted">documents inserted.</param>
/// <param name="Updated">documents updated.</param>
/// <param name="Replaced">documents replaced.</param>
/// <param name="Deleted">documents deleted.</param>
/// <param name="Upserted">documents created by an upsert.</param>
/// <param name="InsertedIds">the ids of the inserted documents, in order.</param>
public sealed record BulkWriteResult(
    long Inserted,
    long Updated,
    long Replaced,
    long Deleted,
    long Upserted,
    IReadOnlyList<string> InsertedIds)
{
    internal static BulkWriteResult Parse(JsonElement e) =>
        new(Wire.Num(e, "inserted"),
            Wire.Num(e, "updated"),
            Wire.Num(e, "replaced"),
            Wire.Num(e, "deleted"),
            Wire.Num(e, "upserted"),
            Wire.Strings(e, "inserted_ids"));
}

/// <summary>A vector collection alias.</summary>
/// <param name="Alias">the alias.</param>
/// <param name="Collection">the collection it names.</param>
public sealed record VectorAlias(string Alias, string Collection)
{
    internal static VectorAlias Parse(JsonElement e) =>
        new(Wire.Str(e, "alias"),
            Wire.Str(e, "collection"));
}

/// <summary>One partition of a vector collection.</summary>
/// <param name="Name">the partition value.</param>
/// <param name="Count">vectors in it.</param>
public sealed record VectorPartition(string Name, long Count)
{
    internal static VectorPartition Parse(JsonElement e) =>
        new(Wire.Str(e, "name"),
            Wire.Num(e, "count"));
}

/// <summary>The partitions of a vector collection.</summary>
/// <param name="Field">the metadata field partitioned on.</param>
/// <param name="Partitions">each distinct value with its count.</param>
/// <param name="Unpartitioned">vectors that carry no value for the field.</param>
public sealed record VectorPartitions(
    string Field,
    IReadOnlyList<VectorPartition> Partitions,
    long Unpartitioned)
{
    internal static VectorPartitions Parse(JsonElement e) =>
        new(Wire.Str(e, "field"),
            Wire.Items(e, "partitions").Select(VectorPartition.Parse).ToList(),
            Wire.Num(e, "unpartitioned"));
}

/// <summary>How many records a graph batch wrote or copied.</summary>
/// <param name="Nodes">nodes.</param>
/// <param name="Edges">edges.</param>
public sealed record GraphBatchResult(long Nodes, long Edges)
{
    internal static GraphBatchResult Parse(JsonElement e) =>
        new(Wire.Num(e, "nodes"),
            Wire.Num(e, "edges"));
}

/// <summary>How many records a graph batch removed.</summary>
/// <param name="NodesRemoved">nodes removed.</param>
/// <param name="EdgesRemoved">edges removed, including detached ones.</param>
public sealed record GraphRemoveResult(long NodesRemoved, long EdgesRemoved)
{
    internal static GraphRemoveResult Parse(JsonElement e) =>
        new(Wire.Num(e, "nodes_removed"),
            Wire.Num(e, "edges_removed"));
}

/// <summary>One group of nodes: a connected component or a community.</summary>
/// <param name="Nodes">node ids in the group, possibly truncated.</param>
/// <param name="Size">how many nodes the group holds.</param>
/// <param name="Truncated">whether the node list was cut short.</param>
public sealed record GraphComponent(IReadOnlyList<string> Nodes, long Size, bool Truncated)
{
    internal static GraphComponent Parse(JsonElement e) =>
        new(Wire.Strings(e, "nodes"),
            Wire.Num(e, "size"),
            Wire.BoolOr(e, "truncated", false));
}

/// <summary>A graph's connected components.</summary>
/// <param name="Kind">weak or strong.</param>
/// <param name="Count">how many components the graph has.</param>
/// <param name="Largest">the size of the largest.</param>
/// <param name="Truncated">whether fewer components are listed than counted.</param>
/// <param name="Components">the components, largest first.</param>
public sealed record GraphComponents(
    string Kind,
    long Count,
    long Largest,
    bool Truncated,
    IReadOnlyList<GraphComponent> Components)
{
    internal static GraphComponents Parse(JsonElement e) =>
        new(Wire.Str(e, "kind"),
            Wire.Num(e, "count"),
            Wire.Num(e, "largest"),
            Wire.BoolOr(e, "truncated", false),
            Wire.Items(e, "components").Select(GraphComponent.Parse).ToList());
}

/// <summary>One cycle in a graph.</summary>
/// <param name="Nodes">node ids around the cycle.</param>
/// <param name="Edges">edge ids around the cycle.</param>
public sealed record GraphCyclePath(IReadOnlyList<string> Nodes, IReadOnlyList<string> Edges)
{
    internal static GraphCyclePath Parse(JsonElement e) =>
        new(Wire.Strings(e, "nodes"),
            Wire.Strings(e, "edges"));
}

/// <summary>Whether a graph contains a cycle.</summary>
/// <param name="HasCycle">whether there is one.</param>
/// <param name="Directed">whether edge direction was followed.</param>
/// <param name="Cycle">one cycle as evidence, when there is one.</param>
public sealed record GraphCycle(bool HasCycle, bool Directed, GraphCyclePath? Cycle)
{
    internal static GraphCycle Parse(JsonElement e) =>
        new(Wire.BoolOr(e, "hasCycle", false),
            Wire.BoolOr(e, "directed", false),
            Wire.OptElement(e, "cycle") is { } c ? GraphCyclePath.Parse(c) : null);
}

/// <summary>An induced subgraph.</summary>
/// <param name="Nodes">the nodes reached.</param>
/// <param name="Edges">every edge joining two of them.</param>
/// <param name="NodesTruncated">whether the node limit cut the walk short.</param>
/// <param name="EdgesTruncated">whether the edge list was cut short.</param>
public sealed record GraphSubgraph(
    IReadOnlyList<GraphNode> Nodes,
    IReadOnlyList<GraphEdge> Edges,
    bool NodesTruncated,
    bool EdgesTruncated)
{
    internal static GraphSubgraph Parse(JsonElement e) =>
        new(Wire.Items(e, "nodes").Select(GraphNode.Parse).ToList(),
            Wire.Items(e, "edges").Select(GraphEdge.Parse).ToList(),
            Wire.BoolOr(e, "nodes_truncated", false),
            Wire.BoolOr(e, "edges_truncated", false));
}

/// <summary>One path between two nodes.</summary>
/// <param name="Nodes">node ids along the path.</param>
/// <param name="Edges">edge ids along the path.</param>
/// <param name="Hops">number of edges.</param>
/// <param name="Cost">summed edge cost.</param>
public sealed record GraphRankedPath(
    IReadOnlyList<string> Nodes,
    IReadOnlyList<string> Edges,
    long Hops,
    double Cost)
{
    internal static GraphRankedPath Parse(JsonElement e) =>
        new(Wire.Strings(e, "nodes"),
            Wire.Strings(e, "edges"),
            Wire.Num(e, "hops"),
            Wire.Dbl(e, "cost"));
}

/// <summary>The simple paths between two nodes.</summary>
/// <param name="Paths">the paths found.</param>
/// <param name="Complete">whether the enumeration finished.</param>
/// <param name="StoppedBy">what stopped it early, when it did not finish.</param>
public sealed record GraphPaths(IReadOnlyList<GraphRankedPath> Paths, bool Complete, string? StoppedBy)
{
    internal static GraphPaths Parse(JsonElement e) =>
        new(Wire.Items(e, "paths").Select(GraphRankedPath.Parse).ToList(),
            Wire.BoolOr(e, "complete", false),
            Wire.OptStr(e, "stopped_by"));
}

/// <summary>A node with a score.</summary>
/// <param name="Id">the node id.</param>
/// <param name="Score">its score.</param>
public sealed record GraphScore(string Id, double Score)
{
    internal static GraphScore Parse(JsonElement e) =>
        new(Wire.Str(e, "id"),
            Wire.Dbl(e, "score"));
}

/// <summary>A graph's communities.</summary>
/// <param name="Modularity">the partition's modularity.</param>
/// <param name="Count">how many communities were found.</param>
/// <param name="Converged">whether the optimisation converged.</param>
/// <param name="Iterations">passes run.</param>
/// <param name="Communities">the communities, largest first.</param>
public sealed record GraphCommunities(
    double Modularity,
    long Count,
    bool Converged,
    long Iterations,
    IReadOnlyList<GraphComponent> Communities)
{
    internal static GraphCommunities Parse(JsonElement e) =>
        new(Wire.Dbl(e, "modularity"),
            Wire.Num(e, "count"),
            Wire.BoolOr(e, "converged", false),
            Wire.Num(e, "iterations"),
            Wire.Items(e, "communities").Select(GraphComponent.Parse).ToList());
}

/// <summary>One node's triangle count.</summary>
/// <param name="Id">the node id.</param>
/// <param name="Triangles">triangles through the node.</param>
/// <param name="Clustering">its local clustering coefficient.</param>
public sealed record GraphNodeTriangles(string Id, long Triangles, double Clustering)
{
    internal static GraphNodeTriangles Parse(JsonElement e) =>
        new(Wire.Str(e, "id"),
            Wire.Num(e, "triangles"),
            Wire.Dbl(e, "clustering"));
}

/// <summary>A graph's triangles and clustering.</summary>
/// <param name="Triangles">triangles in the graph.</param>
/// <param name="Transitivity">the global clustering coefficient.</param>
/// <param name="AverageClustering">the mean local clustering coefficient.</param>
/// <param name="Nodes">the listed nodes.</param>
public sealed record GraphTriangles(
    long Triangles,
    double Transitivity,
    double AverageClustering,
    IReadOnlyList<GraphNodeTriangles> Nodes)
{
    internal static GraphTriangles Parse(JsonElement e) =>
        new(Wire.Num(e, "triangles"),
            Wire.Dbl(e, "transitivity"),
            Wire.Dbl(e, "average_clustering"),
            Wire.Items(e, "nodes").Select(GraphNodeTriangles.Parse).ToList());
}

/// <summary>A graph node index.</summary>
/// <param name="Name">the index name.</param>
/// <param name="Label">the label it is limited to, when there is one.</param>
/// <param name="Properties">the indexed properties.</param>
public sealed record GraphIndex(string Name, string? Label, IReadOnlyList<string> Properties)
{
    internal static GraphIndex Parse(JsonElement e) =>
        new(Wire.Str(e, "name"),
            Wire.OptStr(e, "label"),
            Wire.Strings(e, "properties"));
}

/// <summary>A graph constraint.</summary>
/// <param name="Name">the constraint name.</param>
/// <param name="Label">the label it applies to.</param>
/// <param name="Property">the constrained property.</param>
/// <param name="Kind">unique or required.</param>
/// <param name="Target">node or edge.</param>
public sealed record GraphConstraint(string Name, string Label, string Property, string Kind, string Target)
{
    internal static GraphConstraint Parse(JsonElement e) =>
        new(Wire.Str(e, "name"),
            Wire.Str(e, "label"),
            Wire.Str(e, "property"),
            Wire.Str(e, "kind"),
            Wire.Str(e, "target"));
}

/// <summary>A graph's indexes and constraints.</summary>
/// <param name="Indexes">the indexes.</param>
/// <param name="Constraints">the constraints.</param>
public sealed record GraphSchemaObjects(
    IReadOnlyList<GraphIndex> Indexes,
    IReadOnlyList<GraphConstraint> Constraints)
{
    internal static GraphSchemaObjects Parse(JsonElement e) =>
        new(Wire.Items(e, "indexes").Select(GraphIndex.Parse).ToList(),
            Wire.Items(e, "constraints").Select(GraphConstraint.Parse).ToList());
}

/// <summary>The nodes a property lookup found.</summary>
/// <param name="Nodes">the matching nodes, in id order.</param>
/// <param name="Plan">how the request was answered: an index, the label index, or a scan.</param>
/// <param name="Truncated">whether the limit cut the result short.</param>
public sealed record GraphFindResult(IReadOnlyList<GraphNode> Nodes, string Plan, bool Truncated)
{
    internal static GraphFindResult Parse(JsonElement e) =>
        new(Wire.Items(e, "nodes").Select(GraphNode.Parse).ToList(),
            Wire.Str(e, "plan"),
            Wire.BoolOr(e, "truncated", false));
}

// -- cache geospatial and stream consumer groups (added in 1.0) ----------------------------

/// <summary>A member placed on the globe for <c>CacheGeoAddAsync</c>.</summary>
/// <param name="Member">the member's bytes.</param>
/// <param name="Longitude">longitude in degrees, -180..180.</param>
/// <param name="Latitude">latitude in degrees, -85.05112878..85.05112878 (Web Mercator bounds).</param>
public readonly record struct GeoMember(byte[] Member, double Longitude, double Latitude);

/// <summary>How many geo members <c>CacheGeoAddAsync</c> added and re-placed.</summary>
/// <param name="Added">members that were not in the set before.</param>
/// <param name="Updated">members already there whose position changed.</param>
public readonly record struct GeoAddResult(long Added, long Updated)
{
    internal static GeoAddResult Parse(JsonElement e) =>
        new(Wire.Num(e, "added"), Wire.Num(e, "updated"));
}

/// <summary>Where a member sits, as <c>CacheGeoPositionsAsync</c> reports it.</summary>
public readonly record struct GeoPosition(double Longitude, double Latitude);

/// <summary>One hit from <c>CacheGeoSearchAsync</c>, with its distance from the centre in
/// metres.</summary>
public readonly record struct GeoHit(byte[] Member, double DistanceMetres, double Longitude, double Latitude);

/// <summary>What <c>CacheStreamGroupCreateAsync</c> reports.</summary>
/// <param name="Created">whether the group was newly created.</param>
/// <param name="Group">the group's name.</param>
/// <param name="Last">the last-delivered id the group begins from.</param>
public sealed record StreamGroupCreated(bool Created, string Group, string Last)
{
    internal static StreamGroupCreated Parse(JsonElement e) =>
        new(Wire.BoolOr(e, "created", false), Wire.Str(e, "group"), Wire.Str(e, "last"));
}

/// <summary>One entry delivered to a group but not yet acknowledged.</summary>
/// <param name="Id">the entry's <c>&lt;ms&gt;-&lt;seq&gt;</c> id.</param>
/// <param name="Consumer">the consumer currently holding it.</param>
/// <param name="Deliveries">how many times it has been delivered.</param>
public sealed record PendingEntry(string Id, string Consumer, long Deliveries)
{
    internal static PendingEntry Parse(JsonElement e) =>
        new(Wire.Str(e, "id"), Wire.Str(e, "consumer"), Wire.Num(e, "deliveries"));
}

/// <summary>The pending set of a consumer group.</summary>
/// <param name="Group">the group's name.</param>
/// <param name="Pending">the entries delivered but not yet acknowledged.</param>
/// <param name="Count">how many entries are pending.</param>
public sealed record StreamPending(string Group, IReadOnlyList<PendingEntry> Pending, long Count)
{
    internal static StreamPending Parse(JsonElement e) =>
        new(Wire.Str(e, "group"),
            Wire.Items(e, "pending").Select(PendingEntry.Parse).ToList(),
            Wire.Num(e, "count"));
}

/// <summary>The centre of a <c>CacheGeoSearchAsync</c>: an existing member, or a point.</summary>
public sealed class GeoCenter
{
    private readonly System.Text.Json.Nodes.JsonNode _wire;

    private GeoCenter(System.Text.Json.Nodes.JsonNode wire) => _wire = wire;

    /// <summary>Search around an existing member of the set.</summary>
    public static GeoCenter Member(byte[] member) =>
        new(new System.Text.Json.Nodes.JsonObject
        {
            ["Member"] = Wire.ByteArray(Wire.RequireNotNull(member, nameof(member))),
        });

    /// <summary>Search around an explicit point.</summary>
    public static GeoCenter Point(double longitude, double latitude) =>
        new(new System.Text.Json.Nodes.JsonObject
        {
            ["Point"] = new System.Text.Json.Nodes.JsonObject { ["lon"] = longitude, ["lat"] = latitude },
        });

    internal System.Text.Json.Nodes.JsonNode ToWire() => _wire.DeepClone();
}

/// <summary>The area a <c>CacheGeoSearchAsync</c> covers: a circle, or an axis-aligned box.</summary>
public sealed class GeoShape
{
    private readonly System.Text.Json.Nodes.JsonNode _wire;

    private GeoShape(System.Text.Json.Nodes.JsonNode wire) => _wire = wire;

    /// <summary>A circle of <paramref name="radiusMetres"/> metres.</summary>
    public static GeoShape Radius(double radiusMetres) =>
        new(new System.Text.Json.Nodes.JsonObject
        {
            ["Radius"] = new System.Text.Json.Nodes.JsonObject { ["radius_m"] = radiusMetres },
        });

    /// <summary>An axis-aligned box centred on the search point.</summary>
    public static GeoShape Box(double widthMetres, double heightMetres) =>
        new(new System.Text.Json.Nodes.JsonObject
        {
            ["Box"] = new System.Text.Json.Nodes.JsonObject { ["width_m"] = widthMetres, ["height_m"] = heightMetres },
        });

    internal System.Text.Json.Nodes.JsonNode ToWire() => _wire.DeepClone();
}

/// <summary>Options for <c>QueryCachedAsync</c> and <c>QueryCacheInvalidateAsync</c>.</summary>
public sealed class QueryCacheOptions
{
    /// <summary>The cache namespace entries are stored under.</summary>
    public string Namespace { get; init; } = "query_cache";

    /// <summary>Overrides the computed cache key. Null derives a length-framed SHA-256 of the
    /// SQL, bound parameters and <see cref="Scope"/>.</summary>
    public string? Key { get; init; }

    /// <summary>Binds an entry to an identity or tenant so a result cached for one is never
    /// served to another.</summary>
    public string Scope { get; init; } = "";

    /// <summary>Recompute and overwrite, ignoring any cached value.</summary>
    public bool Force { get; init; }

    /// <summary>Switch to stale-while-revalidate with lease-based stampede protection: only
    /// the caller the server hands the lease recomputes a missing or stale value.</summary>
    public bool Stampede { get; init; }

    /// <summary>With <see cref="Stampede"/>, the window a stored value is served without a
    /// refresh, in milliseconds. Null means the TTL.</summary>
    public long? FreshMs { get; init; }

    /// <summary>With <see cref="Stampede"/>, identifies this caller for the lease. Null
    /// generates a random id.</summary>
    public string? Owner { get; init; }

    /// <summary>With <see cref="Stampede"/>, how long the compute lease is held, in
    /// milliseconds.</summary>
    public long LeaseMs { get; init; } = 5000;
}
