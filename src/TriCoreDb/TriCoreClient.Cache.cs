using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TriCoreDb;

// The cache family: string values, TTLs, counters, and the collection types
// (lists, sets, hashes, streams).
//
// Values are `byte[]` throughout rather than `string`. The server stores opaque
// bytes, and a driver that only spoke strings would silently corrupt any value
// that is not valid UTF-8. The `*Text` overloads exist for the common case and
// are explicit about the encoding they impose.

public sealed partial class TriCoreClient
{
    // -- strings ---------------------------------------------------------------------------

    /// <summary>Liveness check routed through the cache core (distinct from the
    /// transport-level <see cref="PingAsync"/>, which never reaches a module).</summary>
    public Task<Response> CachePingAsync(string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(Wire.UnitOp("Cache", "Ping"), database, cancellationToken);

    /// <summary>Set a key, optionally with a time to live.</summary>
    public Task<Response> CacheSetAsync(
        string ns, string key, byte[] value, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["value"] = Wire.ByteArray(Wire.RequireNotNull(value, nameof(value)));
        body["ttl_ms"] = ttlMs;
        return RequestAsync(Wire.Op("Cache", "Set", body), database, cancellationToken);
    }

    /// <summary>Set a key from a string, encoded UTF-8.</summary>
    public Task<Response> CacheSetTextAsync(
        string ns, string key, string value, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default) =>
        CacheSetAsync(ns, key, Encoding.UTF8.GetBytes(Wire.RequireNotNull(value, nameof(value))), ttlMs, database, cancellationToken);

    /// <summary>The value, or null on a miss — distinct from an empty (zero-length) value.</summary>
    public async Task<byte[]?> CacheGetAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "Get", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.CacheValue(resp);
    }

