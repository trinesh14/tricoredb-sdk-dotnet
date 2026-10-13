using System.Text.Json.Nodes;

namespace TriCoreDb;

// The document (NoSQL) family. Every method funnels through RequestAsync, so error
// mapping, cancellation and framing are identical to every other family.

public sealed partial class TriCoreClient
{
    /// <summary>Create a collection. Idempotent on the server.</summary>
    public Task<Response> DocumentCreateCollectionAsync(
        string collection, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(
            Wire.Op("Document", "CreateCollection", new JsonObject { ["collection"] = Wire.Require(collection, nameof(collection)) }),
            database, cancellationToken);

    /// <summary>
    /// Insert a document and return the id actually stored.
    /// </summary>
    /// <param name="id">null to let the server assign a unique id.</param>
    public async Task<string> DocumentInsertAsync(
        string collection,
        IReadOnlyDictionary<string, object?> document,
        string? id = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["id"] = id,
            ["document"] = Wire.ObjectNode(Wire.RequireNotNull(document, nameof(document))),
        };
        var resp = await RequestAsync(Wire.Op("Document", "Insert", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Str(Wire.Json(resp), "id");
    }

    /// <summary>The document, or null when no document has that id.</summary>
    public async Task<IReadOnlyDictionary<string, object?>?> DocumentGetAsync(
        string collection, string id, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Document", "Get", CollectionId(collection, id)), database, cancellationToken).ConfigureAwait(false);
        var docs = Wire.Documents(resp);
        return docs.Count == 0 ? null : docs[0];
    }

    /// <summary>Find documents matching <paramref name="filter"/>.</summary>
    /// <param name="limit">null for no client-imposed limit (the server still caps).</param>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> DocumentFindAsync(
        string collection,
        DocumentFilter? filter = null,
        int? limit = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = (filter ?? DocumentFilter.All()).ToWire(),
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Document", "Find", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Documents(resp);
    }

    /// <summary>Set fields on an existing document. Dot paths create or overwrite nested
    /// keys. <b>Not</b> an upsert: a missing id is an error.</summary>
    public Task<Response> DocumentUpdateAsync(
        string collection,
        string id,
        IReadOnlyDictionary<string, object?> set,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = CollectionId(collection, id);
        body["set"] = Wire.ObjectNode(Wire.RequireNotNull(set, nameof(set)));
        return RequestAsync(Wire.Op("Document", "Update", body), database, cancellationToken);
    }

    /// <summary>Apply an update to one document by id.</summary>
    /// <param name="upsert">create the document from the update when the id is missing;
    /// off by default, which matches <see cref="DocumentUpdateAsync"/>.</param>
    /// <returns>whether the document was created rather than modified.</returns>
    public async Task<bool> DocumentUpdateOneAsync(
        string collection,
        string id,
        DocumentUpdate update,
        bool upsert = false,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = CollectionId(collection, id);
        body["update"] = Wire.RequireNotNull(update, nameof(update)).ToWire();
        body["upsert"] = upsert;
        var resp = await RequestAsync(Wire.Op("Document", "UpdateOne", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Bool(Wire.Json(resp), "inserted");
    }

    /// <summary>Apply an update to every document matching <paramref name="filter"/>.
    /// Never an upsert: a filter matching nothing modifies nothing, and is not an error.</summary>
    public async Task<UpdateManyResult> DocumentUpdateManyAsync(
        string collection,
        DocumentFilter filter,
        DocumentUpdate update,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = Wire.RequireNotNull(filter, nameof(filter)).ToWire(),
            ["update"] = Wire.RequireNotNull(update, nameof(update)).ToWire(),
        };
        var resp = await RequestAsync(Wire.Op("Document", "UpdateMany", body), database, cancellationToken).ConfigureAwait(false);
        return UpdateManyResult.Parse(Wire.Json(resp));
    }

    public Task<Response> DocumentDeleteAsync(
        string collection, string id, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(Wire.Op("Document", "Delete", CollectionId(collection, id)), database, cancellationToken);

    public async Task<IReadOnlyList<string>> DocumentListCollectionsAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Document", "ListCollections"), database, cancellationToken).ConfigureAwait(false);
        return Wire.Strings(Wire.Json(resp), "collections");
    }

    public Task<Response> DocumentDropCollectionAsync(
        string collection, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(
            Wire.Op("Document", "DropCollection", new JsonObject { ["collection"] = Wire.Require(collection, nameof(collection)) }),
            database, cancellationToken);

    /// <summary>Create a top-level-field index on a collection.</summary>
    public Task<Response> DocumentCreateIndexAsync(
        string collection,
        string indexName,
        string field,
        bool unique = false,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["index_name"] = Wire.Require(indexName, nameof(indexName)),
            ["field"] = Wire.Require(field, nameof(field)),
            ["unique"] = unique,
        };
        return RequestAsync(Wire.Op("Document", "CreateIndex", body), database, cancellationToken);
    }

    public Task<Response> DocumentDropIndexAsync(
        string collection, string indexName, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["index_name"] = Wire.Require(indexName, nameof(indexName)),
        };
        return RequestAsync(Wire.Op("Document", "DropIndex", body), database, cancellationToken);
    }

    public async Task<IReadOnlyList<DocumentIndex>> DocumentListIndexesAsync(
        string collection, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Document", "ListIndexes", new JsonObject { ["collection"] = Wire.Require(collection, nameof(collection)) }),
            database, cancellationToken).ConfigureAwait(false);
        var list = new List<DocumentIndex>();
        foreach (var el in Wire.Items(Wire.Json(resp), "indexes")) list.Add(DocumentIndex.Parse(el));
        return list;
    }

