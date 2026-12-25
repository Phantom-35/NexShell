using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class PrivacyPanel : UserControl, IDisposable
{
    private readonly PrivacyWorkspace _work;
    private readonly StackPanel _body = new() { Margin = IslandParts.Insets };
    private readonly StackPanel _privacy = new(), _camera = new(), _stream = new(), _obsControls = new(), _chat = new();
    private readonly TextBlock _mic = Label(), _obs = Label(), _cameraMessage = Label(), _confirmation = Label();
    private readonly TextBlock _chatState = Label();
    private readonly StackPanel _chatMessages = new();
    private readonly TextBlock _title = IslandParts.Title("");
    private readonly List<Button> _tabs = [];
    private int _width = 535;
    private readonly ScrollViewer _chatScroll;
    private readonly DispatcherTimer _chatRefresh = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly Button _pause;
    private bool _chatPaused;
    private readonly ListBox _cameraChoice = new(), _scenes = new(), _inputs = new();
    private readonly Expander _cameraPicker, _scenePicker, _inputPicker;
    private readonly Image _preview = new() { Height = 158, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
    private readonly Button _micToggle, _connect, _previewToggle, _sceneChange, _inputMute, _allow, _cancel;
    private readonly Dictionary<ObsAction, Button> _actions = [];
    private readonly DispatcherTimer _frame = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
    private readonly ObsConfirmation _confirm = new();
    private CancellationTokenSource? _cameraRun;
    private WebcamPreview? _reader;
    private WriteableBitmap? _bitmap;
    private bool _closing, _connecting, _sync, _cameraStarting, _cameraStopping, _connectedLayout;
    private long _lastFrame;
    private int _page;
    private string[]? _shownScenes, _shownInputs;
    public event Action? LayoutChanged;
    public int PreferredHeight => MeasuredHeight(_width);
    internal int MeasuredHeight(int width)
    {
        _width = width;
        return IslandParts.Height(_body, width, 120, 425);
    }
    internal bool ProtectOutsideDismiss => _allow.Visibility == Visibility.Visible;

    public PrivacyPanel(PrivacyWorkspace work, Action close)
    {
        _work = work;
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _body };
        var tabs = new WrapPanel();
        Tab(0, "Datenschutz");
        if (work.Options.Camera) Tab(1, "Kamera");
        if (work.Options.Obs) Tab(2, "Streaming");
        if (work.Options.Twitch || work.Options.YouTube) Tab(3, "Livechat");
        // With a single page there is nothing to switch.
        _body.Children.Add(IslandParts.Header(_title, _tabs.Count > 1 ? tabs : null));
        void Tab(int page, string name)
        {
            var button = Button(tabs, name, () => Open(page));
            button.Tag = page;
            _tabs.Add(button);
        }

        _body.Children.Add(_privacy);
        var endpoint = IslandParts.Group(_privacy);
        _micToggle = IslandParts.Button(null, Ui.Text("Mikrofon umschalten"), work.ToggleMic);
        _mic.FontSize = 13;
        _mic.FontWeight = FontWeights.SemiBold;
        var micRow = IslandParts.Row(IslandParts.Icon("IconMic"), _mic, _micToggle);
        micRow.Margin = new Thickness(8, 2, 0, 2);
        endpoint.Children.Add(micRow);
        foreach (var note in new[] { "Mikrofon-, Kamera- und Bildschirmaufnahme anderer Apps: unbekannt", "Windows-Endpunkt und OBS-Audio wirken getrennt." })
        {
            var label = IslandParts.Muted(Ui.Text(note));
            label.Margin = new Thickness(36, 2, 8, 6);
            endpoint.Children.Add(label);
        }
        _body.Children.Add(_camera);
        _cameraChoice.DisplayMemberPath = nameof(CameraDevice.Name);
        var cameraGroup = IslandParts.Group(_camera);
        _cameraPicker = Choice(cameraGroup, _cameraChoice, "Kamera auswählen", static item => (item as CameraDevice)?.Name);
        _cameraPicker.Visibility = Visibility.Collapsed;
        _cameraChoice.SelectionChanged += (_, _) => StopCamera();
        var cameraRow = Row(cameraGroup);
        _previewToggle = Button(cameraRow, "Vorschau starten", () =>
        {
            if (_cameraRun is not null) StopCamera();
            else _ = StartCamera();
        });
        Button(cameraRow, "Kameras aktualisieren", () => _ = ListCameras());
        _cameraMessage.Margin = new Thickness(10, 2, 10, 4);
        cameraGroup.Children.Add(_cameraMessage);
        _camera.Children.Add(_preview);
        _frame.Tick += ReadFrame;

        _body.Children.Add(_stream);
        var connection = IslandParts.Group(_stream);
        _obs.Margin = new Thickness(10, 6, 10, 0);
        connection.Children.Add(_obs);
        _connect = Button(Row(connection), "Mit OBS verbinden", () =>
        {
            if (work.Opening || work.Connected) work.Disconnect();
            else _ = work.Connect();
        });
        _stream.Children.Add(_obsControls);
        var controls = IslandParts.Group(_obsControls, 10);
        _scenePicker = Choice(controls, _scenes, "Szene auswählen", static item => item as string);
        var sceneRow = Row(controls);
        _sceneChange = Button(sceneRow, "Szene wechseln", () => { if (_scenes.SelectedItem is string scene) _ = work.SetScene(scene); });
        _scenes.SelectionChanged += (_, _) => { if (!_sync) Refresh(); };
        _inputPicker = Choice(controls, _inputs, "OBS-Quelle auswählen", static item => item as string);
        var sound = Row(controls);
        _inputs.SelectionChanged += (_, _) => { if (!_sync) work.SelectInput(_inputs.SelectedItem as string); };
        _inputMute = Button(sound, "OBS-Quelle umschalten", () => _ = work.SetInputMute());
        var actions = Row(controls);
        foreach (var (action, label) in new (ObsAction, string)[]
        {
            (ObsAction.StartRecord,"Aufnahme starten"), (ObsAction.StopRecord,"Aufnahme stoppen"),
            (ObsAction.PauseRecord,"Aufnahme pausieren"), (ObsAction.ResumeRecord,"Aufnahme fortsetzen"),
            (ObsAction.StartStream,"Stream starten"), (ObsAction.StopStream,"Stream stoppen"),
            (ObsAction.StartReplay,"Replay starten"), (ObsAction.StopReplay,"Replay stoppen"), (ObsAction.SaveReplay,"Replay speichern")
        }) _actions.Add(action, Button(actions, label, () => Confirm(action)));
        _obsControls.Children.Add(_confirmation);
        var decision = Row(_obsControls);
        _allow = Button(decision, "Aktion bestätigen", () =>
        {
            var action = _confirm.Confirm(Environment.TickCount64);
            ResetConfirmation();
            if (action is { } approved) _ = _work.Run(approved);
        });
        _cancel = Button(decision, "Abbrechen", ResetConfirmation);
        _body.Children.Add(_chat);
        var chatGroup = IslandParts.Group(_chat);
        var chatControls = Row(chatGroup);
        if (work.Options.Twitch) Button(chatControls, "Twitch verbinden", () => _ = StartChat(ChatProvider.Twitch));
        if (work.Options.YouTube) Button(chatControls, "YouTube verbinden", () => _ = StartChat(ChatProvider.YouTube));
        Button(chatControls, "Chat trennen", StopChat);
        _pause = Button(chatControls, "Scrollen pausieren", () =>
        {
            _chatPaused = !_chatPaused;
            _pause!.Content = Ui.Text(_chatPaused ? "Scrollen fortsetzen" : "Scrollen pausieren");
            if (!_chatPaused) _chatScroll!.ScrollToEnd();
        });
        _chatState.Margin = new Thickness(10, 4, 10, 4);
        chatGroup.Children.Add(_chatState);
        _chatScroll = new ScrollViewer { Height = 190, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _chatMessages };
        _chat.Children.Add(_chatScroll);
        _chatRefresh.Tick += ChatTick;
        _work.Chat.Changed += ChatChanged;
        _work.Changed += Refresh;
        _work.CameraStop += StopCamera;
        _body.SizeChanged += (_, e) => { if (e.HeightChanged) Dispatcher.BeginInvoke(() => { if (!_closing) LayoutChanged?.Invoke(); }); };
        Open(0);
    }

    private static TextBlock Label(string? text = null) => new()
    {
        Text = text is null ? "" : Ui.Text(text), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 7)
    };

    private static WrapPanel Row(Panel body)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 1, 0, 1) };
        body.Children.Add(row);
        return row;
    }

    private static Button Button(Panel parent, string title, Action run) => IslandParts.Button(parent, Ui.Text(title), run);

    private Expander Choice(Panel parent, ListBox list, string label, Func<object?, string?> name)
    {
        list.MaxHeight = 91;
        list.Margin = new Thickness(0, 3, 0, 0);
        list.Background = Brushes.Transparent;
        list.BorderThickness = new Thickness(0);
        list.SetResourceReference(ForegroundProperty, "Text");
        System.Windows.Automation.AutomationProperties.SetName(list, Ui.Text(label));
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        var selected = Label(Ui.Text(label));
        selected.Margin = new Thickness(0);
        selected.TextTrimming = TextTrimming.CharacterEllipsis;
        selected.TextWrapping = TextWrapping.NoWrap;
        var expander = new Expander { Header = selected, Content = list, Margin = new Thickness(10, 4, 10, 4) };
        expander.SetResourceReference(ForegroundProperty, "Text");
        parent.Children.Add(expander);
        list.SelectionChanged += (_, _) =>
        {
            selected.Text = name(list.SelectedItem) ?? Ui.Text(label);
            expander.IsExpanded = false;
        };
        expander.Expanded += (_, _) => LayoutChanged?.Invoke();
        expander.Collapsed += (_, _) => LayoutChanged?.Invoke();
        return expander;
    }

    private void Open(int page)
    {
        if (page != 1)
        {
            StopCamera();
            _cameraPicker.IsExpanded = false;
        }
        if (page != 2)
        {
            ResetConfirmation();
            _scenePicker.IsExpanded = _inputPicker.IsExpanded = false;
        }
        if (page != 3 && _page == 3) StopChat();
        _page = page;
        _title.Text = Ui.Text(page switch { 1 => "Kamera", 2 => "Streaming", 3 => "Livechat", _ => "Datenschutz" });
        foreach (var tab in _tabs)
            IslandParts.Select(tab, Equals(tab.Tag, page));
        _privacy.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        _camera.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        _stream.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
        _chat.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (page == 3) ChatChanged();
        _work.PanelVisible(page == 2);
        if (page == 1) _ = ListCameras();
        Refresh();
        LayoutChanged?.Invoke();
    }

    private async Task StartChat(ChatProvider provider)
    {
        _chatMessages.Children.Clear();
        await _work.Chat.Start(provider);
    }

    private void StopChat()
    {
        _work.Chat.Stop();
        _chatMessages.Children.Clear();
        _chatRefresh.Stop();
    }

    private void ChatChanged()
    {
        if (_closing || _page != 3) return;
        _chatState.Text = Ui.Text(_work.Chat.State);
        if (_work.Chat.Active) _chatRefresh.Start();
        else _chatRefresh.Stop();
    }

    private void ChatTick(object? sender, EventArgs args)
    {
        var batch = _work.Chat.Drain();
        if (batch.Length == 0) return;
        foreach (var line in batch)
        {
            if (_chatMessages.Children.Count >= 60) _chatMessages.Children.RemoveAt(0);
            var text = Label();
            text.Text = line.Author + " · " + line.Message;
            _chatMessages.Children.Add(text);
        }
        if (!_chatPaused) _chatScroll.ScrollToEnd();
    }

    private void Refresh()
    {
        if (_closing) return;
        _mic.Text = Ui.Text(MicLabel(_work.Mic));
        _micToggle.IsEnabled = _work.Options.Microphone && _work.Mic is MicrophoneState.Muted or MicrophoneState.Unmuted;
        _previewToggle.IsEnabled = _cameraRun is not null || (!_cameraStarting && !_cameraStopping && _cameraChoice.SelectedItem is CameraDevice);
        _previewToggle.Content = Ui.Text(_cameraRun is null ? "Vorschau starten" : "Vorschau stoppen");
        _obs.Text = Ui.Text(_work.Error ?? (_work.Connected ? "OBS verbunden" : _work.Opening ? "OBS verbindet" : "OBS getrennt"));
        if (_work.Connected)
        {
            string record = _work.Recording ? Ui.Text(_work.Paused ? "Aufnahme pausiert" : "Aufnahme läuft") + " " + Duration(_work.Record) : "—";
            string stream = _work.Streaming ? Ui.Text("Stream läuft") + " " + Duration(_work.Stream) : "—";
            double? bits = ObsClient.Number(_work.Stream, "outputBytes");
            double? milliseconds = ObsClient.Number(_work.Stream, "outputDuration");
            string rate = bits is double bytes && milliseconds is > 0 ? (bytes * 8 / milliseconds.Value).ToString("0") + " kbit/s Ø" : "—";
            _obs.Text += $"  ·  {record}  ·  {stream}";
            if (_work.Replaying) _obs.Text += "  ·  " + Ui.Text("Replay aktiv");
            _obs.Text += $"\n{_work.Scene ?? "—"}  ·  {ObsClient.Number(_work.Stats, "activeFps")?.ToString("0.#") ?? "—"} OBS-FPS  ·  {rate}";
            if (ObsClient.Number(_work.Stream, "outputSkippedFrames") is double skipped)
                _obs.Text += "  ·  " + Ui.Text("Ausgelassene Frames") + $" {skipped:0}";
        }
        else ResetConfirmation();
        _connect.Content = Ui.Text(_work.Connected || _work.Opening ? "OBS trennen" : "Mit OBS verbinden");
        _connect.IsEnabled = _work.Options.Obs;
        bool resized = _connectedLayout != _work.Connected;
        _connectedLayout = _work.Connected;
        _obsControls.Visibility = _connectedLayout ? Visibility.Visible : Visibility.Collapsed;
        _sync = true;
        if (_shownScenes != _work.Scenes && !(_shownScenes?.SequenceEqual(_work.Scenes) ?? false))
        {
            string? oldScene = _scenes.SelectedItem as string;
            _scenes.ItemsSource = _shownScenes = _work.Scenes;
            _scenes.SelectedItem = oldScene is not null && _work.Scenes.Contains(oldScene) ? oldScene : _work.Scene;
        }
        if (_shownInputs != _work.Inputs && !(_shownInputs?.SequenceEqual(_work.Inputs) ?? false))
        {
            _inputs.ItemsSource = _shownInputs = _work.Inputs;
            _inputs.SelectedItem = _work.SelectedInput;
        }
        _sync = false;
        _scenePicker.Visibility = _work.Scenes.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _inputPicker.Visibility = _work.Inputs.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_connectedLayout) _scenePicker.IsExpanded = _inputPicker.IsExpanded = false;
        _sceneChange.IsEnabled = _work.Connected && _scenes.SelectedItem is string;
        _inputMute.IsEnabled = _work.Connected && _work.InputIsMuted is not null;
        _inputMute.Content = Ui.Text(_work.InputIsMuted switch { true => "OBS-Quelle aktivieren", false => "OBS-Quelle stummschalten", _ => "OBS-Audio unbekannt" });
        foreach (var (action, button) in _actions)
            button.IsEnabled = _work.Connected && action switch
            {
                ObsAction.StartRecord => !_work.Recording, ObsAction.StopRecord => _work.Recording,
                ObsAction.PauseRecord => _work.Recording && !_work.Paused, ObsAction.ResumeRecord => _work.Recording && _work.Paused,
                ObsAction.StartStream => !_work.Streaming, ObsAction.StopStream => _work.Streaming,
                ObsAction.StartReplay => !_work.Replaying, _ => _work.Replaying
            };
        if (resized && _page == 2) LayoutChanged?.Invoke();
    }

    internal static string Duration(System.Text.Json.JsonElement state) => ObsClient.Number(state, "outputDuration") is double ms && ms < TimeSpan.MaxValue.TotalMilliseconds
        ? TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss") : "—";

    internal static string MicLabel(MicrophoneState state) => state switch
    {
        MicrophoneState.Muted => "Windows-Mikrofon stumm", MicrophoneState.Unmuted => "Windows-Mikrofon nicht stumm",
        MicrophoneState.NoDevice => "Kein Standardmikrofon", _ => "Mikrofonstatus unbekannt"
    };

    private void Confirm(ObsAction action)
    {
        if (_confirm.Request(action, Environment.TickCount64))
        {
            ResetConfirmation();
            _ = _work.Run(action);
            return;
        }
        _confirmation.Text = Ui.Text(action == ObsAction.StartStream ? "Öffentlichen Stream starten?" : "Laufende Aufnahme stoppen?");
        _confirmation.Visibility = _allow.Visibility = _cancel.Visibility = Visibility.Visible;
    }

    private void ResetConfirmation()
    {
        _confirm.Cancel();
        _confirmation.Text = "";
        _confirmation.Visibility = Visibility.Collapsed;
        _allow.Visibility = _cancel.Visibility = Visibility.Collapsed;
    }

    private async Task ListCameras()
    {
        if (_connecting || !_work.Options.Camera) return;
        _connecting = true;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            var choices = await WebcamPreview.List(limit.Token);
            if (_closing || _page != 1) return;
            _cameraChoice.ItemsSource = choices;
            _cameraPicker.Visibility = choices.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (choices.Length > 0) _cameraChoice.SelectedIndex = 0;
            _cameraMessage.Text = Ui.Text(choices.Length > 0 ? "Kamera aus" : "Keine Webcam verfügbar");
        }
        catch (Exception ex) when (CameraFailure(ex))
        { if (!_closing) _cameraMessage.Text = Ui.Text("Kamera nicht erreichbar"); }
        finally { _connecting = false; Refresh(); }
    }

    private async Task StartCamera()
    {
        if (_closing || _page != 1 || _cameraRun is not null || _cameraStarting || _cameraStopping
            || !_work.Options.Camera || _cameraChoice.SelectedItem is not CameraDevice device) return;
        var owner = new CancellationTokenSource();
        _cameraRun = owner;
        _cameraStarting = true;
        var preview = new WebcamPreview();
        _cameraMessage.Text = Ui.Text("Kamera startet");
        Refresh();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(owner.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            await preview.Start(device.Id, timeout.Token);
            if (owner.IsCancellationRequested || _closing) return;
            _reader = preview;
            _lastFrame = Environment.TickCount64;
            _cameraMessage.Text = Ui.Text("Kamera aktiv · lokale Vorschau");
            _preview.RenderTransformOrigin = new Point(.5, .5);
            _preview.RenderTransform = new ScaleTransform(_work.Options.Mirror ? -1 : 1, 1);
            _preview.Visibility = Visibility.Visible;
            _frame.Start();
            LayoutChanged?.Invoke();
        }
        catch (Exception ex) when (CameraFailure(ex))
        { if (!_closing && !owner.IsCancellationRequested) _cameraMessage.Text = Ui.Text("Kamera nicht erreichbar"); }
        finally
        {
            if (_reader != preview)
            {
                if (_cameraRun == owner) _cameraRun = null;
                await preview.DisposeAsync();
                owner.Dispose();
            }
            _cameraStarting = false;
            Refresh();
        }
    }

    private void ReadFrame(object? sender, EventArgs args)
    {
        if (_reader is not { } camera) return;
        try
        {
            if (camera.Read() is { } frame)
            {
                _lastFrame = Environment.TickCount64;
                if (_bitmap is null || _bitmap.PixelWidth != frame.Width || _bitmap.PixelHeight != frame.Height)
                    _preview.Source = _bitmap = new(frame.Width, frame.Height, 96, 96, PixelFormats.Bgra32, null);
                _bitmap.WritePixels(new Int32Rect(0, 0, frame.Width, frame.Height), frame.Pixels, frame.Width * 4, 0);
            }
            else if (camera.Failed || Environment.TickCount64 - _lastFrame > 3000) StopCameraWithError();
        }
        catch (Exception ex) when (CameraFailure(ex)) { StopCameraWithError(); }
    }

    private void StopCameraWithError()
    {
        StopCamera();
        _cameraMessage.Text = Ui.Text("Kamera nicht erreichbar");
    }

    public void StopCamera()
    {
        _frame.Stop();
        var owner = _cameraRun;
        _cameraRun = null;
        owner?.Cancel();
        if (_reader is { } reader)
        {
            _reader = null;
            owner?.Dispose();
            _cameraStopping = true;
            _ = Release(reader);
        }
        bool shown = _preview.Visibility == Visibility.Visible;
        _preview.Visibility = Visibility.Collapsed;
        _preview.Source = _bitmap = null;
        if (owner is not null) _cameraMessage.Text = Ui.Text("Kamera aus");
        if (shown && !_closing) LayoutChanged?.Invoke();
        Refresh();
    }

    private async Task Release(WebcamPreview reader)
    {
        try { await reader.DisposeAsync(); }
        catch (Exception ex) when (CameraFailure(ex)) { }
        finally { _cameraStopping = false; Refresh(); }
    }

    private static bool CameraFailure(Exception ex) => ex is COMException or InvalidOperationException or UnauthorizedAccessException
        or OperationCanceledException or ArgumentException or NotSupportedException;

    public void Dispose()
    {
        _closing = true;
        _work.Chat.Changed -= ChatChanged;
        _chatRefresh.Tick -= ChatTick;
        StopChat();
        _work.Changed -= Refresh;
        _work.CameraStop -= StopCamera;
        _work.PanelVisible(false);
        _frame.Tick -= ReadFrame;
        StopCamera();
    }
}
