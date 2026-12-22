# Changelog

All notable changes to the `TriCoreDb` NuGet package are recorded here. The format
follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-12-22

The SDK joins the 1.0 series shared by every TriCoreDB client. The surface is the
0.3.0 one with the feature wave below added, so the .NET client matches the other
languages operation for operation.

### Added

- `QueryCachedAsync` and `QueryCacheInvalidateAsync`: cache-aside over a query. The
  result rows are stored under a key derived from the SQL, its bound parameters and
  an optional scope; a mandatory TTL bounds how long a hit is served.
  `QueryCacheOptions` offers `Stampede` (single-flight refresh with a lease),
  `Force`, `Scope`, `Namespace` and an explicit `Key`. A cached payload that is not
  rows is rejected.
- Cache geospatial: `CacheGeoAddAsync`, `CacheGeoPositionsAsync`,
  `CacheGeoDistanceAsync` and `CacheGeoSearchAsync`, with `GeoMember`, `GeoCenter`
  and `GeoShape`.
- Cache stream consumer groups: `CacheStreamGroupCreateAsync`,
  `CacheStreamReadGroupAsync`, `CacheStreamAckAsync` and `CacheStreamPendingAsync`.
- `DocumentFilter` builders `Nin`, `ContainsAll`, `Exists`, `Regex`, `Prefix`,
  `Text`, `ElemMatch`, `Size`, `Type`, `GeoBox`, `GeoNear`, `Collated`, `Or` and
  `Not`.
- `AggregateStage` builders `Set`, `Unwind`, `Unset`, `ReplaceRoot`, `Bucket`,
  `Lookup`, `Facet` and `GraphLookup`.
- `VectorMetric.L1` / `.Linf` and `VectorQuantization.Binary` (carried over from the
  pre-release commit).

## [0.3.0] - 2026-10-13

### Added

A typed method for each of the 116 operations the server gained after 0.1.0-rc.2. **They
need `tricore-server` 0.1.0-rc.3 or later; an older server answers each of them with an
error**, raised as `TriCoreException`. Everything that was in 0.2.0 still works against an
older server.

- **Cache** (53): sorted sets (`CacheZAddAsync` ... `CacheZIncrByAsync`), locks with
  fencing tokens (`CacheLockAcquireAsync`, `CacheLockRenewAsync`, `CacheLockReleaseAsync`),
  bitmaps (`CacheSetBitAsync` ... `CacheBitOpAsync`), HyperLogLog (`CachePfAddAsync`,
  `CachePfCountAsync`, `CachePfMergeAsync`), many keys at once (`CacheMGetAsync`,
  `CacheMSetAsync`, `CacheWarmAsync`), conditional and atomic writes (`CacheSetIfAsync`,
  `CacheCompareAndSwapAsync`, `CacheGetDelAsync`, `CacheGetSetAsync`, `CacheGetExAsync`,
  `CacheAppendAsync`, `CacheExpireAtAsync`, `CacheHIncrByAsync`), stale-while-revalidate
  (`CacheSetFreshAsync`, `CacheGetFreshAsync`, `CacheSetMissingAsync`), list and set
  additions (`CacheLMoveAsync`, `CacheLTrimAsync`, `CacheBLPopAsync`, `CacheBRPopAsync`,
  `CacheSUnionAsync`, `CacheSInterAsync`, `CacheSDiffAsync`, `CacheSRandMemberAsync`),
  batches (`CachePipelineAsync`, `CacheTransactionAsync`, `CacheScriptLoadAsync`,
  `CacheScriptRunAsync`, built from `CacheCommand`), Pub/Sub by polling
  (`CachePublishAsync`, `CachePollAsync`), namespace limits, `CacheStatsAsync`,
  `CacheHotKeysAsync`, `CachePurgeExpiredAsync` and `CacheFlushDatabaseAsync`.
- **Documents** (13): `DocumentReplaceAsync`, `DocumentInsertManyAsync`,
  `DocumentDeleteManyAsync`, `DocumentBulkWriteAsync` (a list of `BulkOp.Insert`,
  `BulkOp.UpdateOne`, `BulkOp.Replace` and `BulkOp.Delete`), `DocumentExplainAsync`,
  `DocumentRenameCollectionAsync`, `DocumentPurgeExpiredAsync`, `DocumentRebuildIndexAsync`,
  collection options (`DocumentSetCollectionOptionsAsync`,
  `DocumentGetCollectionOptionsAsync`, `CollectionOptions`) and transactions spanning
  requests (`DocumentBeginTransactionAsync`, `DocumentCommitTransactionAsync`,
  `DocumentRollbackTransactionAsync`).
- **Vectors** (21): `VectorUpsertManyAsync`, `VectorDeleteManyAsync`,
  `VectorSearchBatchAsync`, `VectorSearchMultiAsync`, `VectorSearchByExamplesAsync`,
  `VectorDeleteByFilterAsync`, `VectorUpdateByFilterAsync`, `VectorCountAsync`, named
  vectors (`VectorAddNamedVectorAsync`, `VectorUpsertNamedAsync`), aliases
  (`VectorSetAliasAsync`, `VectorListAliasesAsync`), the built-in embedder
  (`VectorEmbedAsync`, `VectorUpsertTextAsync`), `VectorListPartitionsAsync`,
  `VectorRenameCollectionAsync`, `VectorCopyCollectionAsync`,
  `VectorSetCollectionConfigAsync`, `VectorRebuildIndexAsync`, `VectorIndexStatsAsync` and
  `VectorMeasureRecallAsync`.
