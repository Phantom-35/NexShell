using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Channels;

internal static partial class DesktopPreviewProbe
{
    /// <summary>Real touch events on the phone page; the receiver stands in for the mouse of this PC.</summary>
    private static async Task Trackpad(Func<string, object, Task<JsonElement>> tell, Func<string, Task<string>> page,
        Func<string, string, Task> wait, Func<string, Task> picture, List<(long At, string Action, double X, double Y)> pointer, WlanDelay wlan)
    {
        await tell("Emulation.setTouchEmulationEnabled", new { enabled = true, maxTouchPoints = 5 });
        await page("(document.querySelectorAll('#sections button').forEach(b=>{if(b.textContent===t('trackpad'))b.click()}),1)");
        await wait("!document.getElementById('trackpad').hidden", "The trackpad did not open.");
        await Task.Delay(400);
        var box = JsonDocument.Parse(await page("JSON.stringify(document.getElementById('touchArea').getBoundingClientRect())")).RootElement;
        double left = box.GetProperty("left").GetDouble(), top = box.GetProperty("top").GetDouble();
        double width = box.GetProperty("width").GetDouble(), height = box.GetProperty("height").GetDouble();
        double middle = top + height / 2;
        Task Touch(string type, params (double X, double Y)[] points) => tell("Input.dispatchTouchEvent",
            new { type, touchPoints = points.Select((p, i) => new { x = p.X, y = p.Y, id = i }).ToArray() });

        List<string> Actions() { lock (pointer) return [.. pointer.Where(p => p.Action != "hold").Select(p => p.Action)]; }
        void Forget() { lock (pointer) pointer.Clear(); }
        async Task Tap(int fingers = 1, int wait = 350)
        {
            await Touch("touchStart", [.. Enumerable.Range(0, fingers).Select(i => (left + 90 + i * 70, middle))]);
            await Task.Delay(50);
            await Touch("touchEnd");
            await Task.Delay(wait);
        }
        async Task Slide(int fingers, double dx, double dy, int count = 8, bool lift = true)
        {
            (double, double)[] At(int step) => [.. Enumerable.Range(0, fingers).Select(i => (left + 90 + i * 70 + dx * step / count, middle + dy * step / count))];
            await Touch("touchStart", At(0));
            for (int step = 1; step <= count; step++) { await Task.Delay(16); await Touch("touchMove", At(step)); }
            if (lift) await Touch("touchEnd");
        }
        void Expect(string gesture, params string[] wanted)
        {
            var got = Actions();
            var steps = got.Where((action, i) => i == 0 || action != got[i - 1] || action is not ("move" or "scroll")).ToArray();
            if (!steps.SequenceEqual(wanted)) throw new InvalidOperationException($"{gesture}: expected {string.Join(" ", wanted)}, got {string.Join(" ", steps)}.");
        }
        async Task Gestures(string way)
        {
            await Task.Delay(500);
            Forget(); await Tap(); Expect("Tap", "left");
            Forget(); await Tap(2); Expect("Two-finger tap", "right");
            Forget(); await Tap(wait: 60); await Tap(); Expect("Double tap", "double");
            Forget(); await Slide(1, 80, 40); await Task.Delay(400); Expect("Moving does not click", "move");
            Forget(); await Slide(2, 0, 120); await Task.Delay(150);
            int during = Actions().Count;
            await Task.Delay(500);
            Expect("Two fingers scroll", "scroll");
            lock (pointer)
                if (pointer.Sum(p => p.Y) <= 0 || pointer.Sum(p => Math.Abs(p.X)) > .01) throw new InvalidOperationException("Fingers down must scroll the content down.");
            if (Actions().Count <= during) throw new InvalidOperationException("Scrolling did not glide on.");
            await Task.Delay(1500);
            Forget(); await Slide(2, -100, 0); await Task.Delay(1800);
            lock (pointer)
                if (pointer.Sum(p => p.X) <= 0 || pointer.Sum(p => Math.Abs(p.Y)) > .01) throw new InvalidOperationException("Fingers to the left must scroll right.");
            Forget(); await Tap(wait: 60); await Slide(1, 90, 0); await Task.Delay(300); Expect("Tap, tap and hold drags", "down", "move", "up");
            Forget(); await Tap(wait: 60); await Slide(1, 60, 0, lift: false); await Task.Delay(200);
            await Touch("touchCancel"); await Task.Delay(200); Expect("A cancelled touch lets go", "down", "move", "up");
            Forget(); await Tap(wait: 60); await Slide(1, 60, 0, lift: false); await Task.Delay(200);
            await page("(window.dispatchEvent(new Event('blur')),1)"); await Task.Delay(200);
            Expect("Leaving the page lets go", "down", "move", "up");
            await Touch("touchEnd");
            Forget(); await Slide(3, 0, -110); await Task.Delay(300); Expect("Three fingers up", "taskview");
            Forget(); await Slide(3, -110, 0); await Task.Delay(300); Expect("Three fingers left", "nextdesk");
            Console.WriteLine($"PASS gestures over {way}: tap, right-click, double, scroll with glide, drag, release on cancel, three fingers.");
        }
        async Task Show(string tab)
        {
            await page($"([...document.querySelectorAll('#sections button')].find(b=>b.textContent===t('{tab}')).click(),1)");
            await Task.Delay(300);
        }

        TimerResolution(1);
        try
        {
            foreach (var way in new[] { "WebSocket", "HTTP" })
            {
            if (way == "HTTP")
            {
                await page("(window.KeptSocket=window.WebSocket,window.WebSocket=undefined,1)");
                await Show("files");
                await Show("trackpad");
            }
            foreach (var delay in new[] { 3, 15, 50 })
            {
                wlan.Milliseconds = delay;
                await Task.Delay(1600);
                // A steady swipe: when does the PC know about each step of the finger?
                const int steps = 60;
                lock (pointer) pointer.Clear();
                var sent = new long[steps];
                // What the page asked for after each step, to compare with what the PC received.
                await page("(window.trace=[],window.padTotal&&(padTotal.x=0,padTotal.y=0,window.tracer||(window.tracer=()=>trace.push(padTotal.x),document.getElementById('touchArea').addEventListener('pointermove',tracer))),1)");
                await Touch("touchStart", (left + 20, middle));
                var clock = Stopwatch.StartNew();
                for (int i = 0; i < steps; i++)
                {
                    while (clock.Elapsed.TotalMilliseconds < i * 16.7) await Task.Delay(1);
                    sent[i] = Stopwatch.GetTimestamp();
                    await Touch("touchMove", (left + 20 + (i + 1) * 5, middle));
                }
                await Touch("touchEnd");
                await Task.Delay(1200);
                (long At, string Action, double X, double Y)[] got;
                lock (pointer) got = [.. pointer.Where(p => p.Action == "move")];
                double total = got.Sum(p => p.X), sum = 0;
                if (total <= 0) throw new InvalidOperationException("Nothing moved.");
                var asked = JsonSerializer.Deserialize<double[]>(await page("JSON.stringify(window.padTotal?trace:[])"))!;
                double Due(int step) => asked.Length == steps ? asked[step] - 1.5 : total * (step + 1) / steps - .5;
                var waits = new List<double>();
                int next = 0;
                foreach (var entry in got)
                {
                    sum += entry.X;
                    // The first steps are still below the tap distance and accelerate; they are not comparable.
                    while (next < steps && sum >= Due(next))
                    {
                        if (next >= 8) waits.Add(Stopwatch.GetElapsedTime(sent[next], entry.At).TotalMilliseconds);
                        next++;
                    }
                }
                waits.Sort();
                double gaps = got.Zip(got.Skip(1), (a, b) => Stopwatch.GetElapsedTime(a.At, b.At).TotalMilliseconds).DefaultIfEmpty(0).Max();
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"METRIC {way}, one-way {delay} ms: delay median {waits[waits.Count / 2]:F0} ms, p95 {waits[waits.Count * 95 / 100]:F0} ms, {got.Length} updates, longest pause {gaps:F0} ms"));

                // A quick flick: does every bit of it arrive?
                lock (pointer) pointer.Clear();
                await page("(window.padTotal&&(padTotal.x=0,padTotal.y=0),1)");
                await Touch("touchStart", (left + 20, middle - 30));
                for (int i = 0; i < 6; i++) { await Task.Delay(16); await Touch("touchMove", (left + 20 + (i + 1) * 50, middle - 30)); }
                await Touch("touchEnd");
                await Task.Delay(1200);
                double arrived;
                lock (pointer) arrived = pointer.Where(p => p.Action == "move").Sum(p => p.X);
                double meant = double.Parse(await page("window.padTotal?padTotal.x:300"), CultureInfo.InvariantCulture);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"METRIC {way}, one-way {delay} ms: flick meant {meant:F0}, arrived {arrived:F0}, lost {100 * Math.Max(0, 1 - arrived / meant):F1} %"));
            }
            wlan.Milliseconds = 8;
            await Gestures(way);
            }
            await page("(window.WebSocket=window.KeptSocket,1)");
            await Show("files");
            await Show("trackpad");

            // A phone that locks in the middle of a drag: nothing more arrives, and the PC lets go by itself.
            Forget();
            await Tap(wait: 60);
            await Slide(1, 50, 0, lift: false);
            await Task.Delay(400);
            Forget();
            wlan.Milliseconds = 60000;
            var silence = Stopwatch.StartNew();
            while (!Actions().Contains("up")) { if (silence.ElapsedMilliseconds > 4000) throw new InvalidOperationException("The button stayed down."); await Task.Delay(50); }
            Console.WriteLine($"PASS a silent phone loses the held button after {silence.Elapsed.TotalSeconds:F1} s.");
            await Touch("touchEnd");
            wlan.Milliseconds = 0;
        }
        finally { TimerResolution(0); wlan.Milliseconds = 0; }

        // The pictures, upright and sideways, light and dark.
        foreach (var (width2, height2) in new[] { (390, 844), (844, 390) })
            foreach (var scheme in new[] { "light", "dark" })
            {
                await tell("Emulation.setDeviceMetricsOverride", new { width = width2, height = height2, deviceScaleFactor = 2, mobile = true });
                await tell("Emulation.setEmulatedMedia", new { features = new[] { new { name = "prefers-color-scheme", value = scheme } } });
                await page("(document.getElementById('hint').hidden=false,1)");
                await Task.Delay(400);
                await picture($"trackpad-{width2}x{height2}-{scheme}");
                await page("(document.getElementById('hint').hidden=true,1)");
                box = JsonDocument.Parse(await page("JSON.stringify(document.getElementById('touchArea').getBoundingClientRect())")).RootElement;
                var (x0, y0) = (box.GetProperty("left").GetDouble() + box.GetProperty("width").GetDouble() / 2, box.GetProperty("top").GetDouble() + box.GetProperty("height").GetDouble() / 2);
                if (box.GetProperty("bottom").GetDouble() > height2 || box.GetProperty("height").GetDouble() < height2 * .6)
                    throw new InvalidOperationException($"The surface does not fill the screen at {width2}x{height2}: {box}");
                await Touch("touchStart", (x0 - 40, y0), (x0 + 40, y0 + 20));
                await Task.Delay(300);
                await picture($"trackpad-{width2}x{height2}-{scheme}-finger");
                await Touch("touchCancel");
                await Task.Delay(300);
            }
        await tell("Emulation.setEmulatedMedia", new { features = new[] { new { name = "prefers-color-scheme", value = "light" } } });
        await tell("Emulation.setDeviceMetricsOverride", new { width = 390, height = 844, deviceScaleFactor = 2, mobile = true });
        RealPointer();
    }

    /// <summary>The real pointer moves by exact pixels. It returns to where it was.</summary>
    private static void RealPointer()
    {
        if (!GetCursorPos(out var before)) return;
        try
        {
            int x = before.X > 100 ? -37 : 37, y = before.Y > 100 ? -23 : 23;
            var expected = (before.X + x, before.Y + y);
            if (!NexShell.Windows.PhoneInput.Pointer("move", x, y)) { Console.WriteLine("NOTE the real pointer was not available."); return; }
            Thread.Sleep(80);
            GetCursorPos(out var after);
            Console.WriteLine($"{(Math.Abs(after.X - expected.Item1) + Math.Abs(after.Y - expected.Item2) == 0 ? "PASS" : "NOTE")} real pointer moved by {after.X - before.X}, {after.Y - before.Y} for {x}, {y}.");
        }
        finally { SetCursorPos(before.X, before.Y); }
    }


    private static void TimerResolution(uint milliseconds)
    {
        if (milliseconds == 0) timeEndPeriod(1); else timeBeginPeriod(milliseconds);
    }

    [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint milliseconds);
    [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint milliseconds);

    /// <summary>A loopback relay that holds every packet back for a while, the way a WLAN does.</summary>
    private sealed class WlanDelay : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        public volatile int Milliseconds;
        public int Target { get; }
        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public WlanDelay(int target)
        {
            Target = target;
            _listener.Start();
            _ = Task.Run(async () =>
            {
                try
                {
                    while (true)
                    {
                        var phone = await _listener.AcceptTcpClientAsync(_stop.Token);
                        var computer = new TcpClient();
                        await computer.ConnectAsync(IPAddress.Loopback, target, _stop.Token);
                        phone.NoDelay = computer.NoDelay = true;
                        _ = Pump(phone, computer);
                        _ = Pump(computer, phone);
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
            });
        }

        private async Task Pump(TcpClient from, TcpClient to)
        {
            var queue = Channel.CreateUnbounded<(long Due, byte[] Data)>();
            var write = Task.Run(async () =>
            {
                try
                {
                    await foreach (var (due, data) in queue.Reader.ReadAllAsync(_stop.Token))
                    {
                        while (Stopwatch.GetTimestamp() < due) await Task.Delay(1, _stop.Token);
                        await to.GetStream().WriteAsync(data, _stop.Token);
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException) { }
                finally { to.Dispose(); }
            });
            try
            {
                var buffer = new byte[65536];
                while (await from.GetStream().ReadAsync(buffer, _stop.Token) is > 0 and var count)
                    queue.Writer.TryWrite((Stopwatch.GetTimestamp() + Milliseconds * Stopwatch.Frequency / 1000, buffer[..count]));
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException) { }
            finally { queue.Writer.TryComplete(); }
            await write;
        }

        public void Dispose() { _stop.Cancel(); _listener.Stop(); }
    }
}
