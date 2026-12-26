using NexShell.Core;
using Windows.Media.Control;
using Windows.Storage.Streams;
using NativeSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using NativeManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using NativePlayback = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace NexShell.Windows;

// The owner serializes callbacks, reads and commands on its dispatcher.
public sealed class MediaSessions(Action<Action> post) : IDisposable
{
    private sealed class Entry(NativeSession session, long id)
    {
        public NativeSession Session { get; } = session;
        public long Id { get; } = id;
        public string Source { get; } = session.SourceAppUserModelId;
        public string? Title, Artist, Album;
        public byte[]? Cover;
        public long CoverOrder;
        public Playback Status;
        public MediaControls Controls;
        public MediaTimeline? Timeline;
        public CancellationTokenSource? Metadata;
    }

    private const int CoverLimit = 2 * 1024 * 1024;
    private readonly Dictionary<NativeSession, Entry> _entries = [];
    private readonly CancellationTokenSource _lifetime = new();
    private NativeManager? _manager;
    private long _sequence;
    private long _coverOrder;
    private bool _initializing;
    private bool _closed;
    public event Action<MediaSnapshot>? Changed;
    public event Action<Exception>? Unavailable;

    public async Task RefreshAsync()
    {
        if (_closed || _initializing)
            return;
        try
        {
            if (_manager is null)
            {
                _initializing = true;
                var manager = await NativeManager.RequestAsync().AsTask(_lifetime.Token);
                if (_closed)
                    return;
                _manager = manager;
                manager.SessionsChanged += SessionsChanged;
                manager.CurrentSessionChanged += CurrentChanged;
                Synchronize(refreshExisting: false);
                return;
            }
            Synchronize(refreshExisting: true);
        }
        catch (OperationCanceledException) when (_closed) { }
        catch (Exception ex) when (IsWindowsError(ex)) { Lose(ex); }
        finally { _initializing = false; }
    }

    private int _losses;
    private bool _waiting;

    // The Windows service behind this can restart. The old connection never works again, so a new one is made.
    private async void Lose(Exception reason)
    {
        Release();
        if (_losses++ == 0) Unavailable?.Invoke(reason);
        Publish();
        if (_waiting || _closed) return;
        _waiting = true;
        await Task.Delay(TimeSpan.FromSeconds(Math.Min(60, 5 * _losses)));
        post(() =>
        {
            _waiting = false;
            if (_manager is null) _ = RefreshAsync();
        });
    }

    private void Release()
    {
        if (_manager is { } manager)
        {
            TryRemove(() => manager.SessionsChanged -= SessionsChanged);
            TryRemove(() => manager.CurrentSessionChanged -= CurrentChanged);
            _manager = null;
        }
        foreach (var entry in _entries.Values)
            Detach(entry);
        _entries.Clear();
    }

    private void SessionsChanged(NativeManager sender, SessionsChangedEventArgs args) =>
        post(() => Synchronize(refreshExisting: false));

    private void CurrentChanged(NativeManager sender, CurrentSessionChangedEventArgs args) => post(Publish);

    private void Synchronize(bool refreshExisting)
    {
        if (_closed || _manager is null)
            return;
        IReadOnlyList<NativeSession> sessions;
        try { sessions = _manager.GetSessions(); }
        catch (Exception ex) when (IsWindowsError(ex))
        {
            Lose(ex);
            return;
        }
        _losses = 0;

        foreach (var removed in _entries.Keys.Where(item => !sessions.Contains(item)).ToArray())
        {
            Detach(_entries[removed]);
            _entries.Remove(removed);
        }

        foreach (var session in sessions)
        {
            if (_entries.TryGetValue(session, out var item))
            {
                if (refreshExisting)
                {
                    ReadPlayback(item);
                    _ = ReadMetadataAsync(item);
                }
                continue;
            }

            try
            {
                var entry = new Entry(session, ++_sequence);
                _entries.Add(session, entry);
                session.MediaPropertiesChanged += PropertiesChanged;
                session.PlaybackInfoChanged += PlaybackChanged;
                session.TimelinePropertiesChanged += TimelineChanged;
                ReadPlayback(entry);
                _ = ReadMetadataAsync(entry);
            }
            catch (Exception ex) when (IsWindowsError(ex))
            {
                if (_entries.Remove(session, out var invalid))
                    Detach(invalid);
            }
        }
        Publish();
    }

