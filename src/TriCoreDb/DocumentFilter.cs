using System.Text.Json.Nodes;

namespace TriCoreDb;

/// <summary>
/// A document query filter.
///
/// Every <c>field</c> accepts dot notation (<c>"a.b.c"</c>) resolving into nested JSON
/// objects; a missing path never matches, <see cref="Ne"/> included. Comparisons across
/// mismatched types never match.
///
/// <code>
/// var f = DocumentFilter.And(DocumentFilter.Gt("age", 30), DocumentFilter.Eq("city", "Pune"));
/// await db.DocumentFindAsync("users", f, limit: 10);
/// </code>
///
/// Beyond the comparisons below, the 1.0 builders add set membership, existence,
/// regular expressions, prefix and full-text matching, array predicates, type tests,
/// geospatial matching, collated comparison, and the boolean <see cref="Or(DocumentFilter[])"/>
/// and <see cref="Not"/>.
/// </summary>
public sealed class DocumentFilter
{
    private readonly JsonNode _wire;

    private DocumentFilter(JsonNode wire) => _wire = wire;

    /// <summary>Match every document.</summary>
    public static DocumentFilter All() => new(JsonValue.Create("All")!);

    /// <summary>Match documents whose <paramref name="field"/> equals <paramref name="value"/>.</summary>
    public static DocumentFilter Eq(string field, object? value) => Comparison("Eq", field, value);

    /// <summary>Match documents whose <paramref name="field"/> exists and differs.</summary>
    public static DocumentFilter Ne(string field, object? value) => Comparison("Ne", field, value);

    public static DocumentFilter Gt(string field, object? value) => Comparison("Gt", field, value);

    public static DocumentFilter Gte(string field, object? value) => Comparison("Gte", field, value);

    public static DocumentFilter Lt(string field, object? value) => Comparison("Lt", field, value);

    public static DocumentFilter Lte(string field, object? value) => Comparison("Lte", field, value);

    /// <summary>Match documents whose <paramref name="field"/> equals any of the values.</summary>
    public static DocumentFilter In(string field, IEnumerable<object?> values)
    {
        RequireField(field);
        Wire.RequireNotNull(values, nameof(values));
        var arr = new JsonArray();
        foreach (var v in values) arr.Add(Wire.ToNode(v));
        return Tagged("In", new JsonObject { ["field"] = field, ["values"] = arr });
    }

    /// <summary>Substring match on a string field, or element match on an array field.</summary>
    public static DocumentFilter Contains(string field, object? value) => Comparison("Contains", field, value);

    /// <summary>Match documents satisfying every sub-filter. An empty list matches everything.</summary>
    public static DocumentFilter And(params DocumentFilter[] filters) => And((IEnumerable<DocumentFilter>)filters);

    public static DocumentFilter And(IEnumerable<DocumentFilter> filters)
    {
        Wire.RequireNotNull(filters, nameof(filters));
        var arr = new JsonArray();
        foreach (var f in filters)
        {
            if (f is null) throw new ArgumentException("filter list must not contain null", nameof(filters));
            arr.Add(f._wire.DeepClone());
        }
        return Tagged("And", arr);
    }

    /// <summary>Match documents whose <paramref name="field"/> equals none of the values.</summary>
    public static DocumentFilter Nin(string field, IEnumerable<object?> values)
    {
        RequireField(field);
        Wire.RequireNotNull(values, nameof(values));
        var arr = new JsonArray();
        foreach (var v in values) arr.Add(Wire.ToNode(v));
        return Tagged("Nin", new JsonObject { ["field"] = field, ["values"] = arr });
    }

    /// <summary>Match an array <paramref name="field"/> containing every one of the values.</summary>
    public static DocumentFilter ContainsAll(string field, IEnumerable<object?> values)
    {
        RequireField(field);
        Wire.RequireNotNull(values, nameof(values));
        var arr = new JsonArray();
        foreach (var v in values) arr.Add(Wire.ToNode(v));
        return Tagged("ContainsAll", new JsonObject { ["field"] = field, ["values"] = arr });
    }

    /// <summary>Match documents where <paramref name="field"/> exists, or (with
    /// <paramref name="exists"/> false) is absent.</summary>
    public static DocumentFilter Exists(string field, bool exists = true)
    {
        RequireField(field);
        return Tagged("Exists", new JsonObject { ["field"] = field, ["exists"] = exists });
    }

    /// <summary>Match a string <paramref name="field"/> against a regular expression.</summary>
    public static DocumentFilter Regex(string field, string pattern, bool caseInsensitive = false)
    {
        RequireField(field);
        return Tagged("Regex", new JsonObject
        {
            ["field"] = field,
            ["pattern"] = Wire.Require(pattern, nameof(pattern)),
            ["case_insensitive"] = caseInsensitive,
        });
    }

    /// <summary>Match a string <paramref name="field"/> starting with <paramref name="prefix"/>.</summary>
    public static DocumentFilter Prefix(string field, string prefix, bool caseInsensitive = false)
    {
        RequireField(field);
        return Tagged("Prefix", new JsonObject
        {
            ["field"] = field,
            ["prefix"] = Wire.Require(prefix, nameof(prefix)),
            ["case_insensitive"] = caseInsensitive,
        });
    }

