using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class ShellApps : IDisposable
{
    private readonly BlockingCollection<Action> _jobs = new();

    public ShellApps()
    {
        var thread = new Thread(() =>
        {
            foreach (var job in _jobs.GetConsumingEnumerable())
                job();
            _jobs.Dispose();
        }) { IsBackground = true, Name = "NexShell Shell STA" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public Task<InstalledApp[]> DiscoverAsync() => Run(() => InFolder(folder =>
    {
        var apps = new List<InstalledApp>();
        var links = StartShortcuts.ReadAsync();
        object collection = ((dynamic)folder).Items();
        try
        {
            dynamic items = collection;
            int count = items.Count;
            for (int index = 0; index < count; index++)
            {
                object? item = items.Item(index);
                if (item is null)
                    continue;
                try
                {
                    dynamic app = item;
                    string? id = app.Path;
                    string? name = app.Name;
                    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
                        continue;
                    string key = DockModel.CatalogKey(id);
                    if (!DockModel.IsCatalogKey(key))
                        continue;
                    string? target = app.ExtendedProperty("System.Link.TargetParsingPath") as string;
                    string? package = app.ExtendedProperty("System.AppUserModel.PackageInstallPath") as string;
                    bool packaged = !string.IsNullOrEmpty(package);
                    apps.Add(new(key, name, AppSettings.IsExecutablePath(target) ? target : null)
                    {
                        Target = string.IsNullOrEmpty(target) || packaged ? null : target,
                        Arguments = app.ExtendedProperty("System.Link.Arguments") as string,
                        // The install folder carries the version of the package. Games of the Microsoft Store bring this file along.
                        Game = packaged && File.Exists(Path.Combine(package!, "MicrosoftGame.config")),
                        Stamp = packaged ? Path.GetFileName(package!) : AppSettings.IsExecutablePath(target) ? StartShortcuts.Stamp(new FileInfo(target!)) : ""
                    });
                }
                catch (COMException) { }
                finally { Release(item); }
            }
        }
        finally { Release(collection); }

        return StartCatalog.Merge(StartCatalog.Place(apps.DistinctBy(app => app.Key, StringComparer.OrdinalIgnoreCase), links.GetAwaiter().GetResult()))
            .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }));

    public Task LaunchAsync(string key) => Alone(() =>
    {
        if (!DockModel.IsCatalogKey(key))
        {
            LocalProgram.Launch(key);
            return true;
        }

        return InFolder(folder =>
        {
            string id = key[DockModel.CatalogPrefix.Length..];
            object? item = ((dynamic)folder).ParseName(id);
            if (item is null)
                throw new FileNotFoundException("Die App ist in Windows nicht mehr registriert.");

            try
            {
                dynamic app = item;
                if (!StringComparer.OrdinalIgnoreCase.Equals(id, (string?)app.Path))
                    throw new FileNotFoundException("Die App ist in Windows nicht mehr registriert.");
                app.InvokeVerb();
                return true;
            }
            finally { Release(item); }
        });
    });

    public Task<byte[]?> FileIconAsync(string path) => Run(() =>
    {
        try { return ReadShellIcon(path); }
        catch (Exception ex) when (ex is COMException or IOException or ArgumentException or UnauthorizedAccessException or ExternalException) { return null; }
    });

    public Task<byte[]?> IconAsync(string key, string? executable) => Run(() =>
    {
        try
        {
            if (DockModel.IsCatalogKey(key) && ReadShellIcon(@"shell:AppsFolder\" + key[DockModel.CatalogPrefix.Length..]) is { } icon)
                return icon;
            // The shell has large artwork; the classic associated icon stops at 32 pixels.
            if (executable is not null && LocalProgram.IsAvailable(executable) && ReadShellIcon(executable) is { } large)
                return large;
            using var png = executable is null ? null : LocalProgram.ReadIcon(executable);
            return png?.ToArray();
        }
        catch (Exception ex) when (ex is COMException or IOException or ArgumentException or
                                   UnauthorizedAccessException or ExternalException or Win32Exception)
        {
            return null;
        }
    });

    public static void OpenSetting(SystemPage page)
    {
        string uri = page switch
        {
            SystemPage.Network => "ms-settings:network",
            SystemPage.About => "ms-settings:about",
            SystemPage.Sound => "ms-settings:sound",
            SystemPage.Bluetooth => "ms-settings:bluetooth",
            SystemPage.DateTime => "ms-settings:dateandtime",
            SystemPage.Display => "ms-settings:display",
            SystemPage.Wifi => "ms-settings:network-wifi",
            SystemPage.Airplane => "ms-settings:network-airplanemode",
            SystemPage.Hotspot => "ms-settings:network-mobilehotspot",
            SystemPage.Vpn => "ms-settings:network-vpn",
            SystemPage.Energy => "ms-settings:batterysaver",
            SystemPage.NightLight => "ms-settings:nightlight",
            SystemPage.Accessibility => "ms-settings:easeofaccess",
            SystemPage.Captions => "ms-settings:easeofaccess-closedcaptioning",
            SystemPage.Projection => "ms-settings:project",
            SystemPage.Account => "ms-settings:yourinfo",
            SystemPage.Taskbar => "ms-settings:taskbar",
            SystemPage.Notifications => "ms-settings:notifications",
            SystemPage.Home => "ms-settings:",
            _ => throw new ArgumentOutOfRangeException(nameof(page))
        };
        using var launch = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }

    /// <summary>Drawing that needs a single-threaded apartment shares this thread and stays off the interface.</summary>
    // An open question of Windows or a hanging program holds only its own launch, not the next one and not the icons.
    private static Task<T> Alone<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.SetResult(work()); }
            catch (Exception ex) { completion.SetException(ex); }
            // The shell may finish a launch on this thread after the call has returned.
            Thread.Sleep(10_000);
        }) { IsBackground = true, Name = "NexShell Launch STA" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    public Task<T> Run<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobs.Add(() =>
        {
            try { completion.SetResult(work()); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        return completion.Task;
    }

    private static T InFolder<T>(Func<object, T> action)
    {
        var shellType = Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!;
        object shell = Activator.CreateInstance(shellType)!;
        try
        {
            object folder = ((dynamic)shell).NameSpace("shell:AppsFolder")
                ?? throw new InvalidOperationException("Windows konnte AppsFolder nicht öffnen.");
            try { return action(folder); }
            finally { Release(folder); }
        }
        finally { Release(shell); }
    }

    private static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
            Marshal.ReleaseComObject(value);
    }

    private static byte[]? ReadShellIcon(string name)
    {
        Guid iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(name, 0, in iid, out var factory) < 0)
            return null;
        try
        {
            if (factory.GetImage(new ImageSize(128, 128), 0x5, out nint bitmap) < 0 || bitmap == 0)
                return null;
            try { return ShellIconBitmap.Encode(bitmap); }
            finally { DeleteObject(bitmap); }
        }
        finally { Release(factory); }
    }

    public void Dispose() => _jobs.CompleteAdding();

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct ImageSize(int width, int height)
    {
        public readonly int Width = width;
        public readonly int Height = height;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(ImageSize size, int flags, out nint bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint handle);
}

public enum SystemPage { Network, Sound, Bluetooth, DateTime, Display, Wifi, Airplane, Hotspot, Vpn, Energy, Account, Taskbar,
    NightLight, Accessibility, Captions, Projection, Notifications, Home, About }