    /// <summary>The value decoded as UTF-8, or null on a miss.</summary>
    public async Task<string?> CacheGetTextAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var bytes = await CacheGetAsync(ns, key, database, cancellationToken).ConfigureAwait(false);
        return bytes is null ? null : Encoding.UTF8.GetString(bytes);
    }

    /// <summary>Delete a key. Returns whether it existed — deleting a missing key is not an error.</summary>
    public async Task<bool> CacheDeleteAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "Delete", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "deleted");
    }

    public async Task<bool> CacheExistsAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "Exists", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "exists");
    }

    /// <summary>Remaining time to live in milliseconds; null when the key is missing or
    /// has no expiry. Use <see cref="CacheExistsAsync"/> to tell those two apart.</summary>
    public async Task<long?> CacheTtlAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "Ttl", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        if (!json.TryGetProperty("ttl_ms", out var v) || v.ValueKind != JsonValueKind.Number) return null;
        return v.GetInt64();
    }

    /// <summary>Delete every key in a namespace. Returns how many were removed.</summary>
    public async Task<long> CacheClearNamespaceAsync(
        string ns, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject { ["namespace"] = Wire.Require(ns, nameof(ns)) };
        var resp = await RequestAsync(Wire.Op("Cache", "ClearNamespace", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "cleared");
    }

    /// <summary>Add <paramref name="by"/> to a counter and return the new value. A missing
    /// key starts at zero; a key holding a non-numeric value is an error, never a coercion.</summary>
    public async Task<long> CacheIncrAsync(
        string ns, string key, long by = 1, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["by"] = by;
        var resp = await RequestAsync(Wire.Op("Cache", "Incr", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "value");
    }

    /// <summary>Set or replace a key's TTL. Returns false when the key does not exist.</summary>
    public async Task<bool> CacheExpireAsync(
        string ns, string key, long ttlMs, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["ttl_ms"] = ttlMs;
        var resp = await RequestAsync(Wire.Op("Cache", "Expire", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "updated");
    }

    /// <summary>Remove a key's TTL, making it permanent. Returns false when it had none.</summary>
    public async Task<bool> CachePersistAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "Persist", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "persisted");
    }

    /// <summary>Set only if absent. Returns whether the write happened — the primitive
    /// behind a distributed lock.</summary>
    public async Task<bool> CacheSetNxAsync(
        string ns, string key, byte[] value, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["value"] = Wire.ByteArray(Wire.RequireNotNull(value, nameof(value)));
        body["ttl_ms"] = ttlMs;
        var resp = await RequestAsync(Wire.Op("Cache", "SetNx", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "set");
    }

    /// <summary>
    /// List live keys in a namespace.
    /// </summary>
    /// <param name="pattern">a simple glob where <c>*</c> matches any run of characters
    /// (<c>user:*</c>, <c>*:sess</c>, <c>*tmp*</c>); null lists everything.</param>
    public async Task<IReadOnlyList<CacheKeyInfo>> CacheKeysAsync(
        string ns, string? pattern = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["pattern"] = pattern,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Keys", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<CacheKeyInfo>();
        foreach (var el in Wire.Items(Wire.Json(resp), "keys"))
        {
            long? ttl = el.TryGetProperty("ttl_ms", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt64() : null;
            list.Add(new CacheKeyInfo(Wire.Str(el, "key"), ttl));
        }
        return list;
    }

    // -- lists -----------------------------------------------------------------------------
    //
    // A key holds exactly one type at a time; operating on the wrong type is an error,
    // never a coercion. A mutation never resets the key's TTL, and a collection that
    // becomes empty deletes its key.

    /// <summary>Prepend elements. Returns the new length.</summary>
    public Task<long> CacheLPushAsync(
        string ns, string key, IEnumerable<byte[]> values,
        string database = "main", CancellationToken cancellationToken = default) =>
        PushAsync("LPush", ns, key, values, database, cancellationToken);

    /// <summary>Append elements. Returns the new length.</summary>
    public Task<long> CacheRPushAsync(
        string ns, string key, IEnumerable<byte[]> values,
        string database = "main", CancellationToken cancellationToken = default) =>
        PushAsync("RPush", ns, key, values, database, cancellationToken);

    private async Task<long> PushAsync(
        string variant, string ns, string key, IEnumerable<byte[]> values, string database, CancellationToken cancellationToken)
    {
        var body = KeyBody(ns, key);
        body["values"] = ByteArrays(values, nameof(values));
        var resp = await RequestAsync(Wire.Op("Cache", variant, body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "length");
    }

    /// <summary>Remove and return the first element, or null on an empty/missing key.</summary>
    public async Task<byte[]?> CacheLPopAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default) =>
        Wire.CacheValue(await RequestAsync(Wire.Op("Cache", "LPop", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false));

    /// <summary>Remove and return the last element, or null on an empty/missing key.</summary>
    public async Task<byte[]?> CacheRPopAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default) =>
        Wire.CacheValue(await RequestAsync(Wire.Op("Cache", "RPop", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false));

    /// <summary>An inclusive index range. Negative indices count from the end
    /// (<c>-1</c> is the last element) and out-of-range bounds clamp.</summary>
    public async Task<IReadOnlyList<byte[]>> CacheLRangeAsync(
        string ns, string key, long start, long stop,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["start"] = start;
        body["stop"] = stop;
        var resp = await RequestAsync(Wire.Op("Cache", "LRange", body), database, cancellationToken).ConfigureAwait(false);
        return ByteList(Wire.Json(resp), "values");
    }

    /// <summary>Number of elements (zero when the key is missing).</summary>
    public async Task<long> CacheLLenAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "LLen", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "length");
    }

    /// <summary>One element by index; negative counts from the end. Null when out of range.</summary>
    public async Task<byte[]?> CacheLIndexAsync(
        string ns, string key, long index, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["index"] = index;
        return Wire.CacheValue(await RequestAsync(Wire.Op("Cache", "LIndex", body), database, cancellationToken).ConfigureAwait(false));
    }

    // -- sets ------------------------------------------------------------------------------

    /// <summary>Add members. Returns how many were newly added.</summary>
    public async Task<long> CacheSAddAsync(
        string ns, string key, IEnumerable<byte[]> members,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["members"] = ByteArrays(members, nameof(members));
        var resp = await RequestAsync(Wire.Op("Cache", "SAdd", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "added");
    }

    /// <summary>Remove members. Returns how many were present.</summary>
    public async Task<long> CacheSRemAsync(
        string ns, string key, IEnumerable<byte[]> members,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["members"] = ByteArrays(members, nameof(members));
        var resp = await RequestAsync(Wire.Op("Cache", "SRem", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "removed");
    }

    public async Task<bool> CacheSIsMemberAsync(
        string ns, string key, byte[] member, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["member"] = Wire.ByteArray(Wire.RequireNotNull(member, nameof(member)));
        var resp = await RequestAsync(Wire.Op("Cache", "SIsMember", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "is_member");
    }

    /// <summary>Number of members (zero when the key is missing).</summary>
    public async Task<long> CacheSCardAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "SCard", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "cardinality");
    }

    /// <summary>Every member, in ascending byte order.</summary>
    public async Task<IReadOnlyList<byte[]>> CacheSMembersAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "SMembers", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return ByteList(Wire.Json(resp), "members");
    }

    // -- hashes ----------------------------------------------------------------------------

    /// <summary>Set fields. Returns how many were newly created (as opposed to overwritten).</summary>
    public async Task<long> CacheHSetAsync(
        string ns, string key, IEnumerable<KeyValuePair<byte[], byte[]>> entries,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["entries"] = PairArray(entries, nameof(entries));
        var resp = await RequestAsync(Wire.Op("Cache", "HSet", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "created");
    }

    /// <summary>Set string fields, encoded UTF-8.</summary>
    public Task<long> CacheHSetTextAsync(
        string ns, string key, IReadOnlyDictionary<string, string> entries,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var pairs = new List<KeyValuePair<byte[], byte[]>>();
        foreach (var kv in Wire.RequireNotNull(entries, nameof(entries)))
            pairs.Add(new(Encoding.UTF8.GetBytes(kv.Key), Encoding.UTF8.GetBytes(kv.Value)));
        return CacheHSetAsync(ns, key, pairs, database, cancellationToken);
    }

    /// <summary>One field's value, or null when the field or key is absent.</summary>
    public async Task<byte[]?> CacheHGetAsync(
        string ns, string key, byte[] field, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["field"] = Wire.ByteArray(Wire.RequireNotNull(field, nameof(field)));
        return Wire.CacheValue(await RequestAsync(Wire.Op("Cache", "HGet", body), database, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Delete fields. Returns how many were present.</summary>
    public async Task<long> CacheHDelAsync(
        string ns, string key, IEnumerable<byte[]> fields,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["fields"] = ByteArrays(fields, nameof(fields));
        var resp = await RequestAsync(Wire.Op("Cache", "HDel", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "deleted");
    }

    /// <summary>Every field/value pair, in ascending field order. Returned as a list of
    /// pairs rather than a dictionary because hash fields are arbitrary bytes and need
    /// not be valid UTF-8 — so they cannot all be dictionary keys.</summary>
    public async Task<IReadOnlyList<KeyValuePair<byte[], byte[]>>> CacheHGetAllAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "HGetAll", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        var pairs = new List<KeyValuePair<byte[], byte[]>>();
        foreach (var el in Wire.Items(Wire.Json(resp), "entries"))
        {
            if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 2)
                throw new ProtocolException("expected each hash entry to be a [field, value] pair");
            pairs.Add(new(Wire.Bytes(el[0]), Wire.Bytes(el[1])));
        }
        return pairs;
    }

    public async Task<bool> CacheHExistsAsync(
        string ns, string key, byte[] field, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["field"] = Wire.ByteArray(Wire.RequireNotNull(field, nameof(field)));
        var resp = await RequestAsync(Wire.Op("Cache", "HExists", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "exists");
    }

    /// <summary>Number of fields (zero when the key is missing).</summary>
    public async Task<long> CacheHLenAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "HLen", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "length");
    }

    // -- streams ---------------------------------------------------------------------------
    //
    // Append-only logs. Each entry carries a strictly increasing `<millis>-<seq>` id;
    // that ordering is the point, so XAdd refuses a caller id that is not greater than
    // the last. Consumer groups and blocking reads are out of scope in V1 and are
    // refused by name.

    /// <summary>Append an entry, returning the assigned id.</summary>
    /// <param name="id">null or <c>"*"</c> to auto-generate; <c>"&lt;ms&gt;"</c> or
    /// <c>"&lt;ms&gt;-*"</c> to fix the millisecond; <c>"&lt;ms&gt;-&lt;seq&gt;"</c> for an
    /// exact id. A non-increasing id is an error.</param>
    public async Task<string> CacheXAddAsync(
        string ns, string key, IEnumerable<KeyValuePair<byte[], byte[]>> fields, string? id = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["id"] = id;
        body["fields"] = PairArray(fields, nameof(fields));
        var resp = await RequestAsync(Wire.Op("Cache", "XAdd", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Str(Wire.Json(resp), "id");
    }

    /// <summary>Append an entry whose fields are strings, encoded UTF-8.</summary>
    public Task<string> CacheXAddTextAsync(
        string ns, string key, IReadOnlyDictionary<string, string> fields, string? id = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var pairs = new List<KeyValuePair<byte[], byte[]>>();
        foreach (var kv in Wire.RequireNotNull(fields, nameof(fields)))
            pairs.Add(new(Encoding.UTF8.GetBytes(kv.Key), Encoding.UTF8.GetBytes(kv.Value)));
        return CacheXAddAsync(ns, key, pairs, id, database, cancellationToken);
    }

    /// <summary>Number of entries (zero when the key is missing).</summary>
    public async Task<long> CacheXLenAsync(
        string ns, string key, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.Op("Cache", "XLen", KeyBody(ns, key)), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "length");
    }

    /// <summary>Entries whose id falls in the inclusive range. <c>-</c> and <c>+</c> are
    /// the min/max ids; a bare <c>&lt;ms&gt;</c> spans that whole millisecond.</summary>
    public async Task<IReadOnlyList<StreamEntry>> CacheXRangeAsync(
        string ns, string key, string start = "-", string end = "+", int? count = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["start"] = Wire.Require(start, nameof(start));
        body["end"] = Wire.Require(end, nameof(end));
        body["count"] = count;
        var resp = await RequestAsync(Wire.Op("Cache", "XRange", body), database, cancellationToken).ConfigureAwait(false);
        return Entries(Wire.Json(resp));
    }

    /// <summary>Entries strictly newer than <paramref name="after"/> — the non-blocking
    /// poll primitive. Pass <c>"$"</c> for "only new entries". This read never blocks.</summary>
    public async Task<IReadOnlyList<StreamEntry>> CacheXReadAsync(
        string ns, string key, string after = "0-0", int? count = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["after"] = Wire.Require(after, nameof(after));
        body["count"] = count;
        var resp = await RequestAsync(Wire.Op("Cache", "XRead", body), database, cancellationToken).ConfigureAwait(false);
        return Entries(Wire.Json(resp));
    }

    /// <summary>Delete entries by exact id. Returns how many were present.</summary>
    public async Task<long> CacheXDelAsync(
        string ns, string key, IEnumerable<string> ids,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var arr = new JsonArray();
        foreach (var id in Wire.RequireNotNull(ids, nameof(ids))) arr.Add(id);
        var body = KeyBody(ns, key);
        body["ids"] = arr;
        var resp = await RequestAsync(Wire.Op("Cache", "XDel", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "deleted");
    }

    /// <summary>Cap the stream by evicting the oldest entries. Returns how many were evicted.</summary>
    public async Task<long> CacheXTrimAsync(
        string ns, string key, int maxLen, string database = "main", CancellationToken cancellationToken = default)
    {
        if (maxLen < 0) throw new ArgumentOutOfRangeException(nameof(maxLen), "maxLen must not be negative");
        var body = KeyBody(ns, key);
        body["max_len"] = maxLen;
        var resp = await RequestAsync(Wire.Op("Cache", "XTrim", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "trimmed");
    }

    // -- cache geospatial (added in 1.0) -----------------------------------------------
    //
    // A geo set is an ordinary sorted set keyed by position, so the sorted-set methods
    // work on it too.

    /// <summary>Add or move members in the geo set.</summary>
    public async Task<GeoAddResult> CacheGeoAddAsync(
        string ns, string key, IEnumerable<GeoMember> members,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var arr = new JsonArray();
        foreach (var m in Wire.RequireNotNull(members, nameof(members)))
            arr.Add(new JsonObject
            {
                ["member"] = Wire.ByteArray(Wire.RequireNotNull(m.Member, "member")),
                ["lon"] = m.Longitude,
                ["lat"] = m.Latitude,
            });
        if (arr.Count == 0) throw new ArgumentException("members must not be empty", nameof(members));
        var body = KeyBody(ns, key);
        body["members"] = arr;
        var resp = await RequestAsync(Wire.Op("Cache", "GeoAdd", body), database, cancellationToken).ConfigureAwait(false);
        return GeoAddResult.Parse(Wire.Json(resp));
    }

    /// <summary>Each member's position in order, null where the member is not in the set.</summary>
    public async Task<IReadOnlyList<GeoPosition?>> CacheGeoPositionsAsync(
        string ns, string key, IEnumerable<byte[]> members,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["members"] = ByteArrays(members, nameof(members));
        var resp = await RequestAsync(Wire.Op("Cache", "GeoPos", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GeoPosition?>();
        foreach (var el in Wire.Items(Wire.Json(resp), "positions"))
        {
            list.Add(el.ValueKind == JsonValueKind.Null
                ? null
                : new GeoPosition(Wire.Dbl(el, "lon"), Wire.Dbl(el, "lat")));
        }
        return list;
    }

    /// <summary>The distance in metres between two members, or null when either is absent.</summary>
    public async Task<double?> CacheGeoDistanceAsync(
        string ns, string key, byte[] from, byte[] to,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["from"] = Wire.ByteArray(Wire.RequireNotNull(from, nameof(from)));
        body["to"] = Wire.ByteArray(Wire.RequireNotNull(to, nameof(to)));
        var resp = await RequestAsync(Wire.Op("Cache", "GeoDist", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.OptDbl(Wire.Json(resp), "distance_m");
    }

    /// <summary>The members within <paramref name="within"/> around <paramref name="from"/>,
    /// nearest-first unless <paramref name="farthestFirst"/> is set. <paramref name="limit"/>
    /// caps the count (null or non-positive means no limit).</summary>
    public async Task<IReadOnlyList<GeoHit>> CacheGeoSearchAsync(
        string ns, string key, GeoCenter from, GeoShape within,
        bool farthestFirst = false, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["from"] = Wire.RequireNotNull(from, nameof(from)).ToWire();
        body["within"] = Wire.RequireNotNull(within, nameof(within)).ToWire();
        body["farthest_first"] = farthestFirst;
        body["limit"] = (limit.HasValue && limit.Value > 0) ? limit.Value : (int?)null;
        var resp = await RequestAsync(Wire.Op("Cache", "GeoSearch", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GeoHit>();
        foreach (var el in Wire.Items(Wire.Json(resp), "members"))
            list.Add(new GeoHit(Wire.Bytes(el.GetProperty("member")), Wire.Dbl(el, "distance_m"), Wire.Dbl(el, "lon"), Wire.Dbl(el, "lat")));
        return list;
    }

    // -- cache stream consumer groups (added in 1.0) -----------------------------------

    /// <summary>Create a consumer group reading from <paramref name="start"/>: an id,
    /// <c>"0"</c> for the whole stream, or <c>"$"</c> for only entries added after now.</summary>
    public async Task<StreamGroupCreated> CacheStreamGroupCreateAsync(
        string ns, string key, string group, string start = "$",
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["group"] = Wire.Require(group, nameof(group));
        body["start"] = Wire.Require(start, nameof(start));
        var resp = await RequestAsync(Wire.Op("Cache", "XGroupCreate", body), database, cancellationToken).ConfigureAwait(false);
        return StreamGroupCreated.Parse(Wire.Json(resp));
    }

    /// <summary>Deliver entries not yet handed to this group to <paramref name="consumer"/>;
    /// they stay pending until acknowledged with <see cref="CacheStreamAckAsync"/>.
    /// <paramref name="count"/> caps how many are returned (null or non-positive means the
    /// server default).</summary>
    public async Task<IReadOnlyList<StreamEntry>> CacheStreamReadGroupAsync(
        string ns, string key, string group, string consumer, int? count = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["group"] = Wire.Require(group, nameof(group));
        body["consumer"] = Wire.Require(consumer, nameof(consumer));
        body["count"] = (count.HasValue && count.Value > 0) ? count.Value : (int?)null;
        var resp = await RequestAsync(Wire.Op("Cache", "XReadGroup", body), database, cancellationToken).ConfigureAwait(false);
        return Entries(Wire.Json(resp));
    }

    /// <summary>Acknowledge delivered entries, removing them from the group's pending set,
    /// and return how many were acknowledged.</summary>
    public async Task<long> CacheStreamAckAsync(
        string ns, string key, string group, IEnumerable<string> ids,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var arr = new JsonArray();
        foreach (var id in Wire.RequireNotNull(ids, nameof(ids))) arr.Add(Wire.Require(id, "id"));
        if (arr.Count == 0) throw new ArgumentException("ids must not be empty", nameof(ids));
        var body = KeyBody(ns, key);
        body["group"] = Wire.Require(group, nameof(group));
        body["ids"] = arr;
        var resp = await RequestAsync(Wire.Op("Cache", "XAck", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "acknowledged");
    }

    /// <summary>The group's pending entries: each id, the consumer holding it, and its
    /// delivery count.</summary>
    public async Task<StreamPending> CacheStreamPendingAsync(
        string ns, string key, string group,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = KeyBody(ns, key);
        body["group"] = Wire.Require(group, nameof(group));
        var resp = await RequestAsync(Wire.Op("Cache", "XPending", body), database, cancellationToken).ConfigureAwait(false);
        return StreamPending.Parse(Wire.Json(resp));
    }

    // -- added for server 0.1.0-rc.3 ---------------------------------------------------
    //
    // An older server answers each of these with an error naming the unknown operation.

    /// <summary>Write a value that answers as fresh for freshMs milliseconds and as stale after that, until
    /// its TTL (if any) ends. Returns the instant, in Unix milliseconds, until which the value is
    /// fresh.</summary>
    public async Task<long> CacheSetFreshAsync(
        string ns, string key, byte[] value, long freshMs, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["value"] = Wire.ByteArray(Wire.RequireNotNull(value, nameof(value))),
            ["fresh_ms"] = freshMs,
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SetFresh", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "freshUntilMs");
    }

    /// <summary>Read with stale-while-revalidate and stampede protection. The state is fresh, stale (with
    /// refresh set for the one caller holding the refresh lease), missing (a cached absence) or
    /// miss (with lease set for the one caller that should compute the value).</summary>
    public async Task<CacheFreshRead> CacheGetFreshAsync(
        string ns, string key, string owner, long leaseMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["owner"] = Wire.Require(owner, nameof(owner)),
            ["lease_ms"] = leaseMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "GetFresh", body), database, cancellationToken).ConfigureAwait(false);
        return CacheFreshRead.Parse(Wire.Json(resp));
    }

    /// <summary>Negative caching: remember for ttlMs milliseconds that the source has no value for the key.</summary>
    public Task<Response> CacheSetMissingAsync(
        string ns, string key, long ttlMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["ttl_ms"] = ttlMs,
        };
        return RequestAsync(Wire.Op("Cache", "SetMissing", body), database, cancellationToken);
    }

    /// <summary>Cache warming: write the entries that are not already cached, leaving live values alone.</summary>
    public async Task<CacheWarmResult> CacheWarmAsync(
        string ns, IEnumerable<CacheEntry> entries, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["entries"] = Wire.Array(entries, x => x.ToWire(), nameof(entries)),
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Warm", body), database, cancellationToken).ConfigureAwait(false);
        return CacheWarmResult.Parse(Wire.Json(resp));
    }

    /// <summary>Read many values in one request. Answers positionally, one result per requested key, with an
    /// absent value where the key is missing or expired. One round trip, not a snapshot.</summary>
    public async Task<IReadOnlyList<byte[]?>> CacheMGetAsync(
        string ns, IEnumerable<string> keys,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "MGet", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.CacheValues(resp);
    }

    /// <summary>Write many values in one request, all with the same optional TTL, as one batch. A repeated
    /// key is refused. Returns how many values were written.</summary>
    public async Task<long> CacheMSetAsync(
        string ns, IEnumerable<CacheEntry> entries, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["entries"] = Wire.Array(entries, x => x.ToWire(), nameof(entries)),
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "MSet", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "set");
    }

    /// <summary>Write a value under a condition, with explicit control over the TTL: the general form of Set
    /// and SetNx. Returns false when the condition was not met, which is not a failure.</summary>
    public async Task<bool> CacheSetIfAsync(
        string ns, string key, byte[] value, CacheSetCondition condition, CacheExpiry expiry,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["value"] = Wire.ByteArray(Wire.RequireNotNull(value, nameof(value))),
            ["condition"] = condition.Wire(),
            ["expiry"] = Wire.RequireNotNull(expiry, nameof(expiry)).ToWire(),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SetIf", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "set");
    }

    /// <summary>Add scored members to a sorted set, or re-score ones already there. A NaN score is refused.</summary>
    public async Task<CacheZAddResult> CacheZAddAsync(
        string ns, string key, IEnumerable<ScoredMember> members,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["members"] = Wire.Array(members, x => x.ToWire(), nameof(members)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZAdd", body), database, cancellationToken).ConfigureAwait(false);
        return CacheZAddResult.Parse(Wire.Json(resp));
    }

    /// <summary>Remove members from a sorted set. Returns how many were present.</summary>
    public async Task<long> CacheZRemAsync(
        string ns, string key, IEnumerable<byte[]> members,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["members"] = ByteArrays(members, nameof(members)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZRem", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "removed");
    }

    /// <summary>The score of one member, or absent when it is not in the set.</summary>
    public async Task<double?> CacheZScoreAsync(
        string ns, string key, byte[] member,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["member"] = Wire.ByteArray(Wire.RequireNotNull(member, nameof(member))),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZScore", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.OptDbl(Wire.Json(resp), "score");
    }

    /// <summary>How many members the sorted set holds.</summary>
    public async Task<long> CacheZCardAsync(
        string ns, string key,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZCard", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "cardinality");
    }

    /// <summary>A member's position in the ordering, or absent when it is not in the set. With rev, counting
    /// starts from the high-scoring end.</summary>
    public async Task<long?> CacheZRankAsync(
        string ns, string key, byte[] member, bool rev,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["member"] = Wire.ByteArray(Wire.RequireNotNull(member, nameof(member))),
            ["rev"] = rev,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZRank", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.OptNum(Wire.Json(resp), "rank");
    }

    /// <summary>Members by rank, start to stop inclusive. Negative indices count from the end, so 0 to -1 is
    /// the whole set. Each member carries its score only when withScores is set.</summary>
    public async Task<IReadOnlyList<CacheZMember>> CacheZRangeAsync(
        string ns, string key, long start, long stop, bool rev, bool withScores,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["start"] = start,
            ["stop"] = stop,
            ["rev"] = rev,
            ["with_scores"] = withScores,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZRange", body), database, cancellationToken).ConfigureAwait(false);
        return CacheZMember.ParseList(Wire.Json(resp));
    }

    /// <summary>Members by score, between two bounds. The limit offset and count are applied after the range
    /// is selected; give both or neither.</summary>
    public async Task<IReadOnlyList<CacheZMember>> CacheZRangeByScoreAsync(
        string ns, string key, ScoreBound min, ScoreBound max, bool rev, bool withScores,
        long? limitOffset = null, long? limitCount = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["min"] = min.ToWire(),
            ["max"] = max.ToWire(),
            ["rev"] = rev,
            ["with_scores"] = withScores,
            ["limit"] = Wire.Pair(limitOffset, limitCount, "limit"),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZRangeByScore", body), database, cancellationToken).ConfigureAwait(false);
        return CacheZMember.ParseList(Wire.Json(resp));
    }

    /// <summary>Add by to a member's score, creating the member at by when it is absent. Returns the
    /// resulting score.</summary>
    public async Task<double> CacheZIncrByAsync(
        string ns, string key, byte[] member, double by,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["member"] = Wire.ByteArray(Wire.RequireNotNull(member, nameof(member))),
            ["by"] = by,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ZIncrBy", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Dbl(Wire.Json(resp), "score");
    }

    /// <summary>Take a lease on a lock, or refresh one already held by owner. The fencing token strictly
    /// increases with every acquisition and is never reused; acquiring a lock you already hold
    /// returns the same token with a refreshed lease.</summary>
    public async Task<CacheLock> CacheLockAcquireAsync(
        string ns, string key, string owner, long ttlMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["owner"] = Wire.Require(owner, nameof(owner)),
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "LockAcquire", body), database, cancellationToken).ConfigureAwait(false);
        return CacheLock.Parse(Wire.Json(resp));
    }

    /// <summary>Extend a lease the caller still holds. Refused once the lease has lapsed, even if nobody
    /// else has taken the lock.</summary>
    public async Task<CacheLockRenewal> CacheLockRenewAsync(
        string ns, string key, string owner, long ttlMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["owner"] = Wire.Require(owner, nameof(owner)),
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "LockRenew", body), database, cancellationToken).ConfigureAwait(false);
        return CacheLockRenewal.Parse(Wire.Json(resp));
    }

    /// <summary>Give up a lock. Only the current, live holder can release; returns whether this call
    /// released it.</summary>
    public async Task<bool> CacheLockReleaseAsync(
        string ns, string key, string owner,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["owner"] = Wire.Require(owner, nameof(owner)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "LockRelease", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "released");
    }

    /// <summary>Set one bit of a string value, growing it with zero bytes if needed. Bits are numbered from
    /// the most significant bit of byte 0. Returns the bit's previous value.</summary>
    public async Task<bool> CacheSetBitAsync(
        string ns, string key, long offset, bool value,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["offset"] = offset,
            ["value"] = value,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SetBit", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "previous") != 0;
    }

    /// <summary>Read one bit. Past the end of the value, and on a missing key, every bit is 0.</summary>
    public async Task<bool> CacheGetBitAsync(
        string ns, string key, long offset,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["offset"] = offset,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "GetBit", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "bit") != 0;
    }

    /// <summary>Count the set bits, optionally within a byte range (not a bit range) with signed indices;
    /// give both ends or neither.</summary>
    public async Task<long> CacheBitCountAsync(
        string ns, string key, long? rangeStart = null, long? rangeEnd = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["range"] = Wire.Pair(rangeStart, rangeEnd, "range"),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "BitCount", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "count");
    }

    /// <summary>The position of the first bit equal to bit, optionally within a byte range, or -1 when there
    /// is none.</summary>
    public async Task<long> CacheBitPosAsync(
        string ns, string key, bool bit, long? rangeStart = null, long? rangeEnd = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["bit"] = bit,
            ["range"] = Wire.Pair(rangeStart, rangeEnd, "range"),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "BitPos", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "position");
    }

    /// <summary>Combine several values bitwise and store the result at dest. Shorter sources are zero-padded
    /// to the longest. Returns the result's size in bytes.</summary>
    public async Task<long> CacheBitOpAsync(
        string ns, CacheBitOp op, string dest, IEnumerable<string> keys,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["op"] = op.Wire(),
            ["dest"] = Wire.Require(dest, nameof(dest)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "BitOp", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "length");
    }

    /// <summary>Add elements to a HyperLogLog, creating it when absent. Returns whether the estimate may
    /// have moved.</summary>
    public async Task<bool> CachePfAddAsync(
        string ns, string key, IEnumerable<byte[]> elements,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["elements"] = ByteArrays(elements, nameof(elements)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "PfAdd", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "changed");
    }

    /// <summary>Estimated number of distinct elements. With several keys, the estimate is of their union,
    /// computed without modifying any of them.</summary>
    public async Task<long> CachePfCountAsync(
        string ns, IEnumerable<string> keys,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "PfCount", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "count");
    }

    /// <summary>Merge several HyperLogLogs into dest, which is included as a source when it already exists.</summary>
    public Task<Response> CachePfMergeAsync(
        string ns, string dest, IEnumerable<string> sources,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["dest"] = Wire.Require(dest, nameof(dest)),
            ["sources"] = Wire.StringArray(sources, nameof(sources)),
        };
        return RequestAsync(Wire.Op("Cache", "PfMerge", body), database, cancellationToken);
    }

    /// <summary>Atomically pop an element from one end of source and push it onto one end of destination.
    /// Returns the element, or absent when source is empty. The two keys may be the same, which
    /// rotates the list.</summary>
    public async Task<byte[]?> CacheLMoveAsync(
        string ns, string source, string destination, CacheListEnd from, CacheListEnd to,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["source"] = Wire.Require(source, nameof(source)),
            ["destination"] = Wire.Require(destination, nameof(destination)),
            ["from"] = from.Wire(),
            ["to"] = to.Wire(),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "LMove", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.CacheValue(resp);
    }

    /// <summary>Set the absolute instant an existing live key dies, in Unix epoch milliseconds. A deadline
    /// already passed deletes the key; a missing or expired key is not created.</summary>
    public async Task<CacheExpireAtResult> CacheExpireAtAsync(
        string ns, string key, long atMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["at_ms"] = atMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ExpireAt", body), database, cancellationToken).ConfigureAwait(false);
        return CacheExpireAtResult.Parse(Wire.Json(resp));
    }

    /// <summary>What this node's cache is doing: lookup hits and misses, the memory budget and the eviction
    /// policy. Node-wide, not per database. Returned as the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> CacheStatsAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Cache", "Stats"), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Delete every cache key in this database, across every namespace. Returns how many keys were
    /// removed.</summary>
    public async Task<long> CacheFlushDatabaseAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Cache", "FlushDatabase"), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "cleared");
    }

    /// <summary>Concatenate bytes onto what a key already holds and return the new length. A missing key is
    /// created; an existing key keeps its expiry.</summary>
    public async Task<long> CacheAppendAsync(
        string ns, string key, byte[] value,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["value"] = Wire.ByteArray(Wire.RequireNotNull(value, nameof(value))),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Append", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "length");
    }

    /// <summary>Write only if the key still holds what the caller last read. An absent expected requires the
    /// key to be absent, and an absent value deletes it. On a mismatch nothing is written and the
    /// result carries the value actually present when it is valid UTF-8.</summary>
    public async Task<CacheSwapResult> CacheCompareAndSwapAsync(
        string ns, string key, byte[]? expected, byte[]? value, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["expected"] = expected is null ? null : Wire.ByteArray(expected),
            ["value"] = value is null ? null : Wire.ByteArray(value),
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "CompareAndSwap", body), database, cancellationToken).ConfigureAwait(false);
        return CacheSwapResult.Parse(Wire.Json(resp));
    }

    /// <summary>Read a key and delete it in one atomic step. Returns the value that was removed, or absent.</summary>
    public async Task<byte[]?> CacheGetDelAsync(
        string ns, string key,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "GetDel", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.CacheValue(resp);
    }

    /// <summary>Write a value and return the one it replaced, atomically. Any TTL on the old value is
    /// dropped; pass ttlMs to set one.</summary>
    public async Task<byte[]?> CacheGetSetAsync(
        string ns, string key, byte[] value, long? ttlMs = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["value"] = Wire.ByteArray(Wire.RequireNotNull(value, nameof(value))),
            ["ttl_ms"] = ttlMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "GetSet", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.CacheValue(resp);
    }

    /// <summary>Read a key and change its expiry in the same atomic step. The value itself is never
    /// modified.</summary>
    public async Task<byte[]?> CacheGetExAsync(
        string ns, string key, CacheExpiry expiry,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["expiry"] = Wire.RequireNotNull(expiry, nameof(expiry)).ToWire(),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "GetEx", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.CacheValue(resp);
    }

    /// <summary>Keep only the inclusive index range of a list, dropping everything outside it. Negative
    /// indices count from the end; a range selecting nothing deletes the key.</summary>
    public async Task<CacheTrimResult> CacheLTrimAsync(
        string ns, string key, long start, long stop,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["start"] = start,
            ["stop"] = stop,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "LTrim", body), database, cancellationToken).ConfigureAwait(false);
        return CacheTrimResult.Parse(Wire.Json(resp));
    }

    /// <summary>Every member of every named set, without duplicates. A missing key is the empty set.</summary>
    public async Task<IReadOnlyList<byte[]>> CacheSUnionAsync(
        string ns, IEnumerable<string> keys,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SUnion", body), database, cancellationToken).ConfigureAwait(false);
        return ByteList(Wire.Json(resp), "members");
    }

    /// <summary>The members present in every named set. A missing key is the empty set, so the intersection
    /// is then empty.</summary>
    public async Task<IReadOnlyList<byte[]>> CacheSInterAsync(
        string ns, IEnumerable<string> keys,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SInter", body), database, cancellationToken).ConfigureAwait(false);
        return ByteList(Wire.Json(resp), "members");
    }

    /// <summary>The members of the first set that are in none of the rest.</summary>
    public async Task<IReadOnlyList<byte[]>> CacheSDiffAsync(
        string ns, IEnumerable<string> keys,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SDiff", body), database, cancellationToken).ConfigureAwait(false);
        return ByteList(Wire.Json(resp), "members");
    }

    /// <summary>Random members of a set, without removing them. An absent count gives at most one member, a
    /// positive count up to that many distinct members, and a negative count exactly that many with
    /// repeats allowed.</summary>
    public async Task<IReadOnlyList<byte[]>> CacheSRandMemberAsync(
        string ns, string key, long? count = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["count"] = count,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SRandMember", body), database, cancellationToken).ConfigureAwait(false);
        return ByteList(Wire.Json(resp), "members");
    }

    /// <summary>Add by to one hash field, atomically, and return the new value. A missing field starts at
    /// zero.</summary>
    public async Task<long> CacheHIncrByAsync(
        string ns, string key, byte[] field, long by,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["key"] = Wire.Require(key, nameof(key)),
            ["field"] = Wire.ByteArray(Wire.RequireNotNull(field, nameof(field))),
            ["by"] = by,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "HIncrBy", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "value");
    }

    /// <summary>Run commands in order in one round trip, each exactly as if it had been sent alone. A
    /// failing command does not stop the rest; each has its own result.</summary>
    public async Task<IReadOnlyList<CacheOpResult>> CachePipelineAsync(
        IEnumerable<CacheCommand> ops,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["ops"] = Wire.Array(ops, x => x.ToWire(), nameof(ops)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Pipeline", body), database, cancellationToken).ConfigureAwait(false);
        return CacheOpResult.ParseList(Wire.Json(resp));
    }

    /// <summary>Run commands in order holding the cache write lock throughout, so no other writer
    /// interleaves. Every command is checked before any runs; after that there is no rollback, and
    /// a command that fails is reported while the rest still run.</summary>
    public async Task<IReadOnlyList<CacheOpResult>> CacheTransactionAsync(
        IEnumerable<CacheCommand> ops,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["ops"] = Wire.Array(ops, x => x.ToWire(), nameof(ops)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Transaction", body), database, cancellationToken).ConfigureAwait(false);
        return CacheOpResult.ParseList(Wire.Json(resp));
    }

    /// <summary>Store a script: commands run as one transaction, in which any string or value written $1, $2
    /// and so on is replaced by that argument at run time. Loading the same name again replaces it.
    /// Returns how many commands the script holds.</summary>
    public async Task<long> CacheScriptLoadAsync(
        string name, IEnumerable<CacheCommand> ops,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["name"] = Wire.Require(name, nameof(name)),
            ["ops"] = Wire.Array(ops, x => x.ToWire(), nameof(ops)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ScriptLoad", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "ops");
    }

    /// <summary>Run a stored script with the given arguments as one transaction.</summary>
    public async Task<IReadOnlyList<CacheOpResult>> CacheScriptRunAsync(
        string name, IEnumerable<string>? args = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["name"] = Wire.Require(name, nameof(name)),
            ["args"] = Wire.StringArray(args, nameof(args)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "ScriptRun", body), database, cancellationToken).ConfigureAwait(false);
        return CacheOpResult.ParseList(Wire.Json(resp));
    }

    /// <summary>The most frequently addressed keys on this node since it started, with estimated counts. The
    /// server refuses this unless its cache hot_keys setting is above zero. Returned as the
    /// server's own JSON, undecoded.</summary>
    public async Task<JsonElement> CacheHotKeysAsync(
        int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "HotKeys", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Json(resp);
    }

    /// <summary>Delete every expired cache key in this database now, rather than leaving it to compaction.
    /// Returns how many were purged.</summary>
    public async Task<long> CachePurgeExpiredAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Cache", "PurgeExpired"), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "purged");
    }

    /// <summary>Pop the head of the first non-empty list among keys, waiting up to timeoutMs milliseconds
    /// for one to receive an element. Absent when the wait ran out. A connection read timeout must
    /// be longer than the wait.</summary>
    public async Task<CachePopped?> CacheBLPopAsync(
        string ns, IEnumerable<string> keys, long timeoutMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
            ["timeout_ms"] = timeoutMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "BLPop", body), database, cancellationToken).ConfigureAwait(false);
        return CachePopped.Parse(Wire.CacheValues(resp));
    }

    /// <summary>Pop the tail of the first non-empty list among keys, waiting up to timeoutMs milliseconds
    /// for one to receive an element. Absent when the wait ran out. A connection read timeout must
    /// be longer than the wait.</summary>
    public async Task<CachePopped?> CacheBRPopAsync(
        string ns, IEnumerable<string> keys, long timeoutMs,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["keys"] = Wire.StringArray(keys, nameof(keys)),
            ["timeout_ms"] = timeoutMs,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "BRPop", body), database, cancellationToken).ConfigureAwait(false);
        return CachePopped.Parse(Wire.CacheValues(resp));
    }

    /// <summary>Cap a namespace at maxKeys live keys and maxBytes of values. A write that would pass either
    /// is refused. Both absent removes the limit.</summary>
    public async Task<CacheNamespaceLimit> CacheSetNamespaceLimitAsync(
        string ns, long? maxKeys = null, long? maxBytes = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
            ["max_keys"] = maxKeys,
            ["max_bytes"] = maxBytes,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "SetNamespaceLimit", body), database, cancellationToken).ConfigureAwait(false);
        return CacheNamespaceLimit.Parse(Wire.Json(resp));
    }

    /// <summary>A namespace's limit and what it holds now.</summary>
    public async Task<CacheNamespaceLimit> CacheGetNamespaceLimitAsync(
        string ns,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["namespace"] = Wire.Require(ns, nameof(ns)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "GetNamespaceLimit", body), database, cancellationToken).ConfigureAwait(false);
        return CacheNamespaceLimit.Parse(Wire.Json(resp));
    }

    /// <summary>Append a message to a channel (Pub/Sub). Returns the id the message was given.</summary>
    public async Task<long> CachePublishAsync(
        string channel, string message,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["channel"] = Wire.Require(channel, nameof(channel)),
            ["message"] = Wire.Require(message, nameof(message)),
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Publish", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "id");
    }

    /// <summary>The messages after id after on the given channels. A trailing * in a channel name is a
    /// pattern; the __keyspace__ and __keyevent__ prefixes turn keyspace notifications on while
    /// polled.</summary>
    public async Task<CachePollResult> CachePollAsync(
        IEnumerable<string> channels, long after = 0, int limit = 100,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["channels"] = Wire.StringArray(channels, nameof(channels)),
            ["after"] = after,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Cache", "Poll", body), database, cancellationToken).ConfigureAwait(false);
        return CachePollResult.Parse(Wire.Json(resp));
    }

    // -- shared helpers --------------------------------------------------------------------

    private static JsonObject KeyBody(string ns, string key) => new()
    {
        ["namespace"] = Wire.Require(ns, "namespace"),
        ["key"] = Wire.Require(key, "key"),
    };

    private static JsonArray ByteArrays(IEnumerable<byte[]> values, string name)
    {
        var arr = new JsonArray();
        foreach (var v in Wire.RequireNotNull(values, name))
            arr.Add(Wire.ByteArray(v ?? throw new ArgumentException($"{name} must not contain null", name)));
        if (arr.Count == 0) throw new ArgumentException($"{name} must not be empty", name);
        return arr;
    }

    private static JsonArray PairArray(IEnumerable<KeyValuePair<byte[], byte[]>> entries, string name)
    {
        var arr = new JsonArray();
        foreach (var kv in Wire.RequireNotNull(entries, name))
            arr.Add(new JsonArray(Wire.ByteArray(kv.Key), Wire.ByteArray(kv.Value)));
        if (arr.Count == 0) throw new ArgumentException($"{name} must not be empty", name);
        return arr;
    }

    private static IReadOnlyList<byte[]> ByteList(JsonElement json, string field)
    {
        var list = new List<byte[]>();
        foreach (var el in Wire.Items(json, field)) list.Add(Wire.Bytes(el));
        return list;
    }

    private static IReadOnlyList<StreamEntry> Entries(JsonElement json)
    {
        var list = new List<StreamEntry>();
        foreach (var el in Wire.Items(json, "entries"))
        {
            var fields = new List<KeyValuePair<byte[], byte[]>>();
            foreach (var pair in Wire.Items(el, "fields"))
            {
                if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2)
                    throw new ProtocolException("expected each stream field to be a [field, value] pair");
                fields.Add(new(Wire.Bytes(pair[0]), Wire.Bytes(pair[1])));
            }
            list.Add(new StreamEntry(Wire.Str(el, "id"), fields));
        }
        return list;
    }
}
