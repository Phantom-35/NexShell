
using System.IO;
using System.Security.Cryptography;
using System.Windows.Interop;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class ProductivityWorkspace : IDisposable
{
    private readonly DispatcherTimer _clipboardRetry = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(65) };
    private readonly DispatcherTimer _clipboardExpiry = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _reminder = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _noteSave = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _clipboardSave = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly Action<string, Exception?> _report;
    private readonly ProductivityData<string> _shelf;
    private readonly ProductivityData<ClipboardItem> _history;
    private readonly ProductivityData<QuickNote> _notes;
    private readonly ProductivityData<QuickTask> _tasks;
    private readonly Dictionary<Guid, DateTimeOffset?> _queuedReminders = [];
    private ClipboardMonitor? _clipboard;
    private HwndSource? _clipboardWindow;
    private bool _canNotify;
    private bool _notifying;
    private int _attempts;
    private bool _disposed;
    private bool _notchEnabled;

    public event Action<ProductivityModule>? Changed;
    public event Action<bool>? ClipboardCaptured;
    public event Action<string, int, int>? ReminderDue;
    public ProductivitySettings Options { get; private set; } = new();
    public string[] Shelf => _shelf.Items;
    public ClipboardItem[] History => _history.Items;
    public QuickNote[] Notes => _notes.Items;
    public QuickTask[] Tasks => _tasks.Items;

    public ProductivityWorkspace(string profile, Action<string, Exception?> report)
    {
        _report = report;
        string folder = Path.Combine(profile, "productivity");
        _shelf = File<string>("shelf.json", 512 * 1024, values => ShelfModel.Add([], values, ShelfModel.Maximum), ProductivityModule.Shelf);
        _history = File<ClipboardItem>("clipboard.dpapi", 24 * 1024 * 1024, values => values.Where(item => item?.Valid == true)
            .DistinctBy(item => item.Id).Take(ClipboardHistory.Maximum).ToArray(), ProductivityModule.Clipboard, protectedFile: true);
        _notes = File<QuickNote>("notes.json", 9 * 1024 * 1024, values => values.Where(item => item?.Valid == true)
            .DistinctBy(item => item.Id).Take(QuickNote.Limit).ToArray(), ProductivityModule.Notes);
        _tasks = File<QuickTask>("tasks.json", 3 * 1024 * 1024, values => values.Where(item => item?.Valid == true)
            .DistinctBy(item => item.Id).Take(QuickTask.Limit).ToArray(), ProductivityModule.Tasks);

        _clipboardRetry.Tick += (_, _) => ReadClipboard();
        _clipboardExpiry.Tick += (_, _) => CheckClipboardExpiry();
        _clipboardSave.Tick += (_, _) => SaveClipboard();
        _noteSave.Tick += (_, _) => SaveNotes();
        _reminder.Tick += (_, _) => CheckReminders();

        ProductivityData<T> File<T>(string name, int maximumBytes, Func<T[], T[]> validate, ProductivityModule module, bool protectedFile = false) =>
            new(new ProductivityStore<T>(Path.Combine(folder, name), maximumBytes, validate,
                protectedFile ? UserDataProtection.Protect : null, protectedFile ? UserDataProtection.Unprotect : null),
                () => Loaded(module), Failed);
    }

    private void Loaded(ProductivityModule module)
    {
        if (_disposed) return;
        if (module == ProductivityModule.Tasks)
            CheckReminders();
        if (module == ProductivityModule.Clipboard)
        {
            CheckClipboardExpiry();
            UpdateClipboardListener();
        }
        Changed?.Invoke(module);
    }

    private void Failed()
    {
        if (!_disposed)
            _report("Produktivitätsdaten konnten nicht gelesen oder gespeichert werden.", null);
    }

    public bool Enabled(ProductivityModule module) => _notchEnabled && Options.Enabled(module);
    public bool Ready(ProductivityModule module) => module switch
    {
        ProductivityModule.Shelf => !_shelf.Loading, ProductivityModule.Clipboard => !_history.Loading,
        ProductivityModule.Notes => _notes.Ready, _ => _tasks.Ready
    };
    public bool Unavailable(ProductivityModule module) => module switch
    {
        ProductivityModule.Shelf => _shelf.Unavailable, ProductivityModule.Clipboard => _history.Unavailable,
        ProductivityModule.Notes => _notes.Unavailable, _ => _tasks.Unavailable
    };

    public void Update(AppSettings settings)
    {
        var old = Options;
        bool previouslyEnabled = _notchEnabled;
        var next = settings.Productivity;
        if (old == next && previouslyEnabled == settings.ShowNotch)
            return;
        if (old.KeepClipboard && !next.KeepClipboard || !next.Clipboard || !settings.ShowNotch)
        {
            SaveClipboard();
            _history.CancelLoading();
        }
        if (old.KeepShelf && !next.KeepShelf || !next.Shelf || !settings.ShowNotch)
            _shelf.CancelLoading();
        if (old.Notes && (!next.Notes || !settings.ShowNotch))
            SaveNotes();

        Options = next;
        _notchEnabled = settings.ShowNotch;
        if (Enabled(ProductivityModule.Shelf) && next.KeepShelf)
        {
            if (!old.KeepShelf) _ = _shelf.PersistIfLoaded();
            _shelf.Load((live, saved) => ShelfModel.Add(live, saved, next.ShelfLimit), saveMerge: true);
        }
        if (Enabled(ProductivityModule.Shelf) && Shelf.Length > next.ShelfLimit)
            _ = _shelf.Replace(Shelf.Take(next.ShelfLimit).ToArray(), next.KeepShelf);

        if (Enabled(ProductivityModule.Clipboard) && next.KeepClipboard)
        {
            if (!old.KeepClipboard) _ = _history.PersistIfLoaded();
            _history.Load((live, saved) => ClipboardHistory.Merge(live, saved, Options, DateTimeOffset.UtcNow), saveMerge: true);
        }
        UpdateClipboardListener();
        CheckClipboardExpiry();
        if (Enabled(ProductivityModule.Tasks))
            _tasks.Load();
        CheckReminders();

    }

    public void Open(ProductivityModule module)
    {
        if (module == ProductivityModule.Notes)
            _notes.Load();
        else if (module == ProductivityModule.Tasks)
            _tasks.Load();
    }

    public int AddFiles(string[] paths)
    {
        if (!Enabled(ProductivityModule.Shelf) || !Ready(ProductivityModule.Shelf) || Unavailable(ProductivityModule.Shelf))
            return 0;
        var next = ShelfModel.Add(Shelf, paths, Options.ShelfLimit);
        if (next.Length == Shelf.Length)
            return 0;
        int added = next.Length - Shelf.Length;
        _ = _shelf.Replace(next, Options.KeepShelf);
        Changed?.Invoke(ProductivityModule.Shelf);
        return added;
    }

    public void RemoveFile(string path)
    {
        _ = _shelf.Replace(Shelf.Where(item => !StringComparer.OrdinalIgnoreCase.Equals(item, path)).ToArray(), Options.KeepShelf);
        Changed?.Invoke(ProductivityModule.Shelf);
    }

    public void AddClipboard(ClipboardItem item)
    {
        var next = ClipboardHistory.Add(History, item, Options, DateTimeOffset.UtcNow);
        if (ReferenceEquals(next, History))
            return;
        ReplaceClipboard(next);
        ClipboardCaptured?.Invoke(item.Pixels is not null);
    }

    public void RemoveClipboard(Guid id) => ReplaceClipboard(History.Where(item => item.Id != id).ToArray());

    public void ToggleClipboardFavorite(Guid id) => ReplaceClipboard(History
        .Select(item => item.Id == id ? item with { Favorite = !item.Favorite } : item).ToArray());

    private void ReplaceClipboard(ClipboardItem[] history)
    {
        _ = _history.Replace(history, persist: false);
        if (Options.KeepClipboard)
        {
            _clipboardSave.Stop();
            _clipboardSave.Start();
        }
        Changed?.Invoke(ProductivityModule.Clipboard);
        ScheduleClipboardExpiry();
    }

    private void SaveClipboard()
    {
        if (!_clipboardSave.IsEnabled)
            return;
        _clipboardSave.Stop();
        if (Options.KeepClipboard)
            _ = _history.Replace(History);
    }

    public bool Copy(string? text, byte[]? pixels = null)
    {
        if (_clipboard is not null)
            return _clipboard.Copy(text, pixels);
        using var source = new HwndSource(new HwndSourceParameters("NexShell Copy") { ParentWindow = -3 });
        using var service = new ClipboardMonitor(source.Handle);
        return service.Copy(text, pixels);
    }

    private void UpdateClipboardListener()
    {
        bool capture = Enabled(ProductivityModule.Clipboard) && !Options.ClipboardPaused && Ready(ProductivityModule.Clipboard)
            && (Options.ClipboardText || Options.ClipboardImages);
        if (!capture)
        {
            StopClipboard();
            return;
        }
        if (_clipboard is not null)
            return;
        _clipboardWindow = new HwndSource(new HwndSourceParameters("NexShell Clipboard") { ParentWindow = -3 });
        _clipboardWindow.AddHook(ClipboardMessage);
        _clipboard = new ClipboardMonitor(_clipboardWindow.Handle);
        if (!_clipboard.Start())
        {
            StopClipboard();
            _report("Windows hat den Zwischenablageverlauf nicht aktiviert.", null);
        }
    }

    private nint ClipboardMessage(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message == ClipboardMonitor.ChangedMessage)
        {
            handled = true;
            _attempts = 0;
            _clipboardRetry.Stop();
            _clipboardRetry.Start();
        }
        return 0;
    }

    private async void ReadClipboard()
    {
        _clipboardRetry.Stop();
        if (_clipboard is not { } source)
            return;
        // Only one reading at a time. What changes meanwhile is read right after it.
        if (_readingClipboard) { _clipboardAgain = true; return; }
        _readingClipboard = true;
        var options = Options;
        bool read;
        ClipboardItem? item = null;
        try { read = await Task.Run(() => source.Read(options, out item)); }
        finally { _readingClipboard = false; }
        if (_disposed || _clipboard != source)
        {
            if (!_disposed && _clipboard is not null) _clipboardRetry.Start();
            return;
        }
        if (read)
        {
            if (item is not null)
                AddClipboard(item);
        }
        else if (++_attempts < 4)
            _clipboardRetry.Start();
        if (_clipboardAgain)
        {
            _clipboardAgain = false;
            _clipboardRetry.Start();
        }
    }

    private bool _readingClipboard, _clipboardAgain;

    private void StopClipboard()
    {
        _clipboardRetry.Stop();
        _clipboard?.Dispose();
        _clipboard = null;
        if (_clipboardWindow is not null)
        {
            _clipboardWindow.RemoveHook(ClipboardMessage);
            _clipboardWindow.Dispose();
            _clipboardWindow = null;
        }
    }

    private void CheckClipboardExpiry()
    {
        _clipboardExpiry.Stop();
        if (!Enabled(ProductivityModule.Clipboard) || _history.Loading)
            return;
        var retained = ClipboardHistory.Prune(History, Options, DateTimeOffset.UtcNow);
        if (!retained.SequenceEqual(History))
            ReplaceClipboard(retained);
        else
            ScheduleClipboardExpiry();
    }

    private void ScheduleClipboardExpiry()
    {
        _clipboardExpiry.Stop();
        if (!Enabled(ProductivityModule.Clipboard) || History.Length == 0)
            return;
        var next = History.Min(item => item.CopiedAt).AddHours(Options.ClipboardHours);
        _clipboardExpiry.Interval = Delay(next, DateTimeOffset.UtcNow);
        _clipboardExpiry.Start();
    }

    public void SaveNote(QuickNote note)
    {
        if (!Ready(ProductivityModule.Notes) || !note.Valid)
            return;
        bool exists = Notes.Any(item => item.Id == note.Id);
        if (!exists && Notes.Length >= QuickNote.Limit)
            return;
        _ = _notes.Replace([.. Notes.Where(item => item.Id != note.Id), note], persist: false);
        _noteSave.Stop();
        _noteSave.Start();
    }

    private void SaveNotes()
    {
        if (!_noteSave.IsEnabled)
            return;
        _noteSave.Stop();
        _ = _notes.Replace(Notes);
        if (!_disposed) Changed?.Invoke(ProductivityModule.Notes);
    }

    public void RemoveNote(Guid id)
    {
        _noteSave.Stop();
        _ = _notes.Replace(Notes.Where(item => item.Id != id).ToArray());
        Changed?.Invoke(ProductivityModule.Notes);
    }

    /// <summary>Null when the task is saved, otherwise the reason why not.</summary>
    public string? AddTask(QuickTask task)
    {
        if (Unavailable(ProductivityModule.Tasks)) return "Aufgaben nicht lesbar";
        if (!Enabled(ProductivityModule.Tasks) || !Ready(ProductivityModule.Tasks)) return "Noch nicht bereit";
        if (Tasks.Length >= QuickTask.Limit) return "Liste ist voll";
        if (!task.Valid) return "Nicht gespeichert";
        SaveTask(task);
        return null;
    }

    public void ClearDoneTasks()
    {
        if (!Ready(ProductivityModule.Tasks)) return;
        _ = _tasks.Replace(Tasks.Where(item => !item.Done).ToArray());
        CheckReminders();
        Changed?.Invoke(ProductivityModule.Tasks);
    }

    public void SaveTask(QuickTask task)
    {
        if (!Ready(ProductivityModule.Tasks) || !task.Valid)
            return;
        var existing = Tasks.FirstOrDefault(item => item.Id == task.Id);
        if (Tasks.Length >= QuickTask.Limit && existing is null)
            return;
        if (existing is not null && task.RemindAt == existing.RemindAt)
            task = task with { NotifiedFor = existing.NotifiedFor, Dismissed = existing.Dismissed || task.Dismissed };
        _ = _tasks.Replace([.. Tasks.Where(item => item.Id != task.Id), task]);
        CheckReminders();
        Changed?.Invoke(ProductivityModule.Tasks);
    }

    public void RemoveTask(Guid id)
    {
        _ = _tasks.Replace(Tasks.Where(item => item.Id != id).ToArray());
        CheckReminders();
        Changed?.Invoke(ProductivityModule.Tasks);
    }

    public void CanNotify(bool visible)
    {
        if (_canNotify == visible)
            return;
        _canNotify = visible;
        CheckReminders();
    }

    public void Recheck()
    {
        CheckReminders();
        CheckClipboardExpiry();
    }

    private async void CheckReminders()
    {
        _reminder.Stop();
        if (_disposed || _notifying || !_canNotify || !Enabled(ProductivityModule.Tasks) || !Options.Reminders
            || !Ready(ProductivityModule.Tasks) || _tasks.Unavailable)
            return;
        if (_queuedReminders.Count > 0)
        {
            var due = Tasks.Where(task => !task.Done && !task.Dismissed
                && _queuedReminders.TryGetValue(task.Id, out var time) && time == task.RemindAt).ToArray();
            int count = due.Length;
            _queuedReminders.Clear();
            if (count > 0) ReminderDue?.Invoke(due[0].Title, count, Options.ReminderSeconds);
        }
        var now = DateTimeOffset.UtcNow;
        var pending = QuickTask.Pending(Tasks, now);
        if (pending.Length == 0)
        {
            if (QuickTask.Next(Tasks) is { } next)
            {
                _reminder.Interval = Delay(next, now);
                _reminder.Start();
            }
            return;
        }
        var keys = pending.Select(item => item.Id).ToHashSet();
        _notifying = true;
        try
        {
            // Persist each delivered occurrence first, so repeated resume/time-change events cannot replay it.
            await _tasks.Replace(Tasks.Select(item => keys.Contains(item.Id) ? item with { NotifiedFor = item.RemindAt } : item).ToArray());
            if (!_disposed)
            {
                foreach (var task in pending) _queuedReminders[task.Id] = task.RemindAt;
                Changed?.Invoke(ProductivityModule.Tasks);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            // Keep the task visibly due and allow the next time check to retry, without an immediate retry loop.
            var acknowledged = pending.ToDictionary(item => item.Id);
            _ = _tasks.Replace(Tasks.Select(item => acknowledged.TryGetValue(item.Id, out var prior)
                && item.RemindAt == prior.RemindAt ? item with { NotifiedFor = prior.NotifiedFor } : item).ToArray(), persist: false);
            _notifying = false;
            if (!_disposed)
            {
                _reminder.Interval = TimeSpan.FromMinutes(1);
                _reminder.Start();
            }
            return;
        }
        _notifying = false;
        CheckReminders();
    }

    private static TimeSpan Delay(DateTimeOffset next, DateTimeOffset now) =>
        TimeSpan.FromMilliseconds(Math.Clamp((next - now).TotalMilliseconds + 100, 100, 60 * 60 * 1000));

    public async void Clear(ProductivityModule module)
    {
        try
        {
            switch (module)
            {
                case ProductivityModule.Shelf: await _shelf.Clear(); break;
                case ProductivityModule.Clipboard:
                    _clipboardSave.Stop();
                    await _history.Clear();
                    break;
                case ProductivityModule.Notes:
                    _noteSave.Stop();
                    await _notes.Clear();
                    break;
                case ProductivityModule.Tasks: await _tasks.Clear(); break;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException) { }
        if (!_disposed)
            Loaded(module);
    }

    public void Dispose()
    {
        _disposed = true;
        StopClipboard();
        _clipboardExpiry.Stop();
        _reminder.Stop();
        SaveClipboard();
        SaveNotes();
        try { Task.WhenAll(_shelf.Flush(), _history.Flush(), _notes.Flush(), _tasks.Flush()).GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            _report("Produktivitätsdaten konnten nicht gelesen oder gespeichert werden.", null);
        }
    }
}
