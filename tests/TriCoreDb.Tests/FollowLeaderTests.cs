using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace TriCoreDb.Tests;

/// <summary>
/// Following the leader: what the driver does with <c>not_leader</c> by default. Scripted
/// peers stand in for a follower and a leader; a real follower's refusal was applied nowhere,
/// which is what makes sending the request again safe.
/// </summary>
public class FollowLeaderTests
{
    /// <summary>A peer serving any number of connections; <c>reply(requestId, n)</c> answers
    /// the n-th request it has seen.</summary>
    private sealed class Peer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Func<string, int, string> _reply;
        private readonly object _lock = new();
        public int Connections;
        public readonly List<string> Users = new();
        public readonly List<string> RequestIds = new();

        public Peer(Func<string, int, string> reply)
        {
            _reply = reply;
            _listener.Start();
            _ = Task.Run(AcceptAsync);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public string Address => $"127.0.0.1:{Port}";

        public int Requests
        {
            get { lock (_lock) return RequestIds.Count; }
        }

        private async Task AcceptAsync()
        {
            while (true)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(); }
                catch { return; }
                Interlocked.Increment(ref Connections);
                _ = Task.Run(() => ServeAsync(client));
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using var _ = client;
            var s = client.GetStream();
            try
            {
                while (true)
                {
                    var header = new byte[6];
                    await s.ReadExactlyAsync(header);
                    var body = new byte[BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(2, 4))];
                    if (body.Length > 0) await s.ReadExactlyAsync(body);
                    var json = body.Length > 0 ? JsonNode.Parse(body) : null;
                    switch (header[1])
                    {
                        case 0:
                            await WriteAsync(s, 8, """{"ok":true,"features":7}""");
                            break;
                        case 1:
                            lock (_lock) Users.Add((string)json!["username"]!);
                            await WriteAsync(s, 9, """{"ok":true,"session_id":"s-1"}""");
                            break;
                        case 7:
                            await WriteAsync(s, 10, "{}");
                            return;
                        case 2:
                            var rid = (string)json!["request_id"]!;
                            int n;
                            lock (_lock)
                            {
                                RequestIds.Add(rid);
                                n = RequestIds.Count;
                            }
                            await WriteAsync(s, 3, _reply(rid, n));
                            break;
                    }
                }
            }
            catch
            {
                // The driver hanging up is the normal end.
            }
        }

        private static async Task WriteAsync(Stream s, byte tag, string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            var frame = new byte[6 + body.Length];
            frame[0] = 1;
            frame[1] = tag;
            BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(2, 4), (uint)body.Length);
            body.CopyTo(frame, 6);
            await s.WriteAsync(frame);
        }

        public ValueTask DisposeAsync()
        {
            _listener.Stop();
            return ValueTask.CompletedTask;
        }
    }

    private static string Ok(string rid) =>
        $$$"""{"request_id":"{{{rid}}}","status":"ok","data":{"Json":{"transaction":"began"}},"diagnostics":{}}""";

    private static string Refusal(string rid, string code, string? leader)
    {
        var hint = leader is null ? "" : $$$""","leader_hint":"{{{leader}}}" """.TrimEnd();
        return $$$"""{"request_id":"{{{rid}}}","status":"error","data":{"Message":"not the raft leader"},"diagnostics":{"error_code":"{{{code}}}"{{{hint}}}}}""";
    }

    private static async Task<TriCoreClient> ConnectAsync(Peer peer, string? user = null)
    {
        var db = await TriCoreClient.ConnectAsync("127.0.0.1", peer.Port, user, user is null ? null : "s");
        db.LeaderRetryDelay = TimeSpan.FromMilliseconds(1);
        return db;
    }

    [Fact]
    public async Task A_refused_request_goes_to_the_leader_and_stays_there()
    {
        await using var leader = new Peer((rid, _) => Ok(rid));
        await using var follower = new Peer((rid, _) => Refusal(rid, "not_leader", leader.Address));
        await using var db = await ConnectAsync(follower, "u");

        await db.ExecuteAsync("INSERT INTO t VALUES (1)");
        Assert.Equal(leader.Address, db.Address);
        await db.ExecuteAsync("INSERT INTO t VALUES (2)");

        Assert.Equal(1, follower.Requests);
        Assert.Equal(2, leader.Requests);
        Assert.Equal(1, leader.Connections);
        Assert.Equal(new[] { "u" }, leader.Users);
        Assert.Equal(follower.RequestIds[0], leader.RequestIds[0]);
    }

    [Fact]
    public async Task With_no_leader_named_the_driver_waits_and_asks_again()
    {
        await using var peer = new Peer((rid, n) => n < 3 ? Refusal(rid, "not_leader", null) : Ok(rid));
        await using var db = await ConnectAsync(peer);
        await db.ExecuteAsync("INSERT INTO t VALUES (1)");
        Assert.Equal(3, peer.Requests);
        Assert.Equal(1, peer.Connections);
    }

    [Fact]
    public async Task Retries_are_bounded_and_reported()
    {
        await using var peer = new Peer((rid, _) => Refusal(rid, "not_leader", null));
        await using var db = await ConnectAsync(peer);
        db.LeaderRetries = 2;
        var e = await Assert.ThrowsAsync<TriCoreException>(() => db.ExecuteAsync("INSERT INTO t VALUES (1)"));
        Assert.True(e.IsNotLeader);
        Assert.Contains("sent again 2 times", e.Message);
        Assert.Equal(3, peer.Requests);
    }

    [Fact]
    public async Task An_unreachable_leader_leaves_the_connection_where_it_was()
    {
        var dead = new TcpListener(IPAddress.Loopback, 0);
        dead.Start();
        var nowhere = $"127.0.0.1:{((IPEndPoint)dead.LocalEndpoint).Port}";
        dead.Stop();
        await using var peer = new Peer((rid, n) => n == 1 ? Refusal(rid, "not_leader", nowhere) : Ok(rid));
        await using var db = await ConnectAsync(peer);
        await db.ExecuteAsync("INSERT INTO t VALUES (1)");
        Assert.Equal(peer.Address, db.Address);
        Assert.Equal(2, peer.Requests);
    }

    [Fact]
    public async Task Nothing_is_sent_again_inside_a_session_transaction()
    {
        await using var peer = new Peer((rid, n) => n == 1 ? Ok(rid) : Refusal(rid, "not_leader", null));
        await using var db = await ConnectAsync(peer);
        await db.BeginAsync();
        var e = await Assert.ThrowsAsync<TriCoreException>(() => db.ExecuteAsync("INSERT INTO t VALUES (1)"));
        Assert.True(e.IsNotLeader);
        Assert.Equal(2, peer.Requests);
    }

    [Fact]
    public async Task Outcome_unknown_is_never_sent_again()
    {
        await using var peer = new Peer((rid, _) => Refusal(rid, TriCoreException.ErrorCodeOutcomeUnknown, null));
        await using var db = await ConnectAsync(peer);
        var e = await Assert.ThrowsAsync<TriCoreException>(() => db.ExecuteAsync("INSERT INTO t VALUES (1)"));
        Assert.Equal("outcome_unknown", e.ErrorCode);
        Assert.False(e.IsNotLeader);
        Assert.Equal(1, peer.Requests);
    }

    [Fact]
    public async Task Pooled_connections_follow_the_leader()
    {
        await using var leader = new Peer((rid, _) => Ok(rid));
        await using var follower = new Peer((rid, _) => Refusal(rid, "not_leader", leader.Address));
        await using var pool = new Pool(port: follower.Port, size: 2) { LeaderRetryDelay = TimeSpan.FromMilliseconds(1) };
        for (var i = 0; i < 2; i++)
            await pool.UseAsync(async db => await db.ExecuteAsync($"INSERT INTO t VALUES ({i})"));
        Assert.Equal(1, follower.Requests);
        Assert.Equal(2, leader.Requests);
    }
}