    private void PlaybackChanged(NativeSession sender, PlaybackInfoChangedEventArgs args) => QueuePlayback(sender);

    private void TimelineChanged(NativeSession sender, TimelinePropertiesChangedEventArgs args) => QueuePlayback(sender);

    private void QueuePlayback(NativeSession sender) => post(() =>
    {
        if (!_closed && _entries.TryGetValue(sender, out var entry))
        {
            ReadPlayback(entry);
            Publish();
        }
    });

    private void PropertiesChanged(NativeSession sender, MediaPropertiesChangedEventArgs args) => post(() =>
    {
        if (!_closed && _entries.TryGetValue(sender, out var entry))
            _ = ReadMetadataAsync(entry);
    });

    private static void ReadPlayback(Entry entry)
    {
        try
        {
            var playback = entry.Session.GetPlaybackInfo();
            entry.Status = playback?.PlaybackStatus switch
            {
                NativePlayback.Playing => Playback.Playing, NativePlayback.Paused => Playback.Paused,
                NativePlayback.Stopped or NativePlayback.Closed => Playback.Stopped, _ => Playback.Unknown
            };
            entry.Controls = MediaControls.None;
            entry.Timeline = null;
            if (playback is null) return;

            if (playback.Controls is { } controls)
            {
                if (controls.IsPlayEnabled) entry.Controls |= MediaControls.Play;
                if (controls.IsPauseEnabled) entry.Controls |= MediaControls.Pause;
                if (controls.IsPreviousEnabled) entry.Controls |= MediaControls.Previous;
                if (controls.IsNextEnabled) entry.Controls |= MediaControls.Next;
                if (controls.IsPlaybackPositionEnabled) entry.Controls |= MediaControls.Seek;
            }
            if (entry.Session.GetTimelineProperties() is { } timeline)
                entry.Timeline = new(timeline.StartTime, timeline.EndTime, timeline.Position, timeline.MinSeekTime,
                    timeline.MaxSeekTime, timeline.LastUpdatedTime, playback.PlaybackRate ?? 1);
        }
        catch (Exception ex) when (IsWindowsError(ex))
        {
            entry.Controls = MediaControls.None;
            entry.Status = Playback.Unknown;
            entry.Timeline = null;
        }
    }

