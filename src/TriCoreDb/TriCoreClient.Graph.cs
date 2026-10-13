using System.Text.Json;
using System.Text.Json.Nodes;

namespace TriCoreDb;

// The graph family: labelled nodes, typed directed edges, traversals and a
// read-only Cypher subset.

public sealed partial class TriCoreClient
{
    public Task<Response> GraphCreateAsync(
        string graph, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(
            Wire.Op("Graph", "CreateGraph", new JsonObject { ["graph"] = Wire.Require(graph, nameof(graph)) }),
            database, cancellationToken);

    /// <summary>Insert or replace a node. An existing id is overwritten wholesale.</summary>
    public Task<Response> GraphAddNodeAsync(
        string graph,
        string id,
        IEnumerable<string>? labels = null,
        IReadOnlyDictionary<string, object?>? properties = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var labelArr = new JsonArray();
        if (labels is not null) foreach (var l in labels) labelArr.Add(l);
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["labels"] = labelArr,
            ["properties"] = properties is null ? new JsonObject() : Wire.ObjectNode(properties),
        };
        return RequestAsync(Wire.Op("Graph", "AddNode", body), database, cancellationToken);
    }

    /// <summary>The node, or null when no node has that id.</summary>
    public async Task<GraphNode?> GraphGetNodeAsync(
        string graph, string id, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Graph", "GetNode", GraphId(graph, id)), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        return json.ValueKind == JsonValueKind.Null ? null : GraphNode.Parse(json);
    }

