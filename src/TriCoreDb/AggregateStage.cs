using System.Text.Json.Nodes;

namespace TriCoreDb;

/// <summary>
/// One stage of an aggregation pipeline.
///
/// Stages apply <b>strictly in the order given</b>; the order is semantics, not style.
/// <c>Match</c> before <c>Group</c> filters documents, after it filters groups;
/// <c>Limit</c> before <c>Sort</c> is a different query from <c>Limit</c> after.
///
/// The 1.0 builders add <see cref="Set"/>, <see cref="Unwind"/>, <see cref="Unset"/>,
/// <see cref="ReplaceRoot"/>, <see cref="Bucket"/>, <see cref="Lookup"/>,
/// <see cref="Facet"/> and <see cref="GraphLookup"/>.
/// </summary>
public sealed class AggregateStage
{
    private readonly JsonNode _wire;

    private AggregateStage(JsonNode wire) => _wire = wire;

    /// <summary>Filter with the same matcher <c>Find</c> uses.</summary>
    public static AggregateStage Match(DocumentFilter filter) =>
        new(new JsonObject { ["Match"] = Wire.RequireNotNull(filter, nameof(filter)).ToWire() });

    /// <summary>Group by the value at a dot-notation path. A document missing that path
    /// groups under <c>null</c> rather than being dropped.</summary>
    public static AggregateStage GroupByField(string field, params Accumulator[] accumulators) =>
        Group(new JsonObject { ["Field"] = Wire.Require(field, nameof(field)) }, accumulators);

    /// <summary>One group for the whole collection, keyed by a constant. This is how a
    /// collection-wide total is expressed; there is no implicit "no key".</summary>
    public static AggregateStage GroupAll(object? key, params Accumulator[] accumulators) =>
        Group(new JsonObject { ["Constant"] = Wire.ToNode(key) }, accumulators);

    private static AggregateStage Group(JsonObject by, Accumulator[] accumulators)
    {
        var accs = new JsonArray();
        foreach (var a in accumulators)
            accs.Add(Wire.RequireNotNull(a, "accumulator").ToWire());
        return new AggregateStage(new JsonObject
        {
            ["Group"] = new JsonObject { ["by"] = by, ["accumulators"] = accs },
        });
    }

    /// <summary>Sort by one or more keys. After a <c>Group</c> the addressable fields are
    /// <c>_id</c> and the accumulator outputs — not the original document's fields.</summary>
    public static AggregateStage Sort(params SortKey[] keys)
    {
        var arr = new JsonArray();
        foreach (var k in keys)
            arr.Add(new JsonObject
            {
                ["field"] = Wire.Require(k.Field, "field"),
                ["descending"] = k.Descending,
            });
        return new AggregateStage(new JsonObject { ["Sort"] = arr });
    }

    public static AggregateStage Skip(int n) =>
        n < 0
            ? throw new ArgumentOutOfRangeException(nameof(n), "skip must not be negative")
            : new AggregateStage(new JsonObject { ["Skip"] = n });

    public static AggregateStage Limit(int n) =>
        n < 0
            ? throw new ArgumentOutOfRangeException(nameof(n), "limit must not be negative")
            : new AggregateStage(new JsonObject { ["Limit"] = n });

    /// <summary>Keep (<paramref name="include"/> true) or drop the named top-level fields.
    /// Nested projection is not implemented and is refused by the server.</summary>
    public static AggregateStage Project(bool include, params string[] fields)
    {
        var arr = new JsonArray();
        foreach (var f in fields) arr.Add(Wire.Require(f, "field"));
        return new AggregateStage(new JsonObject
        {
            ["Project"] = new JsonObject { ["fields"] = arr, ["include"] = include },
        });
    }

    /// <summary>Replace the stream with a single document holding the input count.</summary>
    public static AggregateStage Count(string field) =>
        new(new JsonObject { ["Count"] = new JsonObject { ["field"] = Wire.Require(field, nameof(field)) } });

    /// <summary>Set or compute top-level fields; each value reads the document as it
    /// entered the stage.</summary>
    public static AggregateStage Set(IReadOnlyDictionary<string, object?> fields)
    {
        Wire.RequireNotNull(fields, nameof(fields));
        var obj = new JsonObject();
        foreach (var kv in fields) obj[kv.Key] = Wire.ToNode(kv.Value);
        return new AggregateStage(new JsonObject { ["Set"] = obj });
    }

    /// <summary>Emit one document per element of the array at <paramref name="field"/>.</summary>
    public static AggregateStage Unwind(string field) =>
        new(new JsonObject { ["Unwind"] = Wire.Require(field, nameof(field)) });

    /// <summary>Drop the named top-level fields.</summary>
    public static AggregateStage Unset(params string[] fields)
    {
        Wire.RequireNotNull(fields, nameof(fields));
        var arr = new JsonArray();
        foreach (var f in fields) arr.Add(Wire.Require(f, "field"));
        return new AggregateStage(new JsonObject { ["Unset"] = arr });
    }

    /// <summary>Promote the sub-document at <paramref name="field"/> to be the whole
    /// document.</summary>
    public static AggregateStage ReplaceRoot(string field) =>
        new(new JsonObject { ["ReplaceRoot"] = Wire.Require(field, nameof(field)) });