    private async Task ReadMetadataAsync(Entry entry)
    {
        entry.Metadata?.Cancel();
        var request = new CancellationTokenSource();
        entry.Metadata = request;
        var token = request.Token;
        bool read = false;
        try
        {
            var props = await entry.Session.TryGetMediaPropertiesAsync().AsTask(token);
            token.ThrowIfCancellationRequested();
            string? title = Clean(props?.Title);
            string? artist = Clean(props?.Artist);
            string? album = Clean(props?.AlbumTitle);
            if ((entry.Title, entry.Artist, entry.Album) != (title, artist, album))
                entry.Cover = null;
            (entry.Title, entry.Artist, entry.Album) = (title, artist, album);
            read = true;
            Publish();

            var cover = props?.Thumbnail is { } thumb ? await ReadCover(thumb, token) : null;
            token.ThrowIfCancellationRequested();
            if (!(entry.Cover is { } existing && cover is not null && existing.AsSpan().SequenceEqual(cover)))
                entry.Cover = cover;
            if (entry.Cover is not null)
            {
                entry.CoverOrder = ++_coverOrder;
                foreach (var older in _entries.Values.Where(item => item.Cover is not null)
                             .OrderByDescending(item => item.CoverOrder).Skip(8))
                    older.Cover = null;
            }
            Publish();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (IsWindowsError(ex))
        {
            if (!token.IsCancellationRequested)
            {
                if (!read)
                    (entry.Title, entry.Artist, entry.Album) = (null, null, null);
                entry.Cover = null;
                Publish();
            }
        }
        finally
        {
            if (entry.Metadata == request)
                entry.Metadata = null;
            request.Dispose();
        }
    }

    private static async Task<byte[]?> ReadCover(IRandomAccessStreamReference reference, CancellationToken token)
    {
        using var stream = await reference.OpenReadAsync().AsTask(token);
        if (stream.Size is 0 or > CoverLimit)
            return null;
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        uint size = await reader.LoadAsync((uint)stream.Size).AsTask(token);
        if (size == 0)
            return null;
        var bytes = new byte[size];
        reader.ReadBytes(bytes);
        return bytes;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value)
        ? null : value.Length <= 512 ? value.Trim() : value[..512].Trim();

    public async Task<bool> SendAsync(long id, MediaAction action, double elapsedSeconds = 0)
    {
        if (_closed || _entries.Values.FirstOrDefault(entry => entry.Id == id) is not { } target)
            return false;
        try
        {
            ReadPlayback(target);
            var session = target.Session;
            var operation = action switch
            {
                MediaAction.Play when target.Controls.HasFlag(MediaControls.Play) => session.TryPlayAsync(),
                MediaAction.Pause when target.Controls.HasFlag(MediaControls.Pause) => session.TryPauseAsync(),
                MediaAction.Toggle when target.Status == Playback.Playing && target.Controls.HasFlag(MediaControls.Pause) => session.TryPauseAsync(),
                MediaAction.Toggle when target.Status != Playback.Playing && target.Controls.HasFlag(MediaControls.Play) => session.TryPlayAsync(),
                MediaAction.Previous when target.Controls.HasFlag(MediaControls.Previous) => session.TrySkipPreviousAsync(),
                MediaAction.Next when target.Controls.HasFlag(MediaControls.Next) => session.TrySkipNextAsync(),
                MediaAction.Seek when target.Controls.HasFlag(MediaControls.Seek)
                    && target.Timeline?.SeekTarget(elapsedSeconds) is { } seek => session.TryChangePlaybackPositionAsync(seek.Ticks),
                _ => null
            };
            if (operation is null)
                return false;

            bool accepted = await operation.AsTask(_lifetime.Token);
            if (!_closed && _entries.ContainsKey(session))
            {
                ReadPlayback(target);
                Publish();
            }
            return accepted;
        }
        catch (OperationCanceledException) when (_closed) { return false; }
        catch (Exception ex) when (IsWindowsError(ex)) { return false; }
    }

    public void ReadArtwork(long id)
    {
        if (!_closed && _entries.Values.FirstOrDefault(entry => entry.Id == id) is { Cover: null, Metadata: null } source)
            _ = ReadMetadataAsync(source);
    }

    private void Publish()
    {
        if (_closed)
            return;
        long? current = null;
        try
        {
            if (_manager?.GetCurrentSession() is { } session && _entries.TryGetValue(session, out var entry))
                current = entry.Id;
        }
        catch (Exception ex) when (IsWindowsError(ex)) { }

        Changed?.Invoke(new(_entries.Values.Select(entry => new MediaItem(entry.Id, entry.Source, entry.Title,
            entry.Artist, entry.Album, entry.Cover, entry.Status, entry.Controls, entry.Timeline)).ToArray(), current));
    }

    private void Detach(Entry entry)
    {
        entry.Metadata?.Cancel();
        TryRemove(() => entry.Session.MediaPropertiesChanged -= PropertiesChanged);
        TryRemove(() => entry.Session.PlaybackInfoChanged -= PlaybackChanged);
        TryRemove(() => entry.Session.TimelinePropertiesChanged -= TimelineChanged);
    }

    public void Dispose()
    {
        if (_closed)
            return;
        _closed = true;
        _lifetime.Cancel();
        Release();
        _lifetime.Dispose();
    }

    private static bool IsWindowsError(Exception ex) => ex is System.Runtime.InteropServices.COMException
        or InvalidOperationException or UnauthorizedAccessException or ArgumentException or IOException;

    private static void TryRemove(Action remove)
    {
        try { remove(); }
        catch (Exception ex) when (IsWindowsError(ex)) { }
    }
}
