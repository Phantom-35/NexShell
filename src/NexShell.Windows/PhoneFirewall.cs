using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NexShell.Windows;

public enum FirewallAction { Block = 0, Allow = 1 }
public sealed record FirewallRule(string? Program, bool Incoming, bool Enabled, int Protocol, int Profiles, FirewallAction Action, string? Ports);

/// <summary>
/// Windows blocks a phone in the home network until the user allows NexShell once. Reading the rules needs no rights.
/// Adding the rule runs the firewall tool of Windows after its own confirmation.
/// </summary>
public static class PhoneFirewall
{
    private const int Tcp = 6, Any = 256;

    /// <summary>A blocking rule wins over an allowing one, as in Windows itself.</summary>
    public static bool Decide(IEnumerable<FirewallRule> rules, string program, int profiles)
    {
        bool allowed = false;
        foreach (var rule in rules)
        {
            if (!rule.Incoming || !rule.Enabled || rule.Protocol is not (Tcp or Any) || (rule.Profiles & profiles) == 0
                || rule.Program is null || !string.Equals(Environment.ExpandEnvironmentVariables(rule.Program), program, StringComparison.OrdinalIgnoreCase)) continue;
            if (rule.Action == FirewallAction.Block) return false;
            if ((rule.Profiles & profiles) == profiles && rule.Ports is null or "" or "*") allowed = true;
        }
        return allowed;
    }

    /// <summary>Null when the state cannot be read, for example without the Windows firewall service.</summary>
    public static bool? Allows(string program)
    {
        object? policy = null, list = null;
        try
        {
            policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!)!;
            dynamic firewall = policy;
            int profiles = (int)firewall.CurrentProfileTypes, watched = 0;
            foreach (int profile in new[] { 1, 2, 4 })
            {
                if ((profiles & profile) == 0 || !(bool)firewall.FirewallEnabled[profile]) continue;
                if ((bool)firewall.BlockAllInboundTraffic[profile]) return false;
                watched |= profile;
            }
            if (watched == 0) return true;
            list = firewall.Rules;
            return Decide(Read(list, program), program, watched);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or TypeLoadException
            or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or System.Reflection.TargetInvocationException) { return null; }
        finally
        {
            if (list is not null) Marshal.ReleaseComObject(list);
            if (policy is not null) Marshal.ReleaseComObject(policy);
        }
    }

    private static List<FirewallRule> Read(object list, string program)
    {
        var rules = new List<FirewallRule>();
        foreach (dynamic rule in (System.Collections.IEnumerable)list)
        {
            try
            {
                if ((string?)rule.ApplicationName is not { Length: > 0 } path
                    || !string.Equals(Path.GetFileName(path), Path.GetFileName(program), StringComparison.OrdinalIgnoreCase)) continue;
                int protocol = (int)rule.Protocol;
                rules.Add(new(path, (int)rule.Direction == 1, (bool)rule.Enabled, protocol, (int)rule.Profiles, (FirewallAction)(int)rule.Action,
                    protocol == Tcp ? (string?)rule.LocalPorts : null));
            }
            finally { Marshal.ReleaseComObject((object)rule); }
        }
        return rules;
    }

    private static bool Known(string program)
    {
        object? policy = null, list = null;
        try
        {
            policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!)!;
            list = ((dynamic)policy).Rules;
            return Read(list!, program).Any(rule => rule.Incoming && rule.Program is { } path &&
                string.Equals(Environment.ExpandEnvironmentVariables(path), program, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or TypeLoadException
            or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or System.Reflection.TargetInvocationException) { return false; }
        finally
        {
            if (list is not null) Marshal.ReleaseComObject(list);
            if (policy is not null) Marshal.ReleaseComObject(policy);
        }
    }

    /// <summary>Takes the rules of exactly this program away again. Asks nothing when there are none.</summary>
    public static void Forget(string program)
    {
        if (RemoveCommand(program) is not { } command || !Known(program)) return;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), command)
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            process?.WaitForExit(60_000);
        }
        catch (System.ComponentModel.Win32Exception) { }
    }

    public static string? RemoveCommand(string program) => Safe(program)
        ? $"advfirewall firewall delete rule name=all dir=in program=\"{program}\"" : null;

    private static bool Safe(string program) => Path.IsPathFullyQualified(program) &&
        program.IndexOfAny(['"', '%', '^', '&', '|', '<', '>', '!', '\r', '\n']) < 0;

    /// <summary>
    /// Replaces the rules of exactly this program by one: incoming TCP from the same local network. Null for a path that
    /// the command line could read differently.
    /// </summary>
    public static string? Command(string program)
    {
        if (!Safe(program)) return null;
        string netsh = Path.Combine(Environment.SystemDirectory, "netsh.exe");
        return $"/d /s /c \"\"{netsh}\" advfirewall firewall delete rule name=all dir=in program=\"{program}\" & "
            + $"\"{netsh}\" advfirewall firewall add rule name=\"NexShell Phone Connect\" dir=in action=allow program=\"{program}\" protocol=TCP remoteip=localsubnet profile=any enable=yes\"";
    }

    /// <summary>False when the user declined or Windows refused.</summary>
    public static async Task<bool> Allow(string program, CancellationToken token)
    {
        if (Command(program) is not { } command) return false;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), command)
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            if (process is null) return false;
            await process.WaitForExitAsync(token).ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}
