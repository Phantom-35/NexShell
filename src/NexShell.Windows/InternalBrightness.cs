using System.Runtime.InteropServices;

namespace NexShell.Windows;

public sealed record BrightnessStatus(string Instance, int Percent, int[] Levels)
{
    public int ClosestLevel(double value) => Levels.MinBy(level => Math.Abs(level - value));
}

public static class InternalBrightness
{
    public static Task<BrightnessStatus?> ReadAsync(string displayId, CancellationToken token) =>
        Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            string[] identity = displayId.Split('#');
            if (identity.Length < 4 || !identity[0].Equals(@"\\?\DISPLAY", StringComparison.OrdinalIgnoreCase))
                return null;

            string prefix = $@"DISPLAY\{identity[1]}\{identity[2]}";
            return WithWmi(services =>
            {
                return Query<BrightnessStatus>(services, "SELECT InstanceName, CurrentBrightness, Level FROM WmiMonitorBrightness WHERE Active = TRUE",
                    item =>
                    {
                        token.ThrowIfCancellationRequested();
                        string instance = item.InstanceName;
                        if (!instance.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                            && !instance.StartsWith(prefix + "_", StringComparison.OrdinalIgnoreCase))
                            return null;
                        if (item.Level is not Array nativeLevels)
                            return null;
                        int[] levels = nativeLevels.Cast<object>().Select(level => Convert.ToInt32(level))
                            .Where(level => level is >= 0 and <= 100).Distinct().Order().ToArray();
                        int brightness = Convert.ToInt32(item.CurrentBrightness);
                        return levels.Length >= 2 && brightness is >= 0 and <= 100 && HasMethod(services, instance)
                            ? new BrightnessStatus(instance, brightness, levels) : null;
                    });
            });
        }, token);

    public static Task<bool> WriteAsync(BrightnessStatus state, double value, CancellationToken token) =>
        Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            return WithWmi(services =>
                Query<object>(services, "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE", item =>
                {
                    if (!StringComparer.OrdinalIgnoreCase.Equals(state.Instance, (string)item.InstanceName))
                        return null;
                    token.ThrowIfCancellationRequested();
                    return SetBrightness(item, state.ClosestLevel(value)) ? new object() : null;
                }) is not null);
        }, token);

    private static bool HasMethod(object service, string instance) =>
        Query<object>(service, "SELECT InstanceName FROM WmiMonitorBrightnessMethods WHERE Active = TRUE",
            item => StringComparer.OrdinalIgnoreCase.Equals(instance, (string)item.InstanceName) ? new object() : null) is not null;

    private static bool SetBrightness(dynamic target, int level)
    {
        var references = new Stack<object>();
        object Track(object value) { references.Push(value); return value; }

        try
        {
            dynamic methods = Track(target.Methods_);
            dynamic method = Track(methods.Item("WmiSetBrightness"));
            dynamic signature = Track(method.InParameters);
            dynamic parameters = Track(signature.SpawnInstance_());
            dynamic fields = Track(parameters.Properties_);
            dynamic timeout = Track(fields.Item("Timeout"));
            dynamic brightness = Track(fields.Item("Brightness"));
            timeout.Value = 0u;
            brightness.Value = (byte)level;
            dynamic output = Track(target.ExecMethod_("WmiSetBrightness", parameters));
            return Convert.ToUInt32(output.ReturnValue) == 0;
        }
        finally
        {
            while (references.TryPop(out var reference))
                Release(reference);
        }
    }

    private static T? Query<T>(object service, string query, Func<dynamic, T?> select) where T : class
    {
        object collection = ((dynamic)service).ExecQuery(query);
        try
        {
            foreach (object record in (System.Collections.IEnumerable)collection)
            {
                try
                {
                    if (select(record) is { } result)
                        return result;
                }
                finally { Release(record); }
            }
            return null;
        }
        finally { Release(collection); }
    }

    private static T? WithWmi<T>(Func<object, T?> use)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator", throwOnError: true)!;
            object locator = Activator.CreateInstance(type)!;
            try
            {
                object services = ((dynamic)locator).ConnectServer(".", @"root\wmi");
                try { return use(services); }
                finally { Release(services); }
            }
            finally { Release(locator); }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or FormatException or OverflowException
            or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return default;
        }
    }

    private static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
            Marshal.ReleaseComObject(value);
    }
}