    /// <summary>A full-text match; <paramref name="matchAll"/> requires every term rather
    /// than any.</summary>
    public static DocumentFilter Text(string field, string query, bool matchAll = false)
    {
        RequireField(field);
        return Tagged("Text", new JsonObject
        {
            ["field"] = field,
            ["query"] = Wire.Require(query, nameof(query)),
            ["match_all"] = matchAll,
        });
    }

    /// <summary>Match an array <paramref name="field"/> with an element satisfying
    /// <paramref name="filter"/>.</summary>
    public static DocumentFilter ElemMatch(string field, DocumentFilter filter)
    {
        RequireField(field);
        Wire.RequireNotNull(filter, nameof(filter));
        return Tagged("ElemMatch", new JsonObject { ["field"] = field, ["filter"] = filter._wire.DeepClone() });
    }

    /// <summary>Match an array <paramref name="field"/> with exactly <paramref name="size"/>
    /// elements.</summary>
    public static DocumentFilter Size(string field, int size)
    {
        RequireField(field);
        if (size < 0) throw new ArgumentOutOfRangeException(nameof(size), "size must not be negative");
        return Tagged("Size", new JsonObject { ["field"] = field, ["size"] = size });
    }

    /// <summary>Match documents where <paramref name="field"/> holds a value of one of the
    /// given JSON types (<c>String</c>, <c>Number</c>, <c>Integer</c>, <c>Boolean</c>,
    /// <c>Object</c>, <c>Array</c>, <c>Null</c>).</summary>
    public static DocumentFilter Type(string field, params string[] types)
    {
        RequireField(field);
        Wire.RequireNotNull(types, nameof(types));
        var arr = new JsonArray();
        foreach (var t in types) arr.Add(Wire.Require(t, "type"));
        return Tagged("Type", new JsonObject { ["field"] = field, ["types"] = arr });
    }

    /// <summary>Match a <c>[lon, lat]</c> <paramref name="field"/> inside the box with the
    /// given corners.</summary>
    public static DocumentFilter GeoBox(
        string field, double minLon, double minLat, double maxLon, double maxLat)
    {
        RequireField(field);
        return Tagged("GeoBox", new JsonObject
        {
            ["field"] = field,
            ["min"] = new JsonArray(minLon, minLat),
            ["max"] = new JsonArray(maxLon, maxLat),
        });
    }

    /// <summary>Match a <c>[lon, lat]</c> <paramref name="field"/> within
    /// <paramref name="radiusMetres"/> of a centre.</summary>
    public static DocumentFilter GeoNear(string field, double lon, double lat, double radiusMetres)
    {
        RequireField(field);
        return Tagged("GeoNear", new JsonObject
        {
            ["field"] = field,
            ["center"] = new JsonArray(lon, lat),
            ["radius_m"] = radiusMetres,
        });
    }

    /// <summary>Apply <paramref name="filter"/> under a collation (e.g. case-insensitive
    /// comparison).</summary>
    public static DocumentFilter Collated(DocumentFilter filter, bool caseInsensitive = false, bool numeric = false)
    {
        Wire.RequireNotNull(filter, nameof(filter));
        return Tagged("Collated", new JsonObject
        {
            ["collation"] = new JsonObject { ["case_insensitive"] = caseInsensitive, ["numeric"] = numeric },
            ["filter"] = filter._wire.DeepClone(),
        });
    }

    /// <summary>Match documents satisfying any sub-filter.</summary>
    public static DocumentFilter Or(params DocumentFilter[] filters) => Or((IEnumerable<DocumentFilter>)filters);

    /// <summary>Match documents satisfying any sub-filter.</summary>
    public static DocumentFilter Or(IEnumerable<DocumentFilter> filters)
    {
        Wire.RequireNotNull(filters, nameof(filters));
        var arr = new JsonArray();
        foreach (var f in filters)
        {
            if (f is null) throw new ArgumentException("filter list must not contain null", nameof(filters));
            arr.Add(f._wire.DeepClone());
        }
        return Tagged("Or", arr);
    }

    /// <summary>Match documents that do not satisfy <paramref name="filter"/>.</summary>
    public static DocumentFilter Not(DocumentFilter filter)
    {
        Wire.RequireNotNull(filter, nameof(filter));
        return Tagged("Not", filter._wire.DeepClone());
    }

    private static DocumentFilter Comparison(string tag, string field, object? value)
    {
        RequireField(field);
        return Tagged(tag, new JsonObject { ["field"] = field, ["value"] = Wire.ToNode(value) });
    }

    private static DocumentFilter Tagged(string tag, JsonNode body) => new(new JsonObject { [tag] = body });

    private static void RequireField(string field)
    {
        if (string.IsNullOrEmpty(field))
            throw new ArgumentException("field must not be null or empty", nameof(field));
    }

    /// <summary>The externally tagged form the server's enum expects.</summary>
    internal JsonNode ToWire() => _wire.DeepClone();

    public override string ToString() => $"DocumentFilter{_wire.ToJsonString()}";
}
