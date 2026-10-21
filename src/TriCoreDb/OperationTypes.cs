using System.Text.Json;
using System.Text.Json.Nodes;

namespace TriCoreDb;

// What the richer operations take as arguments, and the few results that need more
// than a field-by-field read. Each argument type knows its own wire form, so the
// snake_case and the externally tagged enums stop here.

// -- cache ---------------------------------------------------------------------------------

/// <summary>One key/value pair of <c>CacheMSetAsync</c> or <c>CacheWarmAsync</c>.</summary>
public sealed record CacheEntry(string Key, byte[] Value)
{
    /// <summary>An entry whose value is a string, encoded UTF-8.</summary>
    public static CacheEntry OfText(string key, string value) =>
        new(key, System.Text.Encoding.UTF8.GetBytes(Wire.RequireNotNull(value, nameof(value))));

    internal JsonNode ToWire() => new JsonObject
    {
        ["key"] = Wire.Require(Key, "key"),
        ["value"] = Wire.ByteArray(Wire.RequireNotNull(Value, "value")),
    };
}

/// <summary>One scored member of a sorted set, as <c>CacheZAddAsync</c> takes it.</summary>
public sealed record ScoredMember(double Score, byte[] Member)
{
    /// <summary>A member given as a string, encoded UTF-8.</summary>
    public static ScoredMember OfText(double score, string member) =>
        new(score, System.Text.Encoding.UTF8.GetBytes(Wire.RequireNotNull(member, nameof(member))));

    internal JsonNode ToWire() => new JsonObject
    {
        ["score"] = Score,
        ["member"] = Wire.ByteArray(Wire.RequireNotNull(Member, "member")),
    };
}

/// <summary>
/// One end of a score range. JSON has no infinity, so an open end is the largest finite
/// double: <see cref="Min"/> and <see cref="Max"/>.
/// </summary>
public readonly record struct ScoreBound(double Value, bool Exclusive = false)
{
    /// <summary>A bound that admits <paramref name="value"/> itself.</summary>
    public static ScoreBound Inclusive(double value) => new(value, false);

    /// <summary>A bound that stops short of <paramref name="value"/>.</summary>
    public static ScoreBound ExclusiveOf(double value) => new(value, true);

    /// <summary>Below every finite score.</summary>
    public static ScoreBound Min => new(-double.MaxValue, false);

    /// <summary>Above every finite score.</summary>
    public static ScoreBound Max => new(double.MaxValue, false);

    internal JsonNode ToWire() => new JsonObject { ["value"] = Value, ["exclusive"] = Exclusive };
}

/// <summary>What <c>CacheGetExAsync</c> and <c>CacheSetIfAsync</c> do to a key's expiry.</summary>
public sealed class CacheExpiry
{
    private readonly long? _ttlMs;
    private readonly string? _unit;

    private CacheExpiry(string? unit, long? ttlMs)
    {
        _unit = unit;
        _ttlMs = ttlMs;
    }

    /// <summary>Leave the expiry as it is.</summary>
    public static CacheExpiry Keep { get; } = new("Keep", null);

    /// <summary>Remove the expiry, making the key permanent.</summary>
    public static CacheExpiry Clear { get; } = new("Clear", null);

    /// <summary>Expire <paramref name="ttlMs"/> milliseconds from now.</summary>
    public static CacheExpiry Set(long ttlMs) => new(null, ttlMs);

    internal JsonNode ToWire() => _unit is not null
        ? JsonValue.Create(_unit)
        : new JsonObject { ["Set"] = new JsonObject { ["ttl_ms"] = _ttlMs } };
}

/// <summary>
/// One command of a cache pipeline, transaction or script: a cache operation by its
/// server name with its fields exactly as the server declares them.
/// </summary>
public sealed class CacheCommand
{
    private readonly JsonNode _wire;

    private CacheCommand(JsonNode wire) => _wire = wire;

