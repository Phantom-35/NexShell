using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Diagnostics;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

internal static class UpdateDownload
{
    private static string Stage => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexShell", "update-staging");

    public static bool InstalledHere()
    {
        try
        {
            using var registration = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{749965E4-B256-4B86-85F1-09F889905145}_is1");
            return registration?.GetValue("InstallLocation") is string directory && Path.IsPathFullyQualified(directory) &&
                string.Equals(Path.Combine(directory, "NexShell.exe"), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }

    public static async Task Install(ReleaseInfo release, Version current, IProgress<int> progress, CancellationToken token)
    {
        if (release.Version <= current || !InstalledHere() || release.Package is not { } package)
            throw new InvalidDataException("This release is not eligible for installation.");
        await RequireSignature(release, token).ConfigureAwait(false);

        var folder = Directory.CreateDirectory(Stage);
        if ((folder.Attributes & FileAttributes.ReparsePoint) != 0 ||
            (folder.Parent!.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Invalid update folder.");
        string destination = Path.Combine(Stage, $"nexshell-{Guid.NewGuid():N}.exe");
        bool handedOff = false;
        try
        {
            await Save(package, destination, progress, token).ConfigureAwait(false);
            await using var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 64 * 1024, useAsync: true);
            if (locked.Length != package.Bytes || !CryptographicOperations.FixedTimeEquals(
                await SHA256.HashDataAsync(locked, token).ConfigureAwait(false), Convert.FromHexString(package.Sha256)))
                throw new InvalidDataException("Staged update was modified.");

            token.ThrowIfCancellationRequested();
            var start = new ProcessStartInfo(destination) { UseShellExecute = true };
            foreach (var argument in new[] { "/NEXSHELLUPDATE", "/SILENT", "/NORESTART" })
                start.ArgumentList.Add(argument);
            using var installer = Process.Start(start) ?? throw new IOException("Could not start the installer.");
            handedOff = true;
        }
        finally
        {
            if (!handedOff) DeleteOwned(destination);
        }
    }

    /// <summary>Saves the setup for a copy that cannot update itself. It needs the same signature as a direct installation.</summary>
    public static async Task SaveSigned(ReleaseInfo release, string destination, IProgress<int> progress, CancellationToken token)
    {
        await RequireSignature(release, token).ConfigureAwait(false);
        await Save(release.Package!, destination, progress, token).ConfigureAwait(false);
    }

    private static async Task RequireSignature(ReleaseInfo release, CancellationToken token)
    {
        if (release.Package is not { } package || release.Signature is not { } address)
            throw new InvalidDataException("The release is not signed.");
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NexShell-Update");
        using var response = await Open(http, address, token).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[UpdateAuthenticity.SignatureBytes + 1];
        int length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken: token)
            .ConfigureAwait(false);
        if (!UpdateAuthenticity.Verify(release.Tag, package, buffer.AsSpan(0, length)))
            throw new InvalidDataException("The update signature is invalid.");
    }

    public static void CollectStale()
    {
        try
        {
            var folder = new DirectoryInfo(Stage);
            if (!folder.Exists || (folder.Attributes & FileAttributes.ReparsePoint) != 0 ||
                (folder.Parent!.Attributes & FileAttributes.ReparsePoint) != 0) return;
            foreach (var file in folder.EnumerateFiles("nexshell-*.exe").Take(32))
            {
                string stem = Path.GetFileNameWithoutExtension(file.Name);
                if (stem.StartsWith("nexshell-", StringComparison.Ordinal) && Guid.TryParseExact(stem[9..], "N", out _) &&
                    (file.Attributes & FileAttributes.ReparsePoint) == 0 && file.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1))
                    DeleteOwned(file.FullName);
            }
            foreach (var file in folder.EnumerateFiles(".nexshell-*.part").Take(32))
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name)[10..], "N", out _) &&
                    (file.Attributes & FileAttributes.ReparsePoint) == 0 && file.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1))
                    DeleteOwned(file.FullName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static void DeleteOwned(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static async Task Save(UpdatePackage package, string destination, IProgress<int> progress, CancellationToken token)
    {
        string directory = Path.GetDirectoryName(destination) ?? throw new IOException();
        string temporary = Path.Combine(directory, $".nexshell-{Guid.NewGuid():N}.part");
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NexShell-Update");
        using var response = await Open(http, package.Address, token).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength is long length && length != package.Bytes)
            throw new InvalidDataException("Unexpected file length.");

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[64 * 1024];
        bool created = false;
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true))
            {
                created = true;
                long total = 0;
                int last = -1;
                while (true)
                {
                    int read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
                    if (read == 0) break;
                    total += read;
                    if (total > package.Bytes) throw new InvalidDataException("Update exceeds expected length.");
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                    int percent = (int)(100 * total / package.Bytes);
                    if (last != percent) progress.Report(last = percent);
                }
                if (total != package.Bytes || !CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), Convert.FromHexString(package.Sha256)))
                    throw new InvalidDataException("Update integrity check failed.");
                await file.FlushAsync(token).ConfigureAwait(false);
            }
            await File.WriteAllTextAsync(temporary + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", token)
                .ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, destination);
            created = false;
        }
        finally
        {
            if (created)
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static async Task<HttpResponseMessage> Open(HttpClient client, Uri address, CancellationToken token)
    {
        for (int step = 0; step < 4; step++)
        {
            if (address.Scheme != Uri.UriSchemeHttps || !address.IsDefaultPort || address.UserInfo.Length != 0 ||
                address.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new HttpRequestException("Unexpected update host.");
            var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
                    or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect) ||
                    response.Headers.Location is not { } location)
                    throw new HttpRequestException("Update asset unavailable.");
                address = new Uri(address, location);
            }
        }
        throw new HttpRequestException("Too many update redirects.");
    }
}
