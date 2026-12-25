using System.Text.Json;

namespace NexShell.Core;

public enum TunnelProblem { None, Missing, SignedOut, NoHttps, PortsTaken, Failed }
public sealed record TunnelIdentity(string Host, string User, int Port);

/// <summary>Reads what Tailscale reports about this PC and about ports that are already shared.</summary>
public static class PhoneShare
{
    public static readonly int[] Ports = [443, 8443, 10443];

    public static (string? Host, string? User, TunnelProblem Problem) Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (Text(root, "BackendState") != "Running" || !root.TryGetProperty("Self", out var self)) return (null, null, TunnelProblem.SignedOut);
            string? user = self.TryGetProperty("UserID", out var id) && root.TryGetProperty("User", out var users)
                && users.ValueKind == JsonValueKind.Object && users.TryGetProperty(id.ToString(), out var account) ? Text(account, "LoginName") : null;
            if (string.IsNullOrWhiteSpace(user)) return (null, null, TunnelProblem.SignedOut);
            string? host = root.TryGetProperty("CertDomains", out var domains) && domains.ValueKind == JsonValueKind.Array
                ? domains.EnumerateArray().Select(item => item.GetString()).FirstOrDefault(name => name is not null
                    && name == Text(self, "DNSName")?.TrimEnd('.') && Uri.CheckHostName(name) == UriHostNameType.Dns) : null;
            return host is null ? (null, null, TunnelProblem.NoHttps) : (host.ToLowerInvariant(), user, TunnelProblem.None);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return (null, null, TunnelProblem.Failed); }

        static string? Text(JsonElement item, string name) =>
            item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    // Someone who already shares a port with Tailscale keeps it, also from another running session.
    public static HashSet<int> UsedPorts(string json)
    {
        var used = new HashSet<int>();
        try
        {
            using var document = JsonDocument.Parse(json);
            Collect(document.RootElement);
        }
        catch (JsonException) { used.UnionWith(Ports); }
        return used;

        void Collect(JsonElement config)
        {
            if (config.ValueKind != JsonValueKind.Object) return;
            if (config.TryGetProperty("TCP", out var tcp) && tcp.ValueKind == JsonValueKind.Object)
                foreach (var entry in tcp.EnumerateObject())
                    if (int.TryParse(entry.Name, out int port)) used.Add(port);
            if (config.TryGetProperty("Foreground", out var sessions) && sessions.ValueKind == JsonValueKind.Object)
                foreach (var session in sessions.EnumerateObject()) Collect(session.Value);
        }
    }
}