    /// <summary>Any cache operation: <c>Of("Incr", new() { ["namespace"] = "n", ["key"] = "k", ["by"] = 1 })</c>.
    /// A <c>byte[]</c> value is sent as the server expects bytes.</summary>
    public static CacheCommand Of(string variant, IReadOnlyDictionary<string, object?> fields) =>
        new(new JsonObject { [Wire.Require(variant, nameof(variant))] = Wire.ObjectNode(Wire.RequireNotNull(fields, nameof(fields))) });

    /// <summary>An operation without fields, such as <c>Ping</c>.</summary>
    public static CacheCommand Unit(string variant) => new(JsonValue.Create(Wire.Require(variant, nameof(variant)))!);

    public static CacheCommand Set(string ns, string key, byte[] value, long? ttlMs = null) =>
        Of("Set", new Dictionary<string, object?> { ["namespace"] = ns, ["key"] = key, ["value"] = value, ["ttl_ms"] = ttlMs });

    public static CacheCommand Get(string ns, string key) =>
        Of("Get", new Dictionary<string, object?> { ["namespace"] = ns, ["key"] = key });

    public static CacheCommand Delete(string ns, string key) =>
        Of("Delete", new Dictionary<string, object?> { ["namespace"] = ns, ["key"] = key });

    public static CacheCommand Incr(string ns, string key, long by = 1) =>
        Of("Incr", new Dictionary<string, object?> { ["namespace"] = ns, ["key"] = key, ["by"] = by });

    internal JsonNode ToWire() => _wire.DeepClone();
}

/// <summary>
/// What one command of a pipeline, transaction or script answered. A failed command
/// carries <see cref="Error"/>; a successful one carries the response payload it would
/// have had on its own, still tagged (<c>{"Json": ...}</c>, <c>{"CacheValue": ...}</c>).
/// </summary>
public sealed record CacheOpResult(bool Ok, string? Error, JsonElement Data)
{
    /// <summary>The bytes of a <c>CacheValue</c> answer, or null on a miss or any other payload.</summary>
    public byte[]? Value =>
        Ok && Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty("CacheValue", out var v)
            && v.ValueKind == JsonValueKind.Array
            ? Wire.Bytes(v)
            : null;

    /// <summary>The fields of a <c>Json</c> answer, or null for any other payload.</summary>
    public IReadOnlyDictionary<string, object?>? Json =>
        Ok && Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty("Json", out var j)
            && j.ValueKind == JsonValueKind.Object
            ? Wire.ToDictionary(j)
            : null;

    internal static IReadOnlyList<CacheOpResult> ParseList(JsonElement json)
    {
        var list = new List<CacheOpResult>();
        foreach (var el in Wire.Items(json, "results"))
        {
            if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("ok", out var ok))
                list.Add(new CacheOpResult(true, null, ok.Clone()));
            else if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("error", out var err))
                list.Add(new CacheOpResult(false, err.ValueKind == JsonValueKind.String ? err.GetString() : err.GetRawText(), default));
            else
                throw new ProtocolException("expected each batch result to carry `ok` or `error`");
        }
        return list;
    }
}

/// <summary>A sorted-set member as a range read returns it. <see cref="Score"/> is null
/// unless the read asked for scores.</summary>
public sealed record CacheZMember(byte[] Member, double? Score)
{
    internal static IReadOnlyList<CacheZMember> ParseList(JsonElement json)
    {
        var list = new List<CacheZMember>();
        foreach (var el in Wire.Items(json, "members"))
        {
            if (el.ValueKind == JsonValueKind.Array)
                list.Add(new CacheZMember(Wire.Bytes(el), null));
            else
                list.Add(new CacheZMember(Wire.Bytes(Wire.Field(el, "member")), Wire.Dbl(el, "score")));
        }
        return list;
    }
}

/// <summary>The element a blocking pop removed, and the list it came from.</summary>
public sealed record CachePopped(string Key, byte[] Value)
{
    internal static CachePopped? Parse(IReadOnlyList<byte[]?> pair)
    {
        if (pair.Count != 2) throw new ProtocolException($"expected a [key, value] pair, got {pair.Count} values");
        if (pair[0] is null || pair[1] is null) return null;
        return new CachePopped(System.Text.Encoding.UTF8.GetString(pair[0]!), pair[1]!);
    }
}