    /// <summary>Run an aggregation pipeline. Stages apply strictly in the order given.</summary>
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> DocumentAggregateAsync(
        string collection,
        IEnumerable<AggregateStage> pipeline,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var stages = new JsonArray();
        foreach (var s in Wire.RequireNotNull(pipeline, nameof(pipeline)))
            stages.Add(Wire.RequireNotNull(s, "pipeline stage").ToWire());
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["pipeline"] = stages,
        };
        var resp = await RequestAsync(Wire.Op("Document", "Aggregate", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Documents(resp);
    }

    /// <summary>Collect approximate statistics for a collection (optimizer input).</summary>
    public async Task<DocumentStats> DocumentAnalyzeAsync(
        string collection, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Document", "Analyze", new JsonObject { ["collection"] = Wire.Require(collection, nameof(collection)) }),
            database, cancellationToken).ConfigureAwait(false);
        return DocumentStats.Parse(Wire.Json(resp));
    }

    // -- added for server 0.1.0-rc.3 ---------------------------------------------------
    //
    // An older server answers each of these with an error naming the unknown operation.

    /// <summary>Swap a document's whole body for a new one: after a replace the stored body is exactly the
    /// document given, plus its id. With upsert, a missing document is created rather than refused.
    /// expectedVersion applies the write only if the document's version is still that (a versioned
    /// collection only).</summary>
    public async Task<DocumentReplaceResult> DocumentReplaceAsync(
        string collection, string id, IReadOnlyDictionary<string, object?> document, bool upsert = false,
        ReturnDocument returnDocument = ReturnDocument.None, long? expectedVersion = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["document"] = Wire.ObjectNode(Wire.RequireNotNull(document, nameof(document))),
            ["upsert"] = upsert,
            ["return"] = returnDocument.Wire(),
            ["expected_version"] = expectedVersion,
        };
        var resp = await RequestAsync(Wire.Op("Document", "Replace", body), database, cancellationToken).ConfigureAwait(false);
        return DocumentReplaceResult.Parse(Wire.Json(resp));
    }

    /// <summary>Insert several documents as one atomic batch: either every document lands or none does. Each
    /// document's id is its own _id when it carries one and is generated otherwise. Returns the
    /// ids, in order.</summary>
    public async Task<IReadOnlyList<string>> DocumentInsertManyAsync(
        string collection, IEnumerable<IReadOnlyDictionary<string, object?>> documents,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["documents"] = Wire.Array(documents, d => Wire.ObjectNode(d), nameof(documents)),
        };
        var resp = await RequestAsync(Wire.Op("Document", "InsertMany", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Strings(Wire.Json(resp), "ids");
    }

    /// <summary>Delete every document matching the filter, in one atomic batch. Returns how many were
    /// deleted.</summary>
    public async Task<long> DocumentDeleteManyAsync(
        string collection, DocumentFilter filter,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = Wire.RequireNotNull(filter, nameof(filter)).ToWire(),
        };
        var resp = await RequestAsync(Wire.Op("Document", "DeleteMany", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "deleted");
    }

    /// <summary>Move a collection, with its documents and indexes, to a new name in one atomic batch.
    /// Refused when the new name already exists.</summary>
    public Task<Response> DocumentRenameCollectionAsync(
        string collection, string to,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["to"] = Wire.Require(to, nameof(to)),
        };
        return RequestAsync(Wire.Op("Document", "RenameCollection", body), database, cancellationToken);
    }

    /// <summary>Delete the documents a TTL index says have expired, now.</summary>
    public async Task<DocumentPurgeResult> DocumentPurgeExpiredAsync(
        string collection,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
        };
        var resp = await RequestAsync(Wire.Op("Document", "PurgeExpired", body), database, cancellationToken).ConfigureAwait(false);
        return DocumentPurgeResult.Parse(Wire.Json(resp));
    }

    /// <summary>Run a find and describe how it ran instead of returning its documents: the plan, the index,
    /// why it scanned, the estimate, records examined and returned, and the time taken. Returned as
    /// the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> DocumentExplainAsync(
        string collection, DocumentFilter filter, int? limit = null, IEnumerable<SortKey>? sort = null,
        int? skip = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["filter"] = Wire.RequireNotNull(filter, nameof(filter)).ToWire(),
            ["limit"] = limit,
            ["sort"] = Wire.Array(sort, Wire.SortKeyInput, nameof(sort)),
            ["skip"] = skip,
        };
        var resp = await RequestAsync(Wire.Op("Document", "Explain", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Open a transaction spanning requests and return its id. Each later request that carries the
    /// id reads and writes inside it, seeing its own writes and nobody else's since it began.
    /// Snapshot isolation, or serializable with its reads validated at commit.</summary>
    public async Task<string> DocumentBeginTransactionAsync(
        bool serializable = false,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["serializable"] = serializable,
        };
        var resp = await RequestAsync(Wire.Op("Document", "BeginTransaction", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Str(Wire.Json(resp), "txn");
    }

    /// <summary>Commit a transaction: every write lands as one atomic batch, or a conflict is returned and
    /// nothing lands. Returns how many writes were applied.</summary>
    public async Task<long> DocumentCommitTransactionAsync(
        string txn,
        string database = "main", CancellationToken cancellationToken = default)
    {
        Wire.Require(txn, nameof(txn));
        try
        {
            var resp = await RequestAsync(Wire.UnitOp("Document", "CommitTransaction"), database, txn, cancellationToken).ConfigureAwait(false);
            return Wire.Num(Wire.Json(resp), "writes");
        }
        finally
        {
            if (RequestTxn == txn) RequestTxn = null;
        }
    }

    /// <summary>Discard a transaction and everything written inside it.</summary>
    public async Task<Response> DocumentRollbackTransactionAsync(
        string txn,
        string database = "main", CancellationToken cancellationToken = default)
    {
        Wire.Require(txn, nameof(txn));
        try
        {
            var resp = await RequestAsync(Wire.UnitOp("Document", "RollbackTransaction"), database, txn, cancellationToken).ConfigureAwait(false);
            return resp;
        }
        finally
        {
            if (RequestTxn == txn) RequestTxn = null;
        }
    }

    /// <summary>Rebuild one index from the stored documents; its entries are replaced in one batch.</summary>
    public async Task<DocumentIndexRebuild> DocumentRebuildIndexAsync(
        string collection, string indexName,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["index_name"] = Wire.Require(indexName, nameof(indexName)),
        };
        var resp = await RequestAsync(Wire.Op("Document", "RebuildIndex", body), database, cancellationToken).ConfigureAwait(false);
        return DocumentIndexRebuild.Parse(Wire.Json(resp));
    }

    /// <summary>Set a collection's options, replacing any it had. Refused when an existing document would
    /// break the new schema. Returns how many stored documents were checked.</summary>
    public async Task<long> DocumentSetCollectionOptionsAsync(
        string collection, CollectionOptions options,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["options"] = Wire.RequireNotNull(options, nameof(options)).ToWire(),
        };
        var resp = await RequestAsync(Wire.Op("Document", "SetCollectionOptions", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "documents_checked");
    }

    /// <summary>A collection's options: its schema, defaults and whether it keeps versions.</summary>
    public async Task<CollectionOptions> DocumentGetCollectionOptionsAsync(
        string collection,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
        };
        var resp = await RequestAsync(Wire.Op("Document", "GetCollectionOptions", body), database, cancellationToken).ConfigureAwait(false);
        return CollectionOptions.Parse(Wire.Field(Wire.Json(resp), "options"));
    }

    /// <summary>Many inserts, updates, replaces and deletes on one collection, applied in order as one
    /// atomic batch: every operation lands or none does. A later operation sees the effect of an
    /// earlier one on the same id.</summary>
    public async Task<BulkWriteResult> DocumentBulkWriteAsync(
        string collection, IEnumerable<BulkOp> ops,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["collection"] = Wire.Require(collection, nameof(collection)),
            ["ops"] = Wire.Array(ops, x => x.ToWire(), nameof(ops)),
        };
        var resp = await RequestAsync(Wire.Op("Document", "BulkWrite", body), database, cancellationToken).ConfigureAwait(false);
        return BulkWriteResult.Parse(Wire.Json(resp));
    }

    private static JsonObject CollectionId(string collection, string id) => new()
    {
        ["collection"] = Wire.Require(collection, nameof(collection)),
        ["id"] = Wire.Require(id, nameof(id)),
    };
}
