namespace TriCoreDb.Tests.Support;

/// <summary>
/// The server a live test talks to: one that is already running, named by
/// <c>TRICORE_TEST_ADDR</c> (<c>host:port</c>), or else the suite's private one.
/// </summary>
/// <remarks>
/// A running server is how a test reaches a build newer than the binary on this
/// machine. <c>TRICORE_TEST_USER</c> (default <c>admin</c>) and
/// <c>TRICORE_TEST_PASSWORD</c> name the account. Such a server may be shared, so a test
/// that uses this keeps to names of its own and never clears what it did not create.
/// </remarks>
internal static class LiveTarget
{
    private static string? Address
    {
        get
        {
            var addr = Environment.GetEnvironmentVariable("TRICORE_TEST_ADDR");
            return string.IsNullOrWhiteSpace(addr) ? null : addr.Trim();
        }
    }

    /// <summary>Why no live test can run, or <c>null</c> when one can.</summary>
    public static string? SkipReason => Address is not null ? null : TriCoreServer.SkipReason;

    public static Task<TriCoreClient> ConnectAsync(LiveServer fallback)
    {
        if (Address is not { } addr) return fallback.Server.ConnectAsync();
        var colon = addr.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(addr[(colon + 1)..], out var port))
            throw new InvalidOperationException($"TRICORE_TEST_ADDR must be host:port, got `{addr}`");
        var user = Environment.GetEnvironmentVariable("TRICORE_TEST_USER");
        var password = Environment.GetEnvironmentVariable("TRICORE_TEST_PASSWORD");
        return TriCoreClient.ConnectAsync(
            addr[..colon], port, string.IsNullOrEmpty(user) ? "admin" : user, password ?? "", "tricoredb-dotnet-tests");
    }
}

/// <summary>A test that needs a real server, running or private. Skipped when there is neither.</summary>
public sealed class LiveTargetFactAttribute : FactAttribute
{
    public LiveTargetFactAttribute()
    {
        if (LiveTarget.SkipReason is { } reason) Skip = reason;
    }
}