// -- document ------------------------------------------------------------------------------

/// <summary>One operation of <c>DocumentBulkWriteAsync</c>.</summary>
public sealed class BulkOp
{
    private readonly JsonObject _wire;

    private BulkOp(string variant, JsonObject body) => _wire = new JsonObject { [variant] = body };

    /// <summary>Insert a document. A null <paramref name="id"/> uses the document's own
    /// <c>_id</c>, or a generated one.</summary>
    public static BulkOp Insert(IReadOnlyDictionary<string, object?> document, string? id = null) =>
        new("Insert", new JsonObject
        {
            ["id"] = id,
            ["document"] = Wire.ObjectNode(Wire.RequireNotNull(document, nameof(document))),
        });

    /// <summary>Apply an update to one document by id.</summary>
    public static BulkOp UpdateOne(string id, DocumentUpdate update, bool upsert = false, long? expectedVersion = null) =>
        new("UpdateOne", new JsonObject
        {
            ["id"] = Wire.Require(id, nameof(id)),
            ["update"] = Wire.RequireNotNull(update, nameof(update)).ToWire(),
            ["upsert"] = upsert,
            ["expected_version"] = expectedVersion,
        });

    /// <summary>Swap one document's whole body.</summary>
    public static BulkOp Replace(string id, IReadOnlyDictionary<string, object?> document, bool upsert = false, long? expectedVersion = null) =>
        new("Replace", new JsonObject
        {
            ["id"] = Wire.Require(id, nameof(id)),
            ["document"] = Wire.ObjectNode(Wire.RequireNotNull(document, nameof(document))),
            ["upsert"] = upsert,
            ["expected_version"] = expectedVersion,
        });

    /// <summary>Delete one document by id.</summary>
    public static BulkOp Delete(string id, long? expectedVersion = null) =>
        new("Delete", new JsonObject
        {
            ["id"] = Wire.Require(id, nameof(id)),
            ["expected_version"] = expectedVersion,
        });

    internal JsonNode ToWire() => _wire.DeepClone();
}

/// <summary>
/// Rules a collection applies to every document written into it.
/// </summary>
/// <param name="Schema">the document shape as the server's own JSON: <c>required</c> (paths),
/// <c>fields</c> (path to a rule of <c>type</c>, <c>one_of</c>, <c>minimum</c>, <c>maximum</c>,
/// <c>min_length</c>, <c>max_length</c>, <c>pattern</c>) and <c>additional_fields</c>. Null for none.</param>
/// <param name="Defaults">path to the value a newly created document gets when it lacks the path.</param>
/// <param name="Versioned">keep a <c>_version</c> counter on every document, which is what
/// <c>expectedVersion</c> compares against.</param>
public sealed record CollectionOptions(
    IReadOnlyDictionary<string, object?>? Schema = null,
    IReadOnlyDictionary<string, object?>? Defaults = null,
    bool Versioned = false)
{
    internal JsonNode ToWire()
    {
        var obj = new JsonObject();
        if (Schema is not null) obj["schema"] = Wire.ObjectNode(Schema);
        if (Defaults is { Count: > 0 }) obj["defaults"] = Wire.ObjectNode(Defaults);
        obj["versioned"] = Versioned;
        return obj;
    }

    internal static CollectionOptions Parse(JsonElement e) =>
        new(Wire.OptObj(e, "schema"), Wire.OptObj(e, "defaults"), Wire.BoolOr(e, "versioned", false));
}

// -- vector --------------------------------------------------------------------------------

/// <summary>One text of <c>VectorUpsertTextAsync</c>: the server embeds it and stores the vector.</summary>
public sealed record VectorText(string Id, string Text, IReadOnlyDictionary<string, object?>? Metadata = null)
{
    internal JsonNode ToWire()
    {
        var obj = new JsonObject { ["id"] = Wire.Require(Id, "id"), ["text"] = Wire.RequireNotNull(Text, "text") };
        if (Metadata is not null) obj["metadata"] = Wire.ObjectNode(Metadata);
        return obj;
    }
}

