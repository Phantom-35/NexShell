using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    /// <summary>The program list loads only when somebody wants to choose from it.</summary>
    internal event Action? NeedApps;

    private InstalledApp[]? _programsOf;
    private InstalledApp[] _programs = [];

    // One sorted list per catalog, shared by every picker.
    private InstalledApp[] Programs
    {
        get
        {
            if (!ReferenceEquals(_programsOf, _catalog))
            {
                _programsOf = _catalog;
                _programs = StartCatalog.Programs(_catalog ?? []).OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            }
            return _programs;
        }
    }

    private string AppName(string key) => IsExplorer(key) ? Ui.Text("Datei-Explorer")
        : _catalog?.FirstOrDefault(app => app.Answers(key))?.Name ?? DockModel.Label(key);

    private static bool IsExplorer(string key) => StringComparer.OrdinalIgnoreCase.Equals(key, LocalProgram.Explorer) ||
        StringComparer.OrdinalIgnoreCase.Equals(key, StartCatalog.ExplorerKey);

    /// <summary>
    /// Search and list right in the page. A click adds a program, another one takes it out again. Nothing ever starts from here.
    /// </summary>
    /// <returns>Shows which programs are chosen.</returns>
    private Action<IReadOnlyList<string>> AppPicker(Panel rows, string name, int limit, Action<string[]> choose, bool explorer = false, string title = "Apps hinzufügen")
    {
        var body = Disclosure(rows, title);
        ((Expander)body.Parent).Expanded += (_, _) =>
        {
            NeedApps?.Invoke();
            if (Theme.Animate(_value)) body.BeginAnimation(OpacityProperty, Motion.Curve(0, 1, Theme.Motion(_value, 180)));
        };

        var query = new TextBox { Padding = new Thickness(31, 5, 8, 5), MinHeight = 34 };
        AutomationProperties.SetName(query, Ui.Text("Apps durchsuchen"));
        var glyph = InterfaceIcon.Create("IconSearch", 13);
        (glyph.HorizontalAlignment, glyph.Margin, glyph.IsHitTestVisible) = (HorizontalAlignment.Left, new Thickness(12, 0, 0, 0), false);
        var hint = new SoftText { Text = Ui.Text("Apps durchsuchen"), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(34, 0, 8, 0) };
        hint.SetResourceReference(ForegroundProperty, "Muted");
        var field = new Grid { Margin = new Thickness(0, 10, 14, 4) };
        field.Children.Add(query);
        field.Children.Add(glyph);
        field.Children.Add(hint);
        var list = new ListBox();
        list.SetResourceReference(StyleProperty, "SettingsAppPicker");
        AutomationProperties.SetName(list, Ui.Text(name));
        var note = new SettingsNote { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 14, 12) };
        AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
        var content = new StackPanel();
        content.Children.Add(field);
        content.Children.Add(list);
        content.Children.Add(note);
        body.Children.Add(content);

        AppChoice[] all = [];
        InstalledApp[]? source = null;
        string[] keys = [];
        query.TextChanged += (_, _) => Filter();
        query.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && query.Text.Length > 0) query.Clear();
            else if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(query.Text) && list.Items.Count > 0) Toggle((AppChoice)list.Items[0]);
            else if (e.Key == Key.Down && list.Items.Count > 0)
            {
                list.ScrollIntoView(list.Items[0]);
                list.UpdateLayout();
                (list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            }
            else return;
            e.Handled = true;
        };
        // Only a press and a release on the same row count, so letting go after a drag changes nothing.
        object? pressed = null;
        list.PreviewMouseLeftButtonDown += (_, e) => pressed = Hit(e);
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (Hit(e) is { } item && ReferenceEquals(item, pressed)) Toggle(item);
            pressed = null;
        };
        list.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter) || e.OriginalSource is not ListBoxItem { DataContext: AppChoice item }) return;
            if (!e.IsRepeat) Toggle(item);
            e.Handled = true;
        };

        return chosen =>
        {
            keys = chosen.ToArray();
            if (!ReferenceEquals(source, Programs))
            {
                source = Programs;
                var twins = source.GroupBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).Where(group => group.Count() > 1)
                    .Select(group => group.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
                IEnumerable<InstalledApp> apps = explorer ? source.Append(new(LocalProgram.Explorer, Ui.Text("Datei-Explorer"), LocalProgram.Explorer))
                    .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase) : source;
                all = apps.Select(app => new AppChoice(app, twins.Contains(app.Name) ? app.FolderName : null)).ToArray();
                Filter();
            }
            foreach (var item in all) item.Chosen = keys.Any(item.Covers);
            if (keys.Length < limit) note.Visibility = Visibility.Collapsed;
        };

        AppChoice? Hit(MouseEventArgs e) => e.OriginalSource is DependencyObject origin &&
            ItemsControl.ContainerFromElement(list, origin) is ListBoxItem { DataContext: AppChoice item } ? item : null;

        void Filter()
        {
            string text = query.Text.Trim();
            hint.Visibility = query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            var shown = text.Length == 0 ? all : all.Select(item => (Item: item, Score: LauncherModel.SearchScore(item.Name, text, item.App.Executable)))
                .Where(match => match.Score >= 0).OrderByDescending(match => match.Score).Select(match => match.Item).ToArray();
            FluidScroll.Reset(list, toTop: true);
            list.ItemsSource = shown;
            list.Visibility = shown.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            Say(shown.Length == 0 && text.Length > 0 ? Ui.Format("Keine App passt zu „{0}“.", text) : null);
        }

        void Toggle(AppChoice item)
        {
            if (item.Chosen) choose(keys.Where(key => !item.Covers(key)).ToArray());
            else if (keys.Length >= limit) Say(Ui.Format("Mehr als {0} Apps passen hier nicht hin.", limit));
            else choose([.. keys, item.Path]);
        }

        void Say(string? text)
        {
            note.Text = text ?? "";
            note.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>One row of the picker.</summary>
    internal sealed class AppChoice(InstalledApp app, string? place) : INotifyPropertyChanged
    {
        private bool _chosen;

        public InstalledApp App => app;
        public string Path => app.Key;
        public string Name => app.Name;
        /// <summary>Tells programs of the same name apart.</summary>
        public string? Place => string.IsNullOrEmpty(place) ? null : place;
        public string Action => Ui.Format(_chosen ? "{0} entfernen" : "{0} hinzufügen", app.Name);

        public bool Chosen
        {
            get => _chosen;
            set
            {
                if (_chosen == value) return;
                _chosen = value;
                PropertyChanged?.Invoke(this, new(nameof(Chosen)));
                PropertyChanged?.Invoke(this, new(nameof(Action)));
            }
        }

        // A program added as a file is the same program, as long as the entry adds no arguments of its own.
        public bool Covers(string key) => app.Answers(key) || string.IsNullOrEmpty(app.Arguments) && StringComparer.OrdinalIgnoreCase.Equals(app.Executable, key);

        public event PropertyChangedEventHandler? PropertyChanged;
        public override string ToString() => app.Name;
    }
}