- **Graph** (29): `GraphAddManyAsync`, `GraphRemoveManyAsync`, `GraphUpdateNodeAsync`,
  `GraphUpdateEdgeAsync`, `GraphCopyAsync`, `GraphImportCsvAsync`, `GraphDfsAsync`,
  `GraphSubgraphAsync`, `GraphKShortestPathsAsync`, `GraphAllPathsAsync`,
  `GraphConnectedComponentsAsync`, `GraphDetectCycleAsync`, `GraphCentralityAsync`,
  `GraphCommunitiesAsync`, `GraphTriangleCountAsync`, `GraphNodeSimilarityAsync`,
  `GraphPageRankAsync`, `GraphStatsAsync`, `GraphSchemaAsync`,
  `GraphCheckConsistencyAsync`, indexes and constraints (`GraphCreateNodeIndexAsync`,
  `GraphCreateConstraintAsync`, `GraphDropSchemaObjectAsync`,
  `GraphListSchemaObjectsAsync`, `GraphFindNodesAsync`), Cypher writes
  (`GraphExecuteAsync`) and graph transactions (`GraphBeginTransactionAsync`,
  `GraphCommitTransactionAsync`, `GraphRollbackTransactionAsync`).
- `TriCoreClient.RequestTxn`: the document or graph transaction every request from the
  client runs inside. Committing or rolling that transaction back clears it.

### Changed

- A `BEGIN` inside an open session transaction is no longer refused by the server: from
  0.1.0-rc.3 it opens a nested block backed by a savepoint, whose `COMMIT` releases it and
  whose `ROLLBACK` undoes only that block. `InTransaction` now stays true until the outer
  block ends (it used to read false after a nested `COMMIT` or `ROLLBACK`), and
  `TransactionResult.NestedDepth` reports how many nested blocks remain open. The live
  test that pinned the old refusal now checks the nested behaviour.

### Notes

- A wide diagnostic answer (`CacheStatsAsync`, `DocumentExplainAsync`, `GraphStatsAsync`,
  `GraphSchemaAsync`, `GraphCheckConsistencyAsync`, `GraphExecuteAsync`,
  `GraphCommitTransactionAsync`, and the vector index reports) comes back as the server's
  own JSON object rather than a record, because its fields depend on the server's
  configuration and on what it found.
- `CacheHotKeysAsync` returns the server's JSON undecoded. The server refuses it unless
  `[cache] hot_keys` is above zero, and it was not exercised against a server that has it
  on.
- `VectorSearchOptions` carries the search settings this driver names; the server's
  remaining search settings can be sent with `RequestAsync`.
- JSON cannot carry an infinite number, so an open end of a score range is
  `ScoreBound.Min` or `ScoreBound.Max`, the largest finite doubles.

## [0.2.0] - 2026-09-17

### Added

- Following the leader: a request refused with `not_leader` is sent again, to the leader
  the refusal names (over a new connection that replaces the current one) or, while no
  leader is known, to the same node after a pause. On by default;
  `TriCoreClient.FollowLeader = false` restores the previous behaviour, and
  `LeaderRetries` (5) and `LeaderRetryDelay` (250 ms) bound it. `Pool` has the same
  properties. Never inside a session transaction.
- `TriCoreException.ErrorCodeOutcomeUnknown`: a request that may or may not have been
  applied. It is never sent again.
- `TriCoreClient.Address`.

## [0.1.0] - 2026-09-16

First standalone release, ported from the in-tree driver at
`tricore-db/sdk/dotnet/TriCoreDb`.

### Added

- `TriCoreClient`: the native `tricore` wire protocol over TCP or TLS (TLS 1.2/1.3,
  custom CA, hostname check, mTLS), HELLO feature negotiation, and password AUTH.
- SQL: `ExecuteAsync`/`QueryAsync`, with `?` parameters bound **server-side** when the
  server grants `FeatureServerParams`. The overloads fail by name when it is not granted;
  they never fall back to client-side rendering.
- Transactions: one-request `TransactionAsync(...)`, and session transactions
  (`BeginAsync`/`CommitAsync`/`RollbackAsync`, `WithTransactionAsync`,
  `BeginTransactionAsync`) gated on `FeatureSessionTxn`, which also fail by name when the
  bit is not granted.
- Documents, vectors, graphs, cache (strings, counters, lists, sets, hashes, streams), LLM
  context/schema export and admin ping/status: all 82 client operations of the
  conformance scenario.
- `Pool`: a bounded, lazily-filled connection pool that never returns a connection
  mid-transaction.
- Errors: a `TriCoreException` hierarchy with `ErrorCode`, `LeaderHint` and `IsNotLeader`,
  mirrored on `Response`. Leader redirects are reported, never followed.
- Parameter encoding: `decimal` goes out as invariant-culture text, `byte[]` and
  `ReadOnlyMemory<byte>` as `0x` hex, and a `ulong` above `long.MaxValue` as an exact
  JSON number.
- Hardening: frame-size ceilings, frame-version check, an in-flight guard against
  overlapping requests, separate connect and read deadlines, and poisoning of a connection
  whose stream can no longer be trusted.

### Changed from the in-tree driver

- `Response.IsNotLeader` added, matching `TriCoreException.IsNotLeader`.
- Package metadata, SourceLink, a symbol package, and a README written for NuGet.