/// <summary>An example for <c>VectorSearchByExamplesAsync</c>: a stored vector named by id,
/// or a vector given inline.</summary>
public sealed class VectorExample
{
    private readonly JsonNode _wire;

    private VectorExample(JsonNode wire) => _wire = wire;

    /// <summary>The stored vector with this id.</summary>
    public static VectorExample Id(string id) => new(JsonValue.Create(Wire.Require(id, nameof(id)))!);

    /// <summary>This vector.</summary>
    public static VectorExample Vector(IReadOnlyList<float> vector) => new(Wire.FloatArray(vector, nameof(vector)));

    internal JsonNode ToWire() => _wire.DeepClone();
}

/// <summary>
/// The optional settings of a vector search. A setting left null is left to the server.
/// </summary>
public sealed record VectorSearchOptions
{
    /// <summary>Exact-equality metadata predicates on top-level fields.</summary>
    public IReadOnlyDictionary<string, object?>? Filter { get; init; }

    /// <summary>Drop hits scoring below this.</summary>
    public double? MinScore { get; init; }

    /// <summary>Have the server send each hit's stored vector.</summary>
    public bool? IncludeVectors { get; init; }

    /// <summary>Skip this many ranked hits first.</summary>
    public int? Offset { get; init; }

    /// <summary>Whether each hit carries its metadata; the server's default is true.</summary>
    public bool? IncludeMetadata { get; init; }

    /// <summary>Only hits within this distance of the query, in the metric's own units.</summary>
    public double? MaxDistance { get; init; }

    /// <summary>The HNSW beam width for this query.</summary>
    public int? EfSearch { get; init; }

    /// <summary>Score every stored vector instead of walking the ANN index.</summary>
    public bool? Exact { get; init; }

    /// <summary>Search this named vector rather than the collection's default one.</summary>
    public string? Using { get; init; }

    /// <summary>Confine the search to one tenant's vectors.</summary>
    public string? Tenant { get; init; }

    /// <summary>Confine the search to one namespace of the collection.</summary>
    public string? Namespace { get; init; }

    /// <summary>Score hits by this metric rather than the collection's own.</summary>
    public VectorMetric? ScoreMetric { get; init; }

    /// <summary>How a filter is combined with the index.</summary>
    public VectorFilterStrategy? FilterStrategy { get; init; }

    /// <summary>Weight of the dense score against the sparse one in a hybrid search, 0 to 1.</summary>
    public double? HybridAlpha { get; init; }

    /// <summary>Have the server report how it answered.</summary>
    public bool? Explain { get; init; }

    /// <summary>An expression the server ranks hits by, over the score and metadata.</summary>
    public string? ScoreExpr { get; init; }

    internal void AddTo(JsonObject body)
    {
        if (Filter is not null) body["filter"] = Wire.ObjectNode(Filter);
        if (MinScore is not null) body["min_score"] = MinScore;
        if (IncludeVectors is not null) body["include_vectors"] = IncludeVectors;
        if (Offset is not null) body["offset"] = Offset;
        if (IncludeMetadata is not null) body["include_metadata"] = IncludeMetadata;
        if (MaxDistance is not null) body["max_distance"] = MaxDistance;
        if (EfSearch is not null) body["ef_search"] = EfSearch;
        if (Exact is not null) body["exact"] = Exact;
        if (Using is not null) body["using"] = Using;
        if (Tenant is not null) body["tenant"] = Tenant;
        if (Namespace is not null) body["namespace"] = Namespace;
        if (ScoreMetric is { } metric) body["score_metric"] = metric.Wire();
        if (FilterStrategy is { } strategy) body["filter_strategy"] = strategy.Wire();
        if (HybridAlpha is not null) body["hybrid_alpha"] = HybridAlpha;
        if (Explain is not null) body["explain"] = Explain;
        if (ScoreExpr is not null) body["score_expr"] = ScoreExpr;
    }
}