/// <summary>A plus that turns into a filled check.</summary>
internal sealed class PickMark : FrameworkElement
{
    public static readonly DependencyProperty ChosenProperty = DependencyProperty.Register(nameof(Chosen), typeof(bool), typeof(PickMark),
        new FrameworkPropertyMetadata(false, (sender, _) => ((PickMark)sender).Turn()));
    private static readonly DependencyProperty ProgressProperty = Brushed("Progress", 0d);
    public static readonly DependencyProperty FillProperty = Brushed<Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty OnFillProperty = Brushed<Brush?>(nameof(OnFill), null);
    public static readonly DependencyProperty RestProperty = Brushed<Brush?>(nameof(Rest), null);

    public PickMark()
    {
        (Width, Height, IsHitTestVisible) = (22, 22, false);
        SetResourceReference(FillProperty, "SettingsFill");
        SetResourceReference(OnFillProperty, "SettingsOnFill");
        SetResourceReference(RestProperty, "Muted");
    }

    public bool Chosen { get => (bool)GetValue(ChosenProperty); set => SetValue(ChosenProperty, value); }
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? OnFill { get => (Brush?)GetValue(OnFillProperty); set => SetValue(OnFillProperty, value); }
    public Brush? Rest { get => (Brush?)GetValue(RestProperty); set => SetValue(RestProperty, value); }

    private void Turn()
    {
        double from = (double)GetValue(ProgressProperty), to = Chosen ? 1 : 0;
        BeginAnimation(ProgressProperty, null);
        SetValue(ProgressProperty, to);
        // Rows that only scroll into view are not a change.
        if (IsLoaded && FluidScroll.Animate && SystemParameters.ClientAreaAnimation) BeginAnimation(ProgressProperty, Motion.Curve(from, to, 170));
    }

    protected override void OnRender(DrawingContext drawing)
    {
        double progress = Math.Clamp((double)GetValue(ProgressProperty), 0, 1);
        var center = new Point(11, 11);
        if (progress < 1)
        {
            var pen = Line(Rest);
            drawing.PushOpacity(1 - progress);
            drawing.DrawLine(pen, new(11, 6), new(11, 16));
            drawing.DrawLine(pen, new(6, 11), new(16, 11));
            drawing.Pop();
        }
        if (progress <= 0) return;
        drawing.PushOpacity(progress);
        drawing.PushTransform(new ScaleTransform(.7 + .3 * progress, .7 + .3 * progress, 11, 11));
        drawing.DrawEllipse(Fill, null, center, 10, 10);
        var check = new StreamGeometry();
        using (var path = check.Open())
        {
            path.BeginFigure(new(6.8, 11.4), isFilled: false, isClosed: false);
            path.PolyLineTo([new(9.8, 14.3), new(15.2, 8.2)], isStroked: true, isSmoothJoin: true);
        }
        check.Freeze();
        drawing.DrawGeometry(null, Line(OnFill), check);
        drawing.Pop();
        drawing.Pop();

        static Pen Line(Brush? brush) => new(brush, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
    }

    private static DependencyProperty Brushed<T>(string name, T value) => DependencyProperty.Register(name, typeof(T), typeof(PickMark),
        new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
}
