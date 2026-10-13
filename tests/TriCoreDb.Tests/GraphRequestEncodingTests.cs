using TriCoreDb.Tests.Support;

namespace TriCoreDb.Tests;

/// <summary>
/// The request each graph method added for server 0.1.0-rc.3 puts on the wire, field for field.
/// The peer answers with a payload captured from a real server, so the same call also
/// proves the method can read what the server sends back.
/// </summary>
public class GraphRequestEncodingTests
{
    [Fact]
    public async Task AddMany_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"atomic":true,"edges":5,"nodes":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphAddManyAsync("s_graph", new[] { new GraphNode("a", new[] { "P" }, new Dictionary<string, object?> { ["k"] = "v" }) }, edges: new[] { new GraphEdge("e", "a", "b", "K", new Dictionary<string, object?> { ["k"] = "v" }) });
        peer.AssertSent("""{"Graph":{"AddMany":{"graph":"s_graph","nodes":[{"id":"a","labels":["P"],"properties":{"k":"v"}}],"edges":[{"id":"e","from":"a","to":"b","label":"K","properties":{"k":"v"}}]}}}""");
    }

    [Fact]
    public async Task AddMany_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"atomic":true,"edges":5,"nodes":5}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphAddManyAsync("s_graph", new[] { new GraphNode("a", new[] { "P" }, new Dictionary<string, object?> { ["k"] = "v" }) });
        peer.AssertSent("""{"Graph":{"AddMany":{"graph":"s_graph","nodes":[{"id":"a","labels":["P"],"properties":{"k":"v"}}],"edges":[]}}}""");
    }

    [Fact]
    public async Task RemoveMany_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"atomic":true,"edges_removed":1,"nodes_removed":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphRemoveManyAsync("s_graph", new[] { "a", "b" }, edges: new[] { "a", "b" }, detach: true);
        peer.AssertSent("""{"Graph":{"RemoveMany":{"graph":"s_graph","nodes":["a","b"],"edges":["a","b"],"detach":true}}}""");
    }

    [Fact]
    public async Task RemoveMany_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"atomic":true,"edges_removed":1,"nodes_removed":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphRemoveManyAsync("s_graph", new[] { "a", "b" });
        peer.AssertSent("""{"Graph":{"RemoveMany":{"graph":"s_graph","nodes":["a","b"],"edges":[],"detach":false}}}""");
    }

    [Fact]
    public async Task UpdateNode_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"id":"a","labels":["R"],"properties":{"city":"X","name":"A"}}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphUpdateNodeAsync("s_graph", "s_id", properties: new Dictionary<string, object?> { ["k"] = "v" }, addLabels: new[] { "a", "b" }, removeLabels: new[] { "a", "b" });
        peer.AssertSent("""{"Graph":{"UpdateNode":{"graph":"s_graph","id":"s_id","properties":{"k":"v"},"add_labels":["a","b"],"remove_labels":["a","b"]}}}""");
    }

    [Fact]
    public async Task UpdateNode_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"id":"a","labels":["R"],"properties":{"city":"X","name":"A"}}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphUpdateNodeAsync("s_graph", "s_id");
        peer.AssertSent("""{"Graph":{"UpdateNode":{"graph":"s_graph","id":"s_id","add_labels":[],"remove_labels":[]}}}""");
    }

    [Fact]
    public async Task UpdateEdge_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"from":"a","id":"ab","label":"M","properties":{"weight":3},"to":"b"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphUpdateEdgeAsync("s_graph", "s_id", properties: new Dictionary<string, object?> { ["k"] = "v" }, label: "s_label");
        peer.AssertSent("""{"Graph":{"UpdateEdge":{"graph":"s_graph","id":"s_id","properties":{"k":"v"},"label":"s_label"}}}""");
    }

    [Fact]
    public async Task UpdateEdge_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"from":"a","id":"ab","label":"M","properties":{"weight":3},"to":"b"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphUpdateEdgeAsync("s_graph", "s_id");
        peer.AssertSent("""{"Graph":{"UpdateEdge":{"graph":"s_graph","id":"s_id","label":null}}}""");
    }

    [Fact]
    public async Task Copy_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"copied":true,"edges":0,"nodes":2,"to":"b"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCopyAsync("s_graph", "s_to");
        peer.AssertSent("""{"Graph":{"CopyGraph":{"graph":"s_graph","to":"s_to"}}}""");
    }

    [Fact]
    public async Task Dfs_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"direction":"outgoing","limit":100,"max_depth":3,"nodes":[{"depth":0,"id":"a","labels":["R"],"properties":{"name":"A"}},{"depth":1,"id":"c","labels":["P","Q"],"properties":null}],"order":"depth_first","start":"a","truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphDfsAsync("s_graph", "s_start", direction: GraphDirection.Both, label: "s_label", maxDepth: 3, limit: 3);
        peer.AssertSent("""{"Graph":{"Dfs":{"graph":"s_graph","start":"s_start","direction":"both","label":"s_label","max_depth":3,"limit":3}}}""");
    }

    [Fact]
    public async Task Dfs_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":2,"direction":"outgoing","limit":100,"max_depth":3,"nodes":[{"depth":0,"id":"a","labels":["R"],"properties":{"name":"A"}},{"depth":1,"id":"c","labels":["P","Q"],"properties":null}],"order":"depth_first","start":"a","truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphDfsAsync("s_graph", "s_start");
        peer.AssertSent("""{"Graph":{"Dfs":{"graph":"s_graph","start":"s_start","direction":"outgoing","label":null,"max_depth":null,"limit":null}}}""");
    }

    [Fact]
    public async Task ConnectedComponents_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"components":[{"nodes":["a","b"],"size":2,"truncated":false}],"count":2,"kind":"weak","largest":4,"truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphConnectedComponentsAsync("s_graph", kind: GraphComponentKind.Strong, label: "s_label", limit: 3);
        peer.AssertSent("""{"Graph":{"ConnectedComponents":{"graph":"s_graph","kind":"strong","label":"s_label","limit":3}}}""");
    }

    [Fact]
    public async Task ConnectedComponents_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"components":[{"nodes":["a","b"],"size":2,"truncated":false}],"count":2,"kind":"weak","largest":4,"truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphConnectedComponentsAsync("s_graph");
        peer.AssertSent("""{"Graph":{"ConnectedComponents":{"graph":"s_graph","kind":"weak","label":null,"limit":null}}}""");
    }

    [Fact]
    public async Task DetectCycle_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"cycle":{"edges":["ab","bc","ca"],"nodes":["a","b","c"]},"directed":true,"hasCycle":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphDetectCycleAsync("s_graph", directed: false, label: "s_label");
        peer.AssertSent("""{"Graph":{"DetectCycle":{"graph":"s_graph","directed":false,"label":"s_label"}}}""");
    }

    [Fact]
    public async Task DetectCycle_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"cycle":{"edges":["ab","bc","ca"],"nodes":["a","b","c"]},"directed":true,"hasCycle":true}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphDetectCycleAsync("s_graph");
        peer.AssertSent("""{"Graph":{"DetectCycle":{"graph":"s_graph","directed":true,"label":null}}}""");
    }

    [Fact]
    public async Task Stats_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"avgOutDegree":1.0,"danglingEdges":0,"edgeTypes":{"K":4},"edges":5,"isolatedNodes":1,"maxInDegree":2,"maxOutDegree":2,"nodeLabels":{"P":2},"nodes":5,"selfLoops":0,"unlabeledNodes":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphStatsAsync("s_graph");
        peer.AssertSent("""{"Graph":{"GraphStats":{"graph":"s_graph"}}}""");
    }

    [Fact]
    public async Task Subgraph_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"direction":"both","edge_count":1,"edges":[{"from":"a","id":"ab","label":"K","properties":null,"to":"b"}],"edges_truncated":false,"limit":1000,"max_depth":1,"node_count":2,"nodes":[{"depth":0,"id":"a","labels":[],"properties":{}},{"depth":1,"id":"b","labels":[],"properties":null}],"nodes_truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphSubgraphAsync("s_graph", new[] { "a", "b" }, direction: GraphDirection.Outgoing, label: "s_label", maxDepth: 3, limit: 3);
        peer.AssertSent("""{"Graph":{"Subgraph":{"graph":"s_graph","seeds":["a","b"],"direction":"outgoing","label":"s_label","max_depth":3,"limit":3}}}""");
    }

    [Fact]
    public async Task Subgraph_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"direction":"both","edge_count":1,"edges":[{"from":"a","id":"ab","label":"K","properties":null,"to":"b"}],"edges_truncated":false,"limit":1000,"max_depth":1,"node_count":2,"nodes":[{"depth":0,"id":"a","labels":[],"properties":{}},{"depth":1,"id":"b","labels":[],"properties":null}],"nodes_truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphSubgraphAsync("s_graph", new[] { "a", "b" });
        peer.AssertSent("""{"Graph":{"Subgraph":{"graph":"s_graph","seeds":["a","b"],"direction":"both","label":null,"max_depth":null,"limit":null}}}""");
    }

    [Fact]
    public async Task Schema_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"edge_types":[{"count":4,"properties":[],"type":"K"}],"edges":5,"node_labels":[{"count":2,"label":"P","properties":[]}],"nodes":5,"unlabeled_nodes":{"count":2,"properties":[]}}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphSchemaAsync("s_graph");
        peer.AssertSent("""{"Graph":{"GraphSchema":{"graph":"s_graph"}}}""");
    }

    [Fact]
    public async Task KShortestPaths_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"direction":"outgoing","from":"a","k":3,"paths":[{"cost":2.0,"edges":["ab","bc"],"hops":2,"nodes":["a","b","c"]}],"to":"c","weight_property":null}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphKShortestPathsAsync("s_graph", "s_from", "s_to", k: 3, direction: GraphDirection.Both, label: "s_label", weightProperty: "s_weight_property");
        peer.AssertSent("""{"Graph":{"KShortestPaths":{"graph":"s_graph","from":"s_from","to":"s_to","k":3,"direction":"both","label":"s_label","weight_property":"s_weight_property"}}}""");
    }

    [Fact]
    public async Task KShortestPaths_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"direction":"outgoing","from":"a","k":3,"paths":[{"cost":2.0,"edges":["ab","bc"],"hops":2,"nodes":["a","b","c"]}],"to":"c","weight_property":null}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphKShortestPathsAsync("s_graph", "s_from", "s_to");
        peer.AssertSent("""{"Graph":{"KShortestPaths":{"graph":"s_graph","from":"s_from","to":"s_to","k":null,"direction":"outgoing","label":null,"weight_property":null}}}""");
    }

    [Fact]
    public async Task AllPaths_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"complete":true,"count":1,"direction":"outgoing","from":"a","limit":100,"max_depth":5,"paths":[{"cost":1.0,"edges":["ac"],"hops":1,"nodes":["a","c"]}],"stopped_by":null,"to":"c"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphAllPathsAsync("s_graph", "s_from", "s_to", direction: GraphDirection.Both, label: "s_label", maxDepth: 3, limit: 3);
        peer.AssertSent("""{"Graph":{"AllPaths":{"graph":"s_graph","from":"s_from","to":"s_to","direction":"both","label":"s_label","max_depth":3,"limit":3}}}""");
    }

    [Fact]
    public async Task AllPaths_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"complete":true,"count":1,"direction":"outgoing","from":"a","limit":100,"max_depth":5,"paths":[{"cost":1.0,"edges":["ac"],"hops":1,"nodes":["a","c"]}],"stopped_by":null,"to":"c"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphAllPathsAsync("s_graph", "s_from", "s_to");
        peer.AssertSent("""{"Graph":{"AllPaths":{"graph":"s_graph","from":"s_from","to":"s_to","direction":"outgoing","label":null,"max_depth":null,"limit":null}}}""");
    }

    [Fact]
    public async Task Centrality_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"directed":true,"measure":"betweenness","nodes":5,"results":[{"id":"c","score":0.25},{"id":"b","score":0.0}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCentralityAsync("s_graph", GraphCentralityMeasure.Closeness, directed: false, label: "s_label", limit: 3, iterations: 3, tolerance: 1.5);
        peer.AssertSent("""{"Graph":{"Centrality":{"graph":"s_graph","measure":"closeness","directed":false,"label":"s_label","limit":3,"iterations":3,"tolerance":1.5}}}""");
    }

    [Fact]
    public async Task Centrality_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"directed":true,"measure":"betweenness","nodes":5,"results":[{"id":"c","score":0.25},{"id":"b","score":0.0}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCentralityAsync("s_graph", GraphCentralityMeasure.Closeness);
        peer.AssertSent("""{"Graph":{"Centrality":{"graph":"s_graph","measure":"closeness","directed":true,"label":null,"limit":null,"iterations":null,"tolerance":null}}}""");
    }

    [Fact]
    public async Task Communities_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"algorithm":"louvain","communities":[{"nodes":["a","b"],"size":2,"truncated":false}],"converged":true,"count":3,"iterations":3,"modularity":0.0}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCommunitiesAsync("s_graph", label: "s_label", iterations: 3, limit: 3);
        peer.AssertSent("""{"Graph":{"Communities":{"graph":"s_graph","label":"s_label","iterations":3,"limit":3}}}""");
    }

    [Fact]
    public async Task Communities_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"algorithm":"louvain","communities":[{"nodes":["a","b"],"size":2,"truncated":false}],"converged":true,"count":3,"iterations":3,"modularity":0.0}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCommunitiesAsync("s_graph");
        peer.AssertSent("""{"Graph":{"Communities":{"graph":"s_graph","label":null,"iterations":null,"limit":null}}}""");
    }

    [Fact]
    public async Task TriangleCount_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"average_clustering":0.5,"nodes":[{"clustering":1.0,"id":"a","triangles":1}],"transitivity":0.6,"triangles":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphTriangleCountAsync("s_graph", label: "s_label", limit: 3);
        peer.AssertSent("""{"Graph":{"TriangleCount":{"graph":"s_graph","label":"s_label","limit":3}}}""");
    }

    [Fact]
    public async Task TriangleCount_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"average_clustering":0.5,"nodes":[{"clustering":1.0,"id":"a","triangles":1}],"transitivity":0.6,"triangles":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphTriangleCountAsync("s_graph");
        peer.AssertSent("""{"Graph":{"TriangleCount":{"graph":"s_graph","label":null,"limit":null}}}""");
    }

    [Fact]
    public async Task NodeSimilarity_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"direction":"both","metric":"jaccard","node":"a","results":[{"id":"d","score":0.5}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphNodeSimilarityAsync("s_graph", "s_node", direction: GraphDirection.Outgoing, label: "s_label", metric: GraphSimilarityMetric.Overlap, limit: 3);
        peer.AssertSent("""{"Graph":{"NodeSimilarity":{"graph":"s_graph","node":"s_node","direction":"outgoing","label":"s_label","metric":"overlap","limit":3}}}""");
    }

    [Fact]
    public async Task NodeSimilarity_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"direction":"both","metric":"jaccard","node":"a","results":[{"id":"d","score":0.5}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphNodeSimilarityAsync("s_graph", "s_node");
        peer.AssertSent("""{"Graph":{"NodeSimilarity":{"graph":"s_graph","node":"s_node","direction":"both","label":null,"metric":"jaccard","limit":null}}}""");
    }

    [Fact]
    public async Task CheckConsistency_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"consistent":true,"dangling_edges":{"count":0,"listed":[]},"edges":5,"mirror":{"differences":{"count":0,"listed":[]},"loaded":true},"misfiled":{"count":0,"listed":[]},"nodes":5,"undecodable":{"count":0,"listed":[]}}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCheckConsistencyAsync("s_graph");
        peer.AssertSent("""{"Graph":{"CheckConsistency":{"graph":"s_graph"}}}""");
    }

    [Fact]
    public async Task CreateNodeIndex_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"created":true,"name":"by_name"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCreateNodeIndexAsync("s_graph", "s_name", new[] { "a", "b" }, label: "s_label");
        peer.AssertSent("""{"Graph":{"CreateNodeIndex":{"graph":"s_graph","name":"s_name","label":"s_label","properties":["a","b"]}}}""");
    }

    [Fact]
    public async Task CreateNodeIndex_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"created":true,"name":"by_name"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCreateNodeIndexAsync("s_graph", "s_name", new[] { "a", "b" });
        peer.AssertSent("""{"Graph":{"CreateNodeIndex":{"graph":"s_graph","name":"s_name","label":null,"properties":["a","b"]}}}""");
    }

    [Fact]
    public async Task CreateConstraint_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"created":true,"kind":"unique","name":"uniq_name","target":"node"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCreateConstraintAsync("s_graph", "s_name", "s_label", "s_property", GraphConstraintKind.Required, target: GraphConstraintTarget.Edge);
        peer.AssertSent("""{"Graph":{"CreateConstraint":{"graph":"s_graph","name":"s_name","label":"s_label","property":"s_property","kind":"required","target":"edge"}}}""");
    }

    [Fact]
    public async Task CreateConstraint_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"created":true,"kind":"unique","name":"uniq_name","target":"node"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCreateConstraintAsync("s_graph", "s_name", "s_label", "s_property", GraphConstraintKind.Required);
        peer.AssertSent("""{"Graph":{"CreateConstraint":{"graph":"s_graph","name":"s_name","label":"s_label","property":"s_property","kind":"required","target":"node"}}}""");
    }

    [Fact]
    public async Task DropSchemaObject_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"dropped":true,"name":"by_two"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphDropSchemaObjectAsync("s_graph", "s_name");
        peer.AssertSent("""{"Graph":{"DropSchemaObject":{"graph":"s_graph","name":"s_name"}}}""");
    }

    [Fact]
    public async Task ListSchemaObjects_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"constraints":[{"kind":"unique","label":"P","name":"uniq_name","property":"name","target":"node"}],"indexes":[{"label":"P","name":"by_name","properties":["name"]},{"label":null,"name":"by_two","properties":["name","age"]}]}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphListSchemaObjectsAsync("s_graph");
        peer.AssertSent("""{"Graph":{"ListSchemaObjects":{"graph":"s_graph"}}}""");
    }

    [Fact]
    public async Task FindNodes_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"nodes":[{"id":"b","labels":["P"],"properties":{"name":"B"}}],"plan":"index `by_name`","truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphFindNodesAsync("s_graph", label: "s_label", properties: new Dictionary<string, object?> { ["k"] = "v" }, limit: 3);
        peer.AssertSent("""{"Graph":{"FindNodes":{"graph":"s_graph","label":"s_label","properties":{"k":"v"},"limit":3}}}""");
    }

    [Fact]
    public async Task FindNodes_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"count":1,"nodes":[{"id":"b","labels":["P"],"properties":{"name":"B"}}],"plan":"index `by_name`","truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphFindNodesAsync("s_graph");
        peer.AssertSent("""{"Graph":{"FindNodes":{"graph":"s_graph","label":null,"limit":null}}}""");
    }

    [Fact]
    public async Task ImportCsv_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"atomic":true,"edges":1,"nodes":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphImportCsvAsync("s_graph", nodes: "s_nodes", edges: "s_edges");
        peer.AssertSent("""{"Graph":{"ImportCsv":{"graph":"s_graph","nodes":"s_nodes","edges":"s_edges"}}}""");
    }

    [Fact]
    public async Task ImportCsv_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"atomic":true,"edges":1,"nodes":2}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphImportCsvAsync("s_graph");
        peer.AssertSent("""{"Graph":{"ImportCsv":{"graph":"s_graph","nodes":null,"edges":null}}}""");
    }

    [Fact]
    public async Task PageRank_sends_every_field()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"converged":true,"count":2,"damping":0.85,"iterations":19,"ranks":[{"id":"c","score":0.25}],"truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphPageRankAsync("s_graph", damping: 0.5, iterations: 3, tolerance: 0.25, label: "s_label", limit: 3);
        peer.AssertSent("""{"Graph":{"PageRank":{"graph":"s_graph","damping":0.5,"iterations":3,"tolerance":0.25,"label":"s_label","limit":3}}}""");
    }

    [Fact]
    public async Task PageRank_sends_only_what_is_required()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"converged":true,"count":2,"damping":0.85,"iterations":19,"ranks":[{"id":"c","score":0.25}],"truncated":false}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphPageRankAsync("s_graph");
        peer.AssertSent("""{"Graph":{"PageRank":{"graph":"s_graph","damping":null,"iterations":null,"tolerance":null,"label":null,"limit":null}}}""");
    }

    [Fact]
    public async Task Execute_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"graph":"g","labelsAdded":0,"labelsRemoved":0,"nodesCreated":1,"nodesDeleted":0,"propertiesSet":0,"relationshipsCreated":0,"relationshipsDeleted":0,"statements":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphExecuteAsync("s_graph", "s_cypher");
        peer.AssertSent("""{"Graph":{"Execute":{"graph":"s_graph","cypher":"s_cypher"}}}""");
    }

    [Fact]
    public async Task BeginTransaction_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"transaction":"gtx-1-1"}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphBeginTransactionAsync("s_graph");
        peer.AssertSent("""{"Graph":{"BeginTransaction":{"graph":"s_graph"}}}""");
    }

    [Fact]
    public async Task CommitTransaction_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"committed":1,"cypher":"CREATE (n:P)","graph":"g","labelsAdded":0,"labelsRemoved":0,"nodesCreated":1,"nodesDeleted":0,"propertiesSet":0,"relationshipsCreated":0,"relationshipsDeleted":0,"statements":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphCommitTransactionAsync("s_graph", "tx-1");
        peer.AssertSent("""{"Graph":{"CommitTransaction":{"graph":"s_graph"}}}""", txn: "tx-1");
    }

    [Fact]
    public async Task RollbackTransaction_sends_its_fields()
    {
        await using var peer = RecordingPeer.Answering("""{"Json":{"rolled_back":1}}""");
        await using var db = await peer.ConnectAsync();
        await db.GraphRollbackTransactionAsync("s_graph", "tx-1");
        peer.AssertSent("""{"Graph":{"RollbackTransaction":{"graph":"s_graph"}}}""", txn: "tx-1");
    }
}