    /// <summary>Insert or replace a directed edge. Both endpoints must already exist.</summary>
    public Task<Response> GraphAddEdgeAsync(
        string graph,
        string id,
        string from,
        string to,
        string label,
        IReadOnlyDictionary<string, object?>? properties = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["from"] = Wire.Require(from, nameof(from)),
            ["to"] = Wire.Require(to, nameof(to)),
            ["label"] = Wire.Require(label, nameof(label)),
            ["properties"] = properties is null ? new JsonObject() : Wire.ObjectNode(properties),
        };
        return RequestAsync(Wire.Op("Graph", "AddEdge", body), database, cancellationToken);
    }

    /// <summary>The edge, or null when no edge has that id.</summary>
    public async Task<GraphEdge?> GraphGetEdgeAsync(
        string graph, string id, string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Graph", "GetEdge", GraphId(graph, id)), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        return json.ValueKind == JsonValueKind.Null ? null : GraphEdge.Parse(json);
    }

    /// <summary>Nodes one hop away, with the edge that reaches each.</summary>
    public async Task<IReadOnlyList<GraphNeighbor>> GraphNeighborsAsync(
        string graph,
        string nodeId,
        GraphDirection direction = GraphDirection.Both,
        string? label = null,
        int? limit = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["node_id"] = Wire.Require(nodeId, nameof(nodeId)),
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Neighbors", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GraphNeighbor>();
        foreach (var el in Wire.Items(Wire.Json(resp), "neighbors")) list.Add(GraphNeighbor.Parse(el));
        return list;
    }

    /// <summary>Delete a node. Its incident edges go with it.</summary>
    public Task<Response> GraphDeleteNodeAsync(
        string graph, string id, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(Wire.Op("Graph", "DeleteNode", GraphId(graph, id)), database, cancellationToken);

    public Task<Response> GraphDeleteEdgeAsync(
        string graph, string id, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(Wire.Op("Graph", "DeleteEdge", GraphId(graph, id)), database, cancellationToken);

    public async Task<IReadOnlyList<string>> GraphListAsync(
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(Wire.UnitOp("Graph", "ListGraphs"), database, cancellationToken).ConfigureAwait(false);
        return Wire.Strings(Wire.Json(resp), "graphs");
    }

    public Task<Response> GraphDropAsync(
        string graph, string database = "main", CancellationToken cancellationToken = default) =>
        RequestAsync(
            Wire.Op("Graph", "DropGraph", new JsonObject { ["graph"] = Wire.Require(graph, nameof(graph)) }),
            database, cancellationToken);

    /// <summary>
    /// Bounded breadth-first walk from <paramref name="start"/>.
    /// </summary>
    /// <remarks>The server clamps <paramref name="maxDepth"/> and <paramref name="limit"/>;
    /// the returned <see cref="GraphTraversal"/> reports the values actually used.</remarks>
    public async Task<GraphTraversal> GraphTraverseAsync(
        string graph,
        string start,
        GraphDirection direction = GraphDirection.Both,
        string? label = null,
        int? maxDepth = null,
        int? limit = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["start"] = Wire.Require(start, nameof(start)),
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["max_depth"] = maxDepth,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Traverse", body), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        var nodes = new List<GraphTraversalNode>();
        foreach (var el in Wire.Items(json, "nodes")) nodes.Add(GraphTraversalNode.Parse(el));
        return new GraphTraversal(
            Wire.Str(json, "start"),
            EnumWire.Direction(Wire.Str(json, "direction")),
            Wire.Num(json, "max_depth"),
            Wire.Num(json, "limit"),
            Wire.Bool(json, "truncated"),
            nodes);
    }

    /// <summary>Fewest-hop path. "No path" comes back as <c>Found == false</c>, not an
    /// exception — a graph legitimately has unreachable pairs.</summary>
    public async Task<GraphPath> GraphShortestPathAsync(
        string graph,
        string from,
        string to,
        GraphDirection direction = GraphDirection.Both,
        string? label = null,
        int? maxDepth = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = FromTo(graph, from, to, direction, label);
        body["max_depth"] = maxDepth;
        var resp = await RequestAsync(Wire.Op("Graph", "ShortestPath", body), database, cancellationToken).ConfigureAwait(false);
        return GraphPath.Parse(Wire.Json(resp));
    }

    /// <summary>
    /// Least-cost path by summed edge weight. Distinct from
    /// <see cref="GraphShortestPathAsync"/>, which minimises hops: with unequal weights the
    /// two return different paths and neither substitutes for the other.
    /// </summary>
    /// <param name="weightProperty">edge property holding the cost, or null for the
    /// server's default (<c>"weight"</c>). An edge missing it, or holding a non-number,
    /// weighs 1.0. Negative weights are refused rather than silently mis-solved.</param>
    public async Task<GraphPath> GraphWeightedShortestPathAsync(
        string graph,
        string from,
        string to,
        GraphDirection direction = GraphDirection.Both,
        string? label = null,
        string? weightProperty = null,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = FromTo(graph, from, to, direction, label);
        body["weight_property"] = weightProperty;
        var resp = await RequestAsync(Wire.Op("Graph", "WeightedShortestPath", body), database, cancellationToken).ConfigureAwait(false);
        return GraphPath.Parse(Wire.Json(resp));
    }

    /// <summary>Edges incident to a node. <see cref="GraphDirection.Both"/> counts each edge once.</summary>
    public async Task<long> GraphDegreeAsync(
        string graph,
        string nodeId,
        GraphDirection direction = GraphDirection.Both,
        string database = "main",
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["node_id"] = Wire.Require(nodeId, nameof(nodeId)),
            ["direction"] = direction.Wire(),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Degree", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Num(Wire.Json(resp), "degree");
    }

    public async Task<GraphNodePage> GraphListNodesAsync(
        string graph, int? limit = null, int? offset = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Graph", "ListNodes", Page(graph, limit, offset)), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        var nodes = new List<GraphNode>();
        foreach (var el in Wire.Items(json, "nodes")) nodes.Add(GraphNode.Parse(el));
        return new GraphNodePage(Wire.Str(json, "graph"), nodes, Wire.Bool(json, "truncated"), Wire.Num(json, "total"));
    }

    public async Task<GraphEdgePage> GraphListEdgesAsync(
        string graph, int? limit = null, int? offset = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var resp = await RequestAsync(
            Wire.Op("Graph", "ListEdges", Page(graph, limit, offset)), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        var edges = new List<GraphEdge>();
        foreach (var el in Wire.Items(json, "edges")) edges.Add(GraphEdge.Parse(el));
        return new GraphEdgePage(Wire.Str(json, "graph"), edges, Wire.Bool(json, "truncated"), Wire.Num(json, "total"));
    }

    /// <summary>
    /// Run a read-only Cypher-subset query.
    ///
    /// Supported: MATCH / WHERE / RETURN with labels, property predicates, relationship
    /// direction and type, explicitly bounded variable-length paths, DISTINCT, ORDER BY /
    /// SKIP / LIMIT and global aggregates. Every other clause — all write clauses, OPTIONAL
    /// MATCH, WITH, UNWIND, CALL, path variables, shortestPath(), parameters — is refused
    /// by name rather than ignored, because a query that silently drops a clause returns a
    /// confidently wrong answer.
    /// </summary>
    public async Task<GraphQueryResult> GraphQueryAsync(
        string graph, string cypher, string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["cypher"] = Wire.Require(cypher, nameof(cypher)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Query", body), database, cancellationToken).ConfigureAwait(false);
        var json = Wire.Json(resp);
        var rows = new List<IReadOnlyList<object?>>();
        foreach (var row in Wire.Items(json, "rows"))
        {
            var cells = new List<object?>();
            foreach (var cell in row.EnumerateArray()) cells.Add(Wire.ToClr(cell));
            rows.Add(cells);
        }
        return new GraphQueryResult(
            Wire.Str(json, "graph"), Wire.Strings(json, "columns"), rows, Wire.BoolOr(json, "truncated", false));
    }

    // -- added for server 0.1.0-rc.3 ---------------------------------------------------
    //
    // An older server answers each of these with an error naming the unknown operation.

    /// <summary>Write many nodes and edges as one unit: every record lands or none does. Nodes are written
    /// before edges, so an edge may join nodes created in the same batch. Each record replaces any
    /// existing one with its id.</summary>
    public async Task<GraphBatchResult> GraphAddManyAsync(
        string graph, IEnumerable<GraphNode> nodes, IEnumerable<GraphEdge>? edges = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["nodes"] = Wire.Array(nodes, Wire.NodeInput, nameof(nodes)),
            ["edges"] = Wire.Array(edges, Wire.EdgeInput, nameof(edges)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "AddMany", body), database, cancellationToken).ConfigureAwait(false);
        return GraphBatchResult.Parse(Wire.Json(resp));
    }

    /// <summary>Delete many nodes and edges as one unit. An id that is not there is skipped. With detach,
    /// every edge touching a removed node goes too.</summary>
    public async Task<GraphRemoveResult> GraphRemoveManyAsync(
        string graph, IEnumerable<string> nodes, IEnumerable<string>? edges = null, bool detach = false,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["nodes"] = Wire.StringArray(nodes, nameof(nodes)),
            ["edges"] = Wire.StringArray(edges, nameof(edges)),
            ["detach"] = detach,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "RemoveMany", body), database, cancellationToken).ConfigureAwait(false);
        return GraphRemoveResult.Parse(Wire.Json(resp));
    }

    /// <summary>Change an existing node in place and return it. properties is a JSON merge patch: a key set
    /// to a value is set, a key set to null is removed, and a key left out is left alone. Labels
    /// are removed before they are added.</summary>
    public async Task<GraphNode> GraphUpdateNodeAsync(
        string graph, string id, IReadOnlyDictionary<string, object?>? properties = null,
        IEnumerable<string>? addLabels = null, IEnumerable<string>? removeLabels = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["add_labels"] = Wire.StringArray(addLabels, nameof(addLabels)),
            ["remove_labels"] = Wire.StringArray(removeLabels, nameof(removeLabels)),
        };
        if (properties is not null) body["properties"] = Wire.ObjectNode(properties);
        var resp = await RequestAsync(Wire.Op("Graph", "UpdateNode", body), database, cancellationToken).ConfigureAwait(false);
        return GraphNode.Parse(Wire.Json(resp));
    }

    /// <summary>Change an existing edge in place and return it: properties merges as for a node, and label,
    /// when given, changes the edge's type. The endpoints cannot change.</summary>
    public async Task<GraphEdge> GraphUpdateEdgeAsync(
        string graph, string id, IReadOnlyDictionary<string, object?>? properties = null,
        string? label = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["id"] = Wire.Require(id, nameof(id)),
            ["label"] = label,
        };
        if (properties is not null) body["properties"] = Wire.ObjectNode(properties);
        var resp = await RequestAsync(Wire.Op("Graph", "UpdateEdge", body), database, cancellationToken).ConfigureAwait(false);
        return GraphEdge.Parse(Wire.Json(resp));
    }

    /// <summary>Copy a graph, with its nodes, edges and schema, to a new name. Refused when the new name
    /// exists.</summary>
    public async Task<GraphBatchResult> GraphCopyAsync(
        string graph, string to,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["to"] = Wire.Require(to, nameof(to)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "CopyGraph", body), database, cancellationToken).ConfigureAwait(false);
        return GraphBatchResult.Parse(Wire.Json(resp));
    }

    /// <summary>Bounded depth-first walk from start: the nodes within maxDepth hops, in depth-first
    /// preorder, each with the shortest depth found. The server clamps maxDepth and limit.</summary>
    public async Task<GraphTraversal> GraphDfsAsync(
        string graph, string start, GraphDirection direction = GraphDirection.Outgoing, string? label = null,
        int? maxDepth = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["start"] = Wire.Require(start, nameof(start)),
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["max_depth"] = maxDepth,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Dfs", body), database, cancellationToken).ConfigureAwait(false);
        return Traversal(Wire.Json(resp));
    }

    /// <summary>Partition the graph's nodes into connected components, largest first. Weak ignores edge
    /// direction; strong groups nodes that can each reach the other. limit bounds how many are
    /// listed, never how many are counted.</summary>
    public async Task<GraphComponents> GraphConnectedComponentsAsync(
        string graph, GraphComponentKind kind = GraphComponentKind.Weak, string? label = null,
        int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["kind"] = kind.Wire(),
            ["label"] = label,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "ConnectedComponents", body), database, cancellationToken).ConfigureAwait(false);
        return GraphComponents.Parse(Wire.Json(resp));
    }

    /// <summary>Whether the graph contains a cycle, and one cycle as evidence. directed follows edge
    /// direction; undirected treats every edge as two-way.</summary>
    public async Task<GraphCycle> GraphDetectCycleAsync(
        string graph, bool directed = true, string? label = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["directed"] = directed,
            ["label"] = label,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "DetectCycle", body), database, cancellationToken).ConfigureAwait(false);
        return GraphCycle.Parse(Wire.Json(resp));
    }

    /// <summary>Counts describing a graph: nodes and edges, per node label and per edge type, self-loops,
    /// isolated nodes, degree extremes and dangling edges. Returned as the server's own JSON
    /// object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> GraphStatsAsync(
        string graph,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "GraphStats", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>The part of the graph within maxDepth hops of the seeds: the nodes reached and every edge
    /// joining two of them.</summary>
    public async Task<GraphSubgraph> GraphSubgraphAsync(
        string graph, IEnumerable<string> seeds, GraphDirection direction = GraphDirection.Both,
        string? label = null, int? maxDepth = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["seeds"] = Wire.StringArray(seeds, nameof(seeds)),
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["max_depth"] = maxDepth,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Subgraph", body), database, cancellationToken).ConfigureAwait(false);
        return GraphSubgraph.Parse(Wire.Json(resp));
    }

    /// <summary>What the graph's data looks like: its node labels and edge types, each with a count and the
    /// property keys seen on it. Returned as the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> GraphSchemaAsync(
        string graph,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "GraphSchema", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>The k cheapest loopless paths between two nodes, cheapest first. Without weightProperty
    /// every edge costs 1; with it, an edge's cost is that numeric property.</summary>
    public async Task<IReadOnlyList<GraphRankedPath>> GraphKShortestPathsAsync(
        string graph, string from, string to, int? k = null,
        GraphDirection direction = GraphDirection.Outgoing, string? label = null,
        string? weightProperty = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["from"] = Wire.Require(from, nameof(from)),
            ["to"] = Wire.Require(to, nameof(to)),
            ["k"] = k,
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["weight_property"] = weightProperty,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "KShortestPaths", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GraphRankedPath>();
        foreach (var el in Wire.Items(Wire.Json(resp), "paths")) list.Add(GraphRankedPath.Parse(el));
        return list;
    }

    /// <summary>Every simple path between two nodes of at most maxDepth edges, up to limit paths. A work
    /// budget bounds the search, and the result says whether the enumeration finished.</summary>
    public async Task<GraphPaths> GraphAllPathsAsync(
        string graph, string from, string to, GraphDirection direction = GraphDirection.Outgoing,
        string? label = null, int? maxDepth = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["from"] = Wire.Require(from, nameof(from)),
            ["to"] = Wire.Require(to, nameof(to)),
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["max_depth"] = maxDepth,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "AllPaths", body), database, cancellationToken).ConfigureAwait(false);
        return GraphPaths.Parse(Wire.Json(resp));
    }

    /// <summary>Betweenness, closeness or eigenvector centrality, top limit nodes, best first. iterations
    /// and tolerance tune eigenvector only.</summary>
    public async Task<IReadOnlyList<GraphScore>> GraphCentralityAsync(
        string graph, GraphCentralityMeasure measure, bool directed = true, string? label = null,
        int? limit = null, int? iterations = null, double? tolerance = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["measure"] = measure.Wire(),
            ["directed"] = directed,
            ["label"] = label,
            ["limit"] = limit,
            ["iterations"] = iterations,
            ["tolerance"] = tolerance,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Centrality", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GraphScore>();
        foreach (var el in Wire.Items(Wire.Json(resp), "results")) list.Add(GraphScore.Parse(el));
        return list;
    }

    /// <summary>Communities by Louvain modularity optimisation, direction ignored, largest first, with the
    /// partition's modularity.</summary>
    public async Task<GraphCommunities> GraphCommunitiesAsync(
        string graph, string? label = null, int? iterations = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["label"] = label,
            ["iterations"] = iterations,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Communities", body), database, cancellationToken).ConfigureAwait(false);
        return GraphCommunities.Parse(Wire.Json(resp));
    }

    /// <summary>Triangles and clustering coefficients, direction ignored.</summary>
    public async Task<GraphTriangles> GraphTriangleCountAsync(
        string graph, string? label = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["label"] = label,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "TriangleCount", body), database, cancellationToken).ConfigureAwait(false);
        return GraphTriangles.Parse(Wire.Json(resp));
    }

    /// <summary>The nodes whose neighbour sets most resemble the given node's, best first.</summary>
    public async Task<IReadOnlyList<GraphScore>> GraphNodeSimilarityAsync(
        string graph, string node, GraphDirection direction = GraphDirection.Both, string? label = null,
        GraphSimilarityMetric metric = GraphSimilarityMetric.Jaccard, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["node"] = Wire.Require(node, nameof(node)),
            ["direction"] = direction.Wire(),
            ["label"] = label,
            ["metric"] = metric.Wire(),
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "NodeSimilarity", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GraphScore>();
        foreach (var el in Wire.Items(Wire.Json(resp), "results")) list.Add(GraphScore.Parse(el));
        return list;
    }

    /// <summary>Check a graph's stored records against each other and against the resident mirror: dangling
    /// edges, undecodable records, records stored under another id, and any disagreement between
    /// mirror and storage. Returned as the server's own JSON object.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> GraphCheckConsistencyAsync(
        string graph,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "CheckConsistency", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Index node properties for finding nodes by value. With one property it is a property index,
    /// with several a composite one; label limits it to nodes carrying that label.</summary>
    public Task<Response> GraphCreateNodeIndexAsync(
        string graph, string name, IEnumerable<string> properties, string? label = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["name"] = Wire.Require(name, nameof(name)),
            ["label"] = label,
            ["properties"] = Wire.StringArray(properties, nameof(properties)),
        };
        return RequestAsync(Wire.Op("Graph", "CreateNodeIndex", body), database, cancellationToken);
    }

    /// <summary>Enforce a rule on a property of every node, or with the edge target every relationship,
    /// carrying a label. Refused when a stored record already breaks it; afterwards every write
    /// that would break it is refused.</summary>
    public Task<Response> GraphCreateConstraintAsync(
        string graph, string name, string label, string property, GraphConstraintKind kind,
        GraphConstraintTarget target = GraphConstraintTarget.Node,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["name"] = Wire.Require(name, nameof(name)),
            ["label"] = Wire.Require(label, nameof(label)),
            ["property"] = Wire.Require(property, nameof(property)),
            ["kind"] = kind.Wire(),
            ["target"] = target.Wire(),
        };
        return RequestAsync(Wire.Op("Graph", "CreateConstraint", body), database, cancellationToken);
    }

    /// <summary>Drop an index or a constraint by name.</summary>
    public Task<Response> GraphDropSchemaObjectAsync(
        string graph, string name,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["name"] = Wire.Require(name, nameof(name)),
        };
        return RequestAsync(Wire.Op("Graph", "DropSchemaObject", body), database, cancellationToken);
    }

    /// <summary>A graph's indexes and constraints.</summary>
    public async Task<GraphSchemaObjects> GraphListSchemaObjectsAsync(
        string graph,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "ListSchemaObjects", body), database, cancellationToken).ConfigureAwait(false);
        return GraphSchemaObjects.Parse(Wire.Json(resp));
    }

    /// <summary>Nodes with the label (when given) whose properties equal the given values, in id order,
    /// answered from an index that covers the request, the label index, or a scan; the result says
    /// which.</summary>
    public async Task<GraphFindResult> GraphFindNodesAsync(
        string graph, string? label = null, IReadOnlyDictionary<string, object?>? properties = null,
        int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["label"] = label,
            ["limit"] = limit,
        };
        if (properties is not null) body["properties"] = Wire.ObjectNode(properties);
        var resp = await RequestAsync(Wire.Op("Graph", "FindNodes", body), database, cancellationToken).ConfigureAwait(false);
        return GraphFindResult.Parse(Wire.Json(resp));
    }

    /// <summary>Import nodes and edges from CSV text, as one atomic batch, so constraints apply.</summary>
    public async Task<GraphBatchResult> GraphImportCsvAsync(
        string graph, string? nodes = null, string? edges = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["nodes"] = nodes,
            ["edges"] = edges,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "ImportCsv", body), database, cancellationToken).ConfigureAwait(false);
        return GraphBatchResult.Parse(Wire.Json(resp));
    }

    /// <summary>PageRank over edge direction: the top limit nodes by rank, best first. damping must lie in
    /// [0, 1).</summary>
    public async Task<IReadOnlyList<GraphScore>> GraphPageRankAsync(
        string graph, double? damping = null, int? iterations = null, double? tolerance = null,
        string? label = null, int? limit = null,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["damping"] = damping,
            ["iterations"] = iterations,
            ["tolerance"] = tolerance,
            ["label"] = label,
            ["limit"] = limit,
        };
        var resp = await RequestAsync(Wire.Op("Graph", "PageRank", body), database, cancellationToken).ConfigureAwait(false);
        var list = new List<GraphScore>();
        foreach (var el in Wire.Items(Wire.Json(resp), "ranks")) list.Add(GraphScore.Parse(el));
        return list;
    }

    /// <summary>Run a Cypher write: CREATE, MERGE, SET, REMOVE or DELETE, optionally after MATCH and WHERE.
    /// Inside a graph transaction the statement is queued rather than applied. Returned as the
    /// server's own JSON object: counters when applied, the queue length when queued.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> GraphExecuteAsync(
        string graph, string cypher,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
            ["cypher"] = Wire.Require(cypher, nameof(cypher)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "Execute", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.ToDictionary(Wire.Json(resp));
    }

    /// <summary>Open a transaction on a graph and return its id. An Execute that carries the id is queued
    /// rather than applied.</summary>
    public async Task<string> GraphBeginTransactionAsync(
        string graph,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        var resp = await RequestAsync(Wire.Op("Graph", "BeginTransaction", body), database, cancellationToken).ConfigureAwait(false);
        return Wire.Str(Wire.Json(resp), "transaction");
    }

    /// <summary>Apply every queued statement of a transaction as one unit: all of them or none. Returned as
    /// the server's own JSON object of counters.</summary>
    public async Task<IReadOnlyDictionary<string, object?>> GraphCommitTransactionAsync(
        string graph, string txn,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        Wire.Require(txn, nameof(txn));
        try
        {
            var resp = await RequestAsync(Wire.Op("Graph", "CommitTransaction", body), database, txn, cancellationToken).ConfigureAwait(false);
            return Wire.ToDictionary(Wire.Json(resp));
        }
        finally
        {
            if (RequestTxn == txn) RequestTxn = null;
        }
    }

    /// <summary>Discard a transaction and its queued statements.</summary>
    public async Task<Response> GraphRollbackTransactionAsync(
        string graph, string txn,
        string database = "main", CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["graph"] = Wire.Require(graph, nameof(graph)),
        };
        Wire.Require(txn, nameof(txn));
        try
        {
            var resp = await RequestAsync(Wire.Op("Graph", "RollbackTransaction", body), database, txn, cancellationToken).ConfigureAwait(false);
            return resp;
        }
        finally
        {
            if (RequestTxn == txn) RequestTxn = null;
        }
    }

    private static GraphTraversal Traversal(JsonElement json)
    {
        var nodes = new List<GraphTraversalNode>();
        foreach (var el in Wire.Items(json, "nodes")) nodes.Add(GraphTraversalNode.Parse(el));
        return new GraphTraversal(
            Wire.Str(json, "start"),
            EnumWire.Direction(Wire.Str(json, "direction")),
            Wire.Num(json, "max_depth"),
            Wire.Num(json, "limit"),
            Wire.Bool(json, "truncated"),
            nodes);
    }

    private static JsonObject GraphId(string graph, string id) => new()
    {
        ["graph"] = Wire.Require(graph, nameof(graph)),
        ["id"] = Wire.Require(id, nameof(id)),
    };

    private static JsonObject Page(string graph, int? limit, int? offset) => new()
    {
        ["graph"] = Wire.Require(graph, nameof(graph)),
        ["limit"] = limit,
        ["offset"] = offset,
    };

    private static JsonObject FromTo(string graph, string from, string to, GraphDirection direction, string? label) => new()
    {
        ["graph"] = Wire.Require(graph, nameof(graph)),
        ["from"] = Wire.Require(from, nameof(from)),
        ["to"] = Wire.Require(to, nameof(to)),
        ["direction"] = direction.Wire(),
        ["label"] = label,
    };
}
