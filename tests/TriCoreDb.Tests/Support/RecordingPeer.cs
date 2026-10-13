using System.Text.Json;

namespace TriCoreDb.Tests.Support;

/// <summary>
/// A peer that completes the handshake, records every request the driver sends, and
/// answers each one the same way. What a typed method puts on the wire is then read
/// back from the real frame bytes rather than from the method's own idea of them.
/// </summary>
internal sealed class RecordingPeer : IAsyncDisposable
{
    private readonly ScriptedPeer _peer;

    private RecordingPeer(string response)
    {
        _peer = ScriptedPeer.Start(async (p, s) =>
        {
            await p.HandshakeAsync(s, TriCoreClient.Features);
            while (true)
            {
                var (tag, _) = await p.ExpectFrameAsync(s);
                if (tag == ScriptedPeer.TagClose)
                {
                    // BYE, so the driver's close does not sit out its timeout.
                    await ScriptedPeer.WriteFrameAsync(s, 10, "{}");
                    return;
                }
                if (tag != ScriptedPeer.TagRequest) continue;
                await ScriptedPeer.WriteFrameAsync(s, ScriptedPeer.TagResponse, response);
            }
        });
    }

    /// <summary>Answer every request <c>ok</c> with <paramref name="dataJson"/> as its payload.</summary>
    public static RecordingPeer Answering(string dataJson) =>
        new($$"""{"request_id":"r","status":"ok","data":{{dataJson}}}""");

    /// <summary>Refuse every request, as a server without the operation's prerequisite does.</summary>
    public static RecordingPeer Refusing() =>
        new("""{"request_id":"r","status":"error","data":{"Message":"invalid request: refused"}}""");

    public Task<TriCoreClient> ConnectAsync() => _peer.ConnectAsync();

    /// <summary>
    /// The last request's <c>op</c> is exactly <paramref name="expectedOp"/>, and it named
    /// <paramref name="txn"/> in its options (or no transaction at all).
    /// </summary>
    public void AssertSent(string expectedOp, string? txn = null)
    {
        byte[] body;
        lock (_peer.Received)
            body = _peer.Received.Last(f => f.Tag == ScriptedPeer.TagRequest).Body;
        using var sent = JsonDocument.Parse(body);
        using var want = JsonDocument.Parse(expectedOp);
        var op = sent.RootElement.GetProperty("op");
        var difference = Difference(want.RootElement, op, "op");
        Assert.True(difference is null, $"{difference}\n  sent:     {op.GetRawText()}\n  expected: {expectedOp}");

        string? sentTxn = null;
        if (sent.RootElement.TryGetProperty("options", out var options) && options.TryGetProperty("txn", out var t))
            sentTxn = t.GetString();
        Assert.Equal(txn, sentTxn);
    }

    // Field order is not part of the contract; everything else is. A number must agree
    // in value and in kind: the server refuses `1.0` where it declares an integer.
    private static string? Difference(JsonElement want, JsonElement got, string path)
    {
        if (want.ValueKind != got.ValueKind)
            return $"{path}: expected {want.ValueKind}, sent {got.ValueKind}";
        switch (want.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in want.EnumerateObject())
                {
                    if (!got.TryGetProperty(p.Name, out var g)) return $"{path}.{p.Name}: not sent";
                    if (Difference(p.Value, g, $"{path}.{p.Name}") is { } d) return d;
                }
                foreach (var p in got.EnumerateObject())
                    if (!want.TryGetProperty(p.Name, out _)) return $"{path}.{p.Name}: sent but not expected";
                return null;
            case JsonValueKind.Array:
                if (want.GetArrayLength() != got.GetArrayLength())
                    return $"{path}: expected {want.GetArrayLength()} elements, sent {got.GetArrayLength()}";
                for (var i = 0; i < want.GetArrayLength(); i++)
                    if (Difference(want[i], got[i], $"{path}[{i}]") is { } d) return d;
                return null;
            case JsonValueKind.Number:
                if (want.GetDouble() != got.GetDouble())
                    return $"{path}: expected {want.GetRawText()}, sent {got.GetRawText()}";
                if (IsInteger(want) && !IsInteger(got))
                    return $"{path}: expected the integer {want.GetRawText()}, sent {got.GetRawText()}";
                return null;
            case JsonValueKind.String:
                return want.GetString() == got.GetString() ? null : $"{path}: expected \"{want.GetString()}\", sent \"{got.GetString()}\"";
            default:
                return null;
        }
    }

    private static bool IsInteger(JsonElement number) => number.GetRawText().IndexOfAny(new[] { '.', 'e', 'E' }) < 0;

    public ValueTask DisposeAsync() => _peer.DisposeAsync();
}