    /// <summary>Group documents into ranges of <paramref name="groupBy"/> by
    /// <paramref name="boundaries"/>. <paramref name="defaultBucket"/> is the bucket an
    /// out-of-range value falls into (null means none); <paramref name="output"/> defaults
    /// to a count when empty.</summary>
    public static AggregateStage Bucket(
        string groupBy, IEnumerable<object?> boundaries,
        object? defaultBucket = null, params Accumulator[] output)
    {
        Wire.RequireNotNull(boundaries, nameof(boundaries));
        var bounds = new JsonArray();
        foreach (var b in boundaries) bounds.Add(Wire.ToNode(b));
        var accs = new JsonArray();
        foreach (var a in output) accs.Add(Wire.RequireNotNull(a, "accumulator").ToWire());
        return new AggregateStage(new JsonObject
        {
            ["Bucket"] = new JsonObject
            {
                ["group_by"] = Wire.Require(groupBy, nameof(groupBy)),
                ["boundaries"] = bounds,
                ["default"] = Wire.ToNode(defaultBucket),
                ["output"] = accs,
            },
        });
    }

    /// <summary>Left-join <paramref name="from"/>, adding each document an array
    /// <paramref name="as"/> of the documents whose <paramref name="foreignField"/> equals
    /// this document's <paramref name="localField"/>.</summary>
    public static AggregateStage Lookup(string from, string localField, string foreignField, string @as) =>
        new(new JsonObject
        {
            ["Lookup"] = new JsonObject
            {
                ["from"] = Wire.Require(from, nameof(from)),
                ["local_field"] = Wire.Require(localField, nameof(localField)),
                ["foreign_field"] = Wire.Require(foreignField, nameof(foreignField)),
                ["as"] = Wire.Require(@as, nameof(@as)),
            },
        });

    /// <summary>Run several sub-pipelines over the same input, each named branch an array in
    /// the output.</summary>
    public static AggregateStage Facet(IReadOnlyDictionary<string, IEnumerable<AggregateStage>> branches)
    {
        Wire.RequireNotNull(branches, nameof(branches));
        var obj = new JsonObject();
        foreach (var kv in branches)
        {
            var arr = new JsonArray();
            foreach (var s in kv.Value) arr.Add(Wire.RequireNotNull(s, "stage").ToWire());
            obj[kv.Key] = arr;
        }
        return new AggregateStage(new JsonObject { ["Facet"] = obj });
    }

    /// <summary>A recursive join: follow <paramref name="connectFromField"/> to
    /// <paramref name="connectToField"/> from <paramref name="startWith"/>, into the array
    /// <paramref name="as"/>.</summary>
    public static AggregateStage GraphLookup(
        string from, string startWith, string connectFromField, string connectToField, string @as,
        int? maxDepth = null, string? depthField = null, DocumentFilter? restrictSearchWithMatch = null) =>
        new(new JsonObject
        {
            ["GraphLookup"] = new JsonObject
            {
                ["from"] = Wire.Require(from, nameof(from)),
                ["start_with"] = Wire.Require(startWith, nameof(startWith)),
                ["connect_from_field"] = Wire.Require(connectFromField, nameof(connectFromField)),
                ["connect_to_field"] = Wire.Require(connectToField, nameof(connectToField)),
                ["as"] = Wire.Require(@as, nameof(@as)),
                ["max_depth"] = maxDepth,
                ["depth_field"] = depthField,
                ["restrict_search_with_match"] = restrictSearchWithMatch?.ToWire(),
            },
        });

    internal JsonNode ToWire() => _wire.DeepClone();

    public override string ToString() => $"AggregateStage{_wire.ToJsonString()}";
}

/// <summary>One sort key. <c>Descending</c> defaults to ascending.</summary>
public readonly record struct SortKey(string Field, bool Descending = false);

/// <summary>
/// A <c>Group</c> accumulator: which reduction, over which field, into which output name.
///
/// <c>Count</c> takes no field because it counts documents, not values. The others read a
/// dot-notation path and ignore documents where it is missing or (for Sum/Avg) not a
/// number, so an absent field never contributes a zero.
/// </summary>
public sealed class Accumulator
{
    private readonly string _output;
    private readonly JsonNode _op;

    private Accumulator(string output, JsonNode op)
    {
        _output = Wire.Require(output, nameof(output));
        // `_id` holds the group key; writing an accumulator there would shadow it.
        if (output == "_id")
            throw new ArgumentException("`_id` holds the group key and cannot be an accumulator output", nameof(output));
        _op = op;
    }

    public static Accumulator Sum(string output, string field) => Field(output, "Sum", field);

    public static Accumulator Avg(string output, string field) => Field(output, "Avg", field);

    public static Accumulator Min(string output, string field) => Field(output, "Min", field);

    public static Accumulator Max(string output, string field) => Field(output, "Max", field);

    public static Accumulator Count(string output) => new(output, JsonValue.Create("Count")!);

    private static Accumulator Field(string output, string op, string field) =>
        new(output, new JsonObject { [op] = Wire.Require(field, nameof(field)) });

    internal JsonObject ToWire() => new() { ["output"] = _output, ["op"] = _op.DeepClone() };
}
