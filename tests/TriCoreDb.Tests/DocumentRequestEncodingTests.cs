using TriCoreDb.Tests.Support;

namespace TriCoreDb.Tests;

/// <summary>
/// The request each document method added for server 0.1.0-rc.3 puts on the wire, field for field.
/// The peer answers with a payload captured from a real server, so the same call also
/// proves the method can read what the server sends back.
/// </summary>
public class DocumentRequestEncodingTests
{
    [Fact]
    public async Task Replace_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"document":{"_id":"a","n":12},"id":"a","inserted":false,"replaced":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentReplaceAsync("s_collection", "s_id", new Dictionary<string, object?> { ["k"] = "v" }, upsert: true, returnDocument: ReturnDocument.Before, expectedVersion: 7L);
        peer.AssertSent("""{"Document":{"Replace":{"collection":"s_collection","id":"s_id","document":{"k":"v"},"upsert":true,"return":"Before","expected_version":7}}}""");
    }

    [Fact]
    public async Task Replace_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"document":{"_id":"a","n":12},"id":"a","inserted":false,"replaced":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentReplaceAsync("s_collection", "s_id", new Dictionary<string, object?> { ["k"] = "v" });
        peer.AssertSent("""{"Document":{"Replace":{"collection":"s_collection","id":"s_id","document":{"k":"v"},"upsert":false,"return":"None","expected_version":null}}}""");
    }

    [Fact]
    public async Task InsertMany_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"ids":["a","b","6d342854f347a969"],"inserted":3}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentInsertManyAsync("s_collection", new[] { new Dictionary<string, object?> { ["k"] = "v" }, new Dictionary<string, object?> { ["n"] = 2 } });
        peer.AssertSent("""{"Document":{"InsertMany":{"collection":"s_collection","documents":[{"k":"v"},{"n":2}]}}}""");
    }

    [Fact]
    public async Task DeleteMany_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"deleted":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentDeleteManyAsync("s_collection", DocumentFilter.Eq("city", "Pune"));
        peer.AssertSent("""{"Document":{"DeleteMany":{"collection":"s_collection","filter":{"Eq":{"field":"city","value":"Pune"}}}}}""");
    }

    [Fact]
    public async Task RenameCollection_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"documents":7,"from":"a","indexes":1,"renamed":true,"to":"b"}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentRenameCollectionAsync("s_collection", "s_to");
        peer.AssertSent("""{"Document":{"RenameCollection":{"collection":"s_collection","to":"s_to"}}}""");
    }

    [Fact]
    public async Task PurgeExpired_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"more":false,"purged":0}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentPurgeExpiredAsync("s_collection");
        peer.AssertSent("""{"Document":{"PurgeExpired":{"collection":"s_collection"}}}""");
    }

    [Fact]
    public async Task Explain_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"elapsed_us":121,"estimated_cost":1000,"estimated_rows":1000,"index":null,"index_used":false,"plan":"FindScan","rows_examined":5,"rows_returned":1,"scan_reason":"no index on field `city`","scan_source":"memory_index"}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentExplainAsync("s_collection", DocumentFilter.Eq("city", "Pune"), limit: 3, sort: new[] { new SortKey("n", true) }, skip: 3);
        peer.AssertSent("""{"Document":{"Explain":{"collection":"s_collection","filter":{"Eq":{"field":"city","value":"Pune"}},"limit":3,"sort":[{"field":"n","descending":true}],"skip":3}}}""");
    }

    [Fact]
    public async Task Explain_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"elapsed_us":121,"estimated_cost":1000,"estimated_rows":1000,"index":null,"index_used":false,"plan":"FindScan","rows_examined":5,"rows_returned":1,"scan_reason":"no index on field `city`","scan_source":"memory_index"}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentExplainAsync("s_collection", DocumentFilter.Eq("city", "Pune"));
        peer.AssertSent("""{"Document":{"Explain":{"collection":"s_collection","filter":{"Eq":{"field":"city","value":"Pune"}},"limit":null,"sort":[],"skip":null}}}""");
    }

    [Fact]
    public async Task BeginTransaction_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"serializable":false,"txn":"dtx-1-3"}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentBeginTransactionAsync(serializable: true);
        peer.AssertSent("""{"Document":{"BeginTransaction":{"serializable":true}}}""");
    }

    [Fact]
    public async Task BeginTransaction_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"serializable":false,"txn":"dtx-1-3"}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentBeginTransactionAsync();
        peer.AssertSent("""{"Document":{"BeginTransaction":{"serializable":false}}}""");
    }

    [Fact]
    public async Task CommitTransaction_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"committed":true,"writes":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentCommitTransactionAsync("tx-1");
        peer.AssertSent("""{"Document":"CommitTransaction"}""", txn: "tx-1");
    }

    [Fact]
    public async Task RollbackTransaction_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"rolled_back":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentRollbackTransactionAsync("tx-1");
        peer.AssertSent("""{"Document":"RollbackTransaction"}""", txn: "tx-1");
    }

    [Fact]
    public async Task RebuildIndex_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"documents":4,"entries":4,"rebuilt":"by_n"}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentRebuildIndexAsync("s_collection", "s_index_name");
        peer.AssertSent("""{"Document":{"RebuildIndex":{"collection":"s_collection","index_name":"s_index_name"}}}""");
    }

    [Fact]
    public async Task SetCollectionOptions_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"documents_checked":4,"updated":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentSetCollectionOptionsAsync("s_collection", new CollectionOptions(new Dictionary<string, object?> { ["required"] = new[] { "n" } }, new Dictionary<string, object?> { ["k"] = "v" }, true));
        peer.AssertSent("""{"Document":{"SetCollectionOptions":{"collection":"s_collection","options":{"schema":{"required":["n"]},"defaults":{"k":"v"},"versioned":true}}}}""");
    }

    [Fact]
    public async Task GetCollectionOptions_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"collection":"c","options":{"defaults":{"tier":"free"},"schema":{"additional_fields":true,"fields":{"n":{"minimum":0.0,"type":"number"}},"required":["n"]},"versioned":true}}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentGetCollectionOptionsAsync("s_collection");
        peer.AssertSent("""{"Document":{"GetCollectionOptions":{"collection":"s_collection"}}}""");
    }

    [Fact]
    public async Task BulkWrite_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"deleted":1,"inserted":2,"inserted_ids":["k1","ddf70967be50e053"],"replaced":0,"updated":1,"upserted":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.DocumentBulkWriteAsync("s_collection", new[] { BulkOp.Insert(new Dictionary<string, object?> { ["k"] = "v" }, "a"), BulkOp.UpdateOne("a", DocumentUpdate.Set("n", 5), true, 7), BulkOp.Replace("a", new Dictionary<string, object?> { ["k"] = "v" }), BulkOp.Delete("a") });
        peer.AssertSent("""{"Document":{"BulkWrite":{"collection":"s_collection","ops":[{"Insert":{"id":"a","document":{"k":"v"}}},{"UpdateOne":{"id":"a","update":{"set":{"n":5}},"upsert":true,"expected_version":7}},{"Replace":{"id":"a","document":{"k":"v"},"upsert":false,"expected_version":null}},{"Delete":{"id":"a","expected_version":null}}]}}}""");
    }
}
