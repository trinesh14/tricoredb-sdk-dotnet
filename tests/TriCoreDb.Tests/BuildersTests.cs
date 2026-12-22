namespace TriCoreDb.Tests;

/// <summary>
/// The 1.0 document filter and aggregation-stage builders serialize to the server's
/// externally-tagged wire form. <c>ToWire()</c> is internal, visible here through
/// <c>InternalsVisibleTo</c>.
/// </summary>
public class BuildersTests
{
    private static string Wire(DocumentFilter f) => f.ToWire().ToJsonString();

    private static string Wire(AggregateStage s) => s.ToWire().ToJsonString();

    [Fact]
    public void Filter_builders_serialize_to_the_wire_form()
    {
        Assert.Equal("""{"Nin":{"field":"a","values":[1,2]}}""", Wire(DocumentFilter.Nin("a", new object?[] { 1, 2 })));
        Assert.Equal("""{"ContainsAll":{"field":"tags","values":["x","y"]}}""", Wire(DocumentFilter.ContainsAll("tags", new object?[] { "x", "y" })));
        Assert.Equal("""{"Exists":{"field":"a","exists":true}}""", Wire(DocumentFilter.Exists("a")));
        Assert.Equal("""{"Regex":{"field":"a","pattern":"^x","case_insensitive":true}}""", Wire(DocumentFilter.Regex("a", "^x", caseInsensitive: true)));
        Assert.Equal("""{"Prefix":{"field":"a","prefix":"x","case_insensitive":false}}""", Wire(DocumentFilter.Prefix("a", "x")));
        Assert.Equal("""{"Text":{"field":"a","query":"hi there","match_all":true}}""", Wire(DocumentFilter.Text("a", "hi there", matchAll: true)));
        Assert.Equal("""{"ElemMatch":{"field":"a","filter":{"Eq":{"field":"b","value":1}}}}""", Wire(DocumentFilter.ElemMatch("a", DocumentFilter.Eq("b", 1))));
        Assert.Equal("""{"Size":{"field":"a","size":3}}""", Wire(DocumentFilter.Size("a", 3)));
        Assert.Equal("""{"Type":{"field":"a","types":["String","Null"]}}""", Wire(DocumentFilter.Type("a", "String", "Null")));
        Assert.Equal("""{"GeoBox":{"field":"p","min":[1.5,2.5],"max":[3.5,4.5]}}""", Wire(DocumentFilter.GeoBox("p", 1.5, 2.5, 3.5, 4.5)));
        Assert.Equal("""{"GeoNear":{"field":"p","center":[1.5,2.5],"radius_m":500.5}}""", Wire(DocumentFilter.GeoNear("p", 1.5, 2.5, 500.5)));
        Assert.Equal("""{"Collated":{"collation":{"case_insensitive":true,"numeric":false},"filter":{"Eq":{"field":"a","value":1}}}}""", Wire(DocumentFilter.Collated(DocumentFilter.Eq("a", 1), caseInsensitive: true)));
        Assert.Equal("""{"Or":[{"Eq":{"field":"a","value":1}},{"Eq":{"field":"b","value":2}}]}""", Wire(DocumentFilter.Or(DocumentFilter.Eq("a", 1), DocumentFilter.Eq("b", 2))));
        Assert.Equal("""{"Not":{"Eq":{"field":"a","value":1}}}""", Wire(DocumentFilter.Not(DocumentFilter.Eq("a", 1))));
    }

    [Fact]
    public void Stage_builders_serialize_to_the_wire_form()
    {
        Assert.Equal("""{"Set":{"n":1}}""", Wire(AggregateStage.Set(new Dictionary<string, object?> { ["n"] = 1 })));
        Assert.Equal("""{"Unwind":"tags"}""", Wire(AggregateStage.Unwind("tags")));
        Assert.Equal("""{"Unset":["a","b"]}""", Wire(AggregateStage.Unset("a", "b")));
        Assert.Equal("""{"ReplaceRoot":"inner"}""", Wire(AggregateStage.ReplaceRoot("inner")));
        Assert.Equal(
            """{"Bucket":{"group_by":"age","boundaries":[0,18,65],"default":null,"output":[]}}""",
            Wire(AggregateStage.Bucket("age", new object?[] { 0, 18, 65 })));
        Assert.Equal(
            """{"Lookup":{"from":"orders","local_field":"id","foreign_field":"user_id","as":"orders"}}""",
            Wire(AggregateStage.Lookup("orders", "id", "user_id", "orders")));
        Assert.Equal(
            """{"Facet":{"a":[{"Limit":1}]}}""",
            Wire(AggregateStage.Facet(new Dictionary<string, IEnumerable<AggregateStage>> { ["a"] = new[] { AggregateStage.Limit(1) } })));
        Assert.Equal(
            """{"GraphLookup":{"from":"people","start_with":"manager","connect_from_field":"manager","connect_to_field":"id","as":"chain","max_depth":3,"depth_field":"depth","restrict_search_with_match":{"Eq":{"field":"active","value":true}}}}""",
            Wire(AggregateStage.GraphLookup("people", "manager", "manager", "id", "chain", maxDepth: 3, depthField: "depth", restrictSearchWithMatch: DocumentFilter.Eq("active", true))));
        Assert.Equal(
            """{"GraphLookup":{"from":"people","start_with":"manager","connect_from_field":"manager","connect_to_field":"id","as":"chain","max_depth":null,"depth_field":null,"restrict_search_with_match":null}}""",
            Wire(AggregateStage.GraphLookup("people", "manager", "manager", "id", "chain")));
    }
}
