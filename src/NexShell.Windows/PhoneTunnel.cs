using System.Diagnostics;
using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>
/// Shares one loopback address with the devices of the user's own Tailscale network. Tailscale brings the trusted
/// certificate and the encrypted route. The share belongs to a child process and ends together with it.
/// </summary>
public sealed class PhoneTunnel : IDisposable
{
    private readonly Process _process;
    private readonly nint _job;

    private PhoneTunnel(Process process, nint job) => (_process, _job) = (process, job);

    public bool Alive
    {
        get { try { return !_process.HasExited; } catch (InvalidOperationException) { return false; } }
    }

    public static bool Installed => Program is not null;

    // Only the protected installation folder counts. A program from PATH could be anything.
    private static string? Program =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale.exe") is var path && File.Exists(path) ? path : null;

    public static async Task<(TunnelIdentity? Identity, TunnelProblem Problem)> Read(CancellationToken token)
    {
        if (Program is not { } program) return (null, TunnelProblem.Missing);
        if (await Ask(program, token, "status", "--json") is not { } status) return (null, TunnelProblem.SignedOut);
        if (PhoneShare.Parse(status) is var (host, user, problem) && problem != TunnelProblem.None) return (null, problem);
        var used = PhoneShare.UsedPorts(await Ask(program, token, "serve", "status", "--json") ?? "{}");
        int port = PhoneShare.Ports.FirstOrDefault(candidate => !used.Contains(candidate));
        return port == 0 ? (null, TunnelProblem.PortsTaken) : (new(host!, user!, port), TunnelProblem.None);
    }

    public static async Task<PhoneTunnel?> Open(TunnelIdentity identity, int localPort, CancellationToken token)
    {
        if (Program is not { } program) return null;
        var process = new Process { StartInfo = Command(program, "serve", $"--https={identity.Port}", $"http://127.0.0.1:{localPort}") };
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => ready.TrySetResult(false);
        process.OutputDataReceived += Watch;
        process.ErrorDataReceived += Watch;
        process.Start();
        var tunnel = new PhoneTunnel(process, Bind(process));
        try
        {
            process.StandardInput.Close();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (await ready.Task.WaitAsync(token).ConfigureAwait(false)) return tunnel;
        }
        catch { tunnel.Dispose(); throw; }
        tunnel.Dispose();
        return null;

        void Watch(object sender, DataReceivedEventArgs e)
        {
            if (e.Data?.Contains("https://" + identity.Host, StringComparison.OrdinalIgnoreCase) == true) ready.TrySetResult(true);
        }
    }

    private static async Task<string?> Ask(string program, CancellationToken token, params string[] arguments)
    {
        using var process = new Process { StartInfo = Command(program, arguments) };
        process.Start();
        try
        {
            process.StandardInput.Close();
            var error = process.StandardError.ReadToEndAsync(token);
            string text = await process.StandardOutput.ReadToEndAsync(token).ConfigureAwait(false);
            await error.ConfigureAwait(false);
            await process.WaitForExitAsync(token).ConfigureAwait(false);
            return process.ExitCode == 0 ? text : null;
        }
        catch (OperationCanceledException) { End(process); throw; }
    }

    private static ProcessStartInfo Command(string program, params string[] arguments)
    {
        var info = new ProcessStartInfo(program)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        return info;
    }

    private static void End(Process process)
    {
        try { if (!process.HasExited) process.Kill(); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    public void Dispose()
    {
        End(_process);
        _process.Dispose();
        if (_job != 0) CloseHandle(_job);
    }

    // Windows ends the share even if NexShell crashes.
    private static nint Bind(Process process)
    {
        nint job = CreateJobObjectW(0, 0);
        var limits = new ExtendedLimits { Flags = 0x2000 };
        if (job != 0 && SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf<ExtendedLimits>()) && AssignProcessToJobObject(job, process.Handle))
            return job;
        if (job != 0) CloseHandle(job);
        End(process);
        throw new InvalidOperationException("The share could not be bound to NexShell.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public nuint MinimumSet, MaximumSet;
        public uint ActiveProcesses;
        public nuint Affinity;
        public uint Priority, Scheduling;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemory, JobMemory, PeakProcess, PeakJob;
    }

    [DllImport("kernel32.dll")] private static extern nint CreateJobObjectW(nint attributes, nint name);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetInformationJobObject(nint job, int kind, ref ExtendedLimits limits, int size);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool AssignProcessToJobObject(nint job, nint process);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(nint handle);
}
