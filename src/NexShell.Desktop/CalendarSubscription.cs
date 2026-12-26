using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>Keeps the private calendar address encrypted for this Windows user and reads it over HTTPS.</summary>
internal sealed class CalendarSubscription(string profile, HttpMessageHandler? handler = null) : IDisposable
{
    private readonly string _path = Path.Combine(profile, "calendar-address.dat");
    private HttpClient? _http;

    public void Save(Uri address)
    {
        Directory.CreateDirectory(profile);
        var clear = Encoding.UTF8.GetBytes(address.AbsoluteUri);
        string staged = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(staged, UserDataProtection.Protect(clear));
            File.Move(staged, _path, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
            File.Delete(staged);
        }
    }

    public void Remove() => File.Delete(_path);

    private Uri? Read()
    {
        if (!File.Exists(_path) || new FileInfo(_path).Length is < 1 or > 16384) return null;
        var clear = UserDataProtection.Unprotect(File.ReadAllBytes(_path));
        try { return CalendarAddress.Read(Encoding.UTF8.GetString(clear)); }
        finally { CryptographicOperations.ZeroMemory(clear); }
    }

    public async Task<string> Load(CancellationToken token) =>
        await Load(await Task.Run(Read, token) ?? throw new InvalidDataException("The calendar address is missing."), token);

    public async Task<string> Load(Uri address, CancellationToken token)
    {
        // Redirects stay on HTTPS; .NET never follows one to plain HTTP.
        _http ??= new HttpClient(handler ?? new SocketsHttpHandler { UseCookies = false, MaxAutomaticRedirections = 4,
            AutomaticDecompression = DecompressionMethods.All }) { Timeout = Timeout.InfiniteTimeSpan };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd("text/calendar, */*;q=0.1");
        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            using var data = new MemoryStream();
            var buffer = new byte[16384];
            int count;
            while ((count = await stream.ReadAsync(buffer, limit.Token).ConfigureAwait(false)) > 0)
            {
                if (data.Length + count > WidgetCalendar.Limit) throw new InvalidDataException("The calendar is too large.");
                data.Write(buffer, 0, count);
            }
            return Encoding.UTF8.GetString(data.GetBuffer(), 0, (int)data.Length).TrimStart('\uFEFF');
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new IOException("The calendar did not answer in time."); }
    }

    public void Dispose() => _http?.Dispose();
}
