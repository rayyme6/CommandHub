using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using CommandHub.Layout;
using CommandHub.Models;
using CommandHub.Planner;
using CommandHub.Services;
using CommandHub.Settings;
using CommandHub.Study;
using CommandHub.Tiles.Countdown;
using CommandHub.Tiles.Greeting;
using CommandHub.Tiles.Habits;
using CommandHub.Tiles.Links;
using CommandHub.Tiles.Note;
using CommandHub.Tiles.Progress;
using CommandHub.Tiles.SystemPulse;
using CommandHub.Tiles.Todo;
using CommandHub.Tiles.Weather;
using HubPage = CommandHub.Models.Page;

namespace CommandHub.Desktop;

/// <summary>First native desktop preview. Uses a separate data directory while parity is incomplete.</summary>
public sealed class DashboardWindow : Window
{
    private readonly DataStore _store = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CommandHub-preview", "data.json"));
    private readonly HubData _data;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly List<Action> _refresh = [];
    private readonly TextBlock _notice = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _sidebar = new() { Spacing = 8, Width = 190 };
    private readonly ContentControl _content = new();
    private ThemeDef _theme;
    private bool _dirty;
    private HubPage? _active;

    public DashboardWindow()
    {
        _data = _store.Load();
        _theme = ThemeCatalog.Get(_data.Settings.Theme);
        Title = "Command hub — desktop preview";
        Width = 1280; Height = 900; MinWidth = 700; MinHeight = 450;
        var body = new DockPanel { Margin = new Thickness(20) };
        var banner = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 16) };
        banner.Children.Add(new TextBlock { Text = "COMMAND HUB  /  CROSS-PLATFORM PREVIEW", FontSize = 14 });
        banner.Children.Add(_notice);
        DockPanel.SetDock(banner, Dock.Top); body.Children.Add(banner);
        DockPanel.SetDock(_sidebar, Dock.Left); body.Children.Add(_sidebar);
        body.Children.Add(_content); Content = body;
        ApplyTheme();
        foreach (var page in _data.Pages)
        {
            var b = new Button { Content = page.Name, HorizontalAlignment = HorizontalAlignment.Stretch };
            b.Click += (_, _) => Render(page); _sidebar.Children.Add(b);
        }
        var settings = new Button { Content = "Settings", HorizontalAlignment = HorizontalAlignment.Stretch };
        settings.Click += (_, _) => RenderSettings(); _sidebar.Children.Add(settings);
        Render(_data.Pages[0]);
        _notice.Text = _store.ReadFailed
            ? "Saved data could not be read safely. Saving is disabled."
            : _store.RecoveredBackupPath is { } backup ? "Recovered damaged data: " + backup
            : "Preview: unfinished tiles and pages are labelled. Your Windows data is not changed.";
        _timer.Tick += (_, _) =>
        {
            foreach (var action in _refresh) action();
            if (_dirty) Save();
        };
        _timer.Start();
        Closed += (_, _) => { _timer.Stop(); if (_dirty) Save(); };
    }

    private IBrush Brush(string key) => new SolidColorBrush(Color.Parse(_theme[key]));
    private void ApplyTheme()
    {
        Background = Brush("BgColor");
        Foreground = Brush("TextColor");
        if (Application.Current is { } app)
            app.RequestedThemeVariant = _theme.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    private void Save()
    {
        try
        {
            if (!_store.Save(_data)) { _notice.Text = "Saving disabled: original data is protected."; _dirty = false; return; }
            _dirty = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _notice.Text = "Could not save: " + ex.Message;
        }
    }
    private void Changed() => _dirty = true;
    private TextBlock Text(string text, double size = 14) => new()
    { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Foreground = Brush("TextColor") };
    private TextBlock Live(Func<string> value, double size = 14)
    {
        var text = Text(value(), size);
        _refresh.Add(() => text.Text = value());
        return text;
    }
    private static Button Button(string text, Action action)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => action();
        return b;
    }

    private void Render(HubPage page)
    {
        _active = page; _refresh.Clear();
        var now = DateTime.Now;
        var main = new StackPanel { Spacing = 18, Margin = new Thickness(20, 0, 10, 12) };
        main.Children.Add(Text($"{GreetingText.Salutation(now.Hour)}, {SettingsLogic.DisplayName(_data.Settings.Name, Environment.UserName)}", 32));
        main.Children.Add(Text(page.Name + "   /   " + now.ToString("dddd, MMMM d"), 15));
        var board = new Canvas { Width = BoardGrid.Columns * (BoardGrid.CellWidth + BoardGrid.Gap) - BoardGrid.Gap };
        double bottom = 0;
        foreach (var tile in page.Tiles)
        {
            var b = BoardGrid.CellBounds(tile.Column, tile.Row, tile.Size);
            var stack = new StackPanel { Spacing = 7 };
            stack.Children.Add(Text(TitleFor(tile.TypeId), 15));
            stack.Children.Add(TileBody(tile));
            var card = new Border
            {
                Width = b.Width, Height = b.Height, Padding = new Thickness(12),
                Background = Brush("SurfaceColor"), BorderBrush = Brush("HairlineColor"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                ClipToBounds = true, Child = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
            };
            Canvas.SetLeft(card, b.X); Canvas.SetTop(card, b.Y);
            board.Children.Add(card); bottom = Math.Max(bottom, b.Y + b.Height);
        }
        board.Height = bottom;
        main.Children.Add(board);
        _content.Content = new ScrollViewer { Content = main, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private static string TitleFor(string id) => id switch
    {
        "greeting" => "Greeting", "clock" => "Clock", "progress" => "Time progress",
        "todo" => "To-do list", "note" => "Quick note", "links" => "Quick links",
        "habits" => "Habits", "countdown" => "Countdowns", "upnext" => "Up next",
        "focus" => "Study today", "system" => "System pulse", "weather" => "Weather", "news" => "News", _ => id
    };

    private Control TileBody(PlacedTile tile)
    {
        switch (tile.TypeId)
        {
            case "greeting": return Live(() => GreetingText.LineFor(DateOnly.FromDateTime(DateTime.Today)));
            case "clock": return Live(() => DateTime.Now.ToString("HH:mm:ss\ndddd\nMMMM d, yyyy"), 24);
            case "progress": return Live(() =>
            {
                var n = DateTime.Now;
                return $"Day {TimeProgress.Day(n):P0}   Week {TimeProgress.Week(n):P0}\nMonth {TimeProgress.Month(n):P0}   Year {TimeProgress.Year(n):P0}";
            });
            case "note":
                var note = new TextBox { Text = NoteContent.Read(tile.Content), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60 };
                note.TextChanged += (_, _) => { NoteContent.Write(tile.Content, note.Text ?? ""); Changed(); };
                return note;
            case "todo": return Todo(tile);
            case "habits": return Habits(tile);
            case "links": return Links(tile);
            case "countdown": return Live(() =>
            {
                var today = DateOnly.FromDateTime(DateTime.Today);
                return string.Join("\n", CountdownContent.Upcoming(CountdownContent.Read(tile.Content, today), today)
                    .Take(5).Select(e => e.Name + " · " + CountdownContent.Label(e.Date, today)));
            });
            case "upnext": return Live(() => string.Join("\n", PlannerLogic.UpNext(_data.Planner, DateOnly.FromDateTime(DateTime.Today), 14)
                .Take(5).Select(e => $"{e.Item.Title} · {e.Date:MMM d}")));
            case "focus": return Live(() =>
            {
                var today = DateOnly.FromDateTime(DateTime.Today);
                var log = StudyLog.ReadFile(StudyLog.DefaultPath);
                if (log is null) return "No Stint log found. Set COMMANDHUB_STINT_DATA to your log path.";
                var seconds = log.Sessions.Where(s => s.Day == today).Sum(s => (long)s.Seconds);
                return $"{seconds / 60} min / {log.GoalMinutes} min";
            });
            case "system":
                var previous = SystemStats.ReadCpuTimes();
                return Live(() =>
                {
                    var next = SystemStats.ReadCpuTimes();
                    var cpu = SystemStats.CpuPercent(previous, next); previous = next;
                    var s = SystemStats.Sample();
                    return $"CPU {cpu:F0}%\nRAM {s.MemoryPercent:F0}%\nDisk {s.DiskPercent:F0}%\n" +
                        (s.BatteryPercent is { } p ? $"Battery {p}%\n" : "") + "Up " + SystemStats.FormatUptime(s.Uptime);
                });
            case "weather":
                var report = WeatherApi.ParseForecast(tile.Content["report"]?.ToString() ?? "");
                return Text(report is null ? "Live weather is not ported yet."
                    : $"Cached: {report.Temperature:F0}°C · {WeatherApi.Describe(report.Code).Text}\nLive refresh not ported.");
            default: return Text("Not ported yet. Saved content is preserved.");
        }
    }

    private Control Todo(PlacedTile tile)
    {
        var stack = new StackPanel { Spacing = 4 };
        var items = TodoContent.Read(tile.Content);
        var rows = new StackPanel { Spacing = 3 };
        void Write() { TodoContent.Write(tile.Content, items); Changed(); }
        void Fill()
        {
            rows.Children.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var row = new DockPanel();
                var remove = Button("×", () => { items.RemoveAt(index); Write(); Fill(); });
                DockPanel.SetDock(remove, Dock.Right); row.Children.Add(remove);
                var check = new CheckBox { Content = items[i].Text, IsChecked = items[i].Done };
                check.IsCheckedChanged += (_, _) => { items[index] = items[index] with { Done = check.IsChecked == true }; Write(); };
                row.Children.Add(check); rows.Children.Add(row);
            }
        }
        var input = new TextBox { Watermark = "New task" };
        void Add() { if (TodoContent.TryAdd(items, input.Text ?? "")) { input.Text = ""; Write(); Fill(); } }
        input.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Add(); };
        stack.Children.Add(input); stack.Children.Add(Button("Add", Add)); stack.Children.Add(rows); Fill(); return stack;
    }

    private Control Habits(PlacedTile tile)
    {
        var stack = new StackPanel { Spacing = 4 };
        var habits = HabitsContent.Read(tile.Content);
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var habit in habits)
        {
            var check = new CheckBox { Content = habit.Name, IsChecked = habit.Done.Contains(today) };
            check.IsCheckedChanged += (_, _) => { HabitsContent.Toggle(habit, today); HabitsContent.Write(tile.Content, habits, today); Changed(); };
            stack.Children.Add(check);
        }
        return stack;
    }

    private Control Links(PlacedTile tile)
    {
        var stack = new StackPanel { Spacing = 4 };
        foreach (var link in LinksContent.Read(tile.Content).Where(x => !string.IsNullOrWhiteSpace(x.Target)))
            stack.Children.Add(Button(link.Name.Length == 0 ? link.Target : link.Name,
                () => { if (!LinkTarget.TryOpen(link.Target, out var error)) _notice.Text = error; }));
        if (stack.Children.Count == 0) stack.Children.Add(Text("No saved links. Link editor is not ported yet."));
        return stack;
    }

    private void RenderSettings()
    {
        _refresh.Clear();
        var stack = new StackPanel { Spacing = 12, Margin = new Thickness(20, 0, 0, 0) };
        stack.Children.Add(Text("Settings", 30));
        var theme = new ComboBox { ItemsSource = ThemeCatalog.All.Select(t => t.Name).ToArray(), SelectedItem = _theme.Name };
        theme.SelectionChanged += (_, _) =>
        {
            if (theme.SelectedItem is not string name) return;
            _data.Settings.Theme = name; _theme = ThemeCatalog.Get(name); ApplyTheme(); Changed(); RenderSettings();
        };
        stack.Children.Add(Text("Theme")); stack.Children.Add(theme);
        var name = new TextBox { Text = _data.Settings.Name, Watermark = "Your name" };
        name.TextChanged += (_, _) => { _data.Settings.Name = name.Text ?? ""; Changed(); };
        stack.Children.Add(Text("Greeting name")); stack.Children.Add(name);
        stack.Children.Add(Text("Preview data: " + _store.FilePath));
        stack.Children.Add(Text("Planner, Study, Money, Journal, layout editing, add-ons, autostart and updates are not migrated."));
        _content.Content = stack;
    }
}
