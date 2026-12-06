using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace DynamicIsland;

/// <summary>
/// The Settings app, opened from the tray icon (or by launching Delos again). A normal Windows 11 window:
/// Mica, a sidebar of pages, and setting cards. Built only while open; closing it frees it.
/// Every control writes through <see cref="Settings.Update"/>, which saves and applies at once.
/// </summary>
public sealed class SettingsWindow : Window
{
    readonly ScrollViewer _scroll;
    readonly StackPanel _tabs;
    string _tag = "general";

    // The look follows the smart-home glass taste (taste/smart-glass-home): slate glass over a dark room, white 14% cards,
    // one blue (#0F84F1) only for "on", a solid white pill for "selected", radius 28 on panels and fully round controls.
    static readonly Windows.UI.Color Accent = Windows.UI.Color.FromArgb(255, 0x0A, 0x84, 0xFF);
    static Windows.UI.Color White(int percent) => Windows.UI.Color.FromArgb((byte)(255 * percent / 100), 255, 255, 255);
    static SolidColorBrush Brush(Windows.UI.Color c) => new(c);

    public SettingsWindow()
    {
        Title = "Delos";
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        string icon = Path.Combine(AppContext.BaseDirectory, "Assets", "Island.ico");
        try { AppWindow.SetIcon(icon); } catch (Exception ex) { Debug.WriteLine($"No window icon: {ex.Message}"); }

        var titleBar = new StackPanel { Orientation = Orientation.Horizontal, Height = 44, Padding = new Thickness(16, 0, 0, 0), Spacing = 12 };
        titleBar.Children.Add(new Microsoft.UI.Xaml.Controls.Image { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(icon)) });
        titleBar.Children.Add(new TextBlock { Text = "Delos", VerticalAlignment = VerticalAlignment.Center, Style = Res<Style>("CaptionTextBlockStyle"), Foreground = Brush(White(72)) });

        _scroll = new ScrollViewer { Padding = new Thickness(40, 8, 40, 120) };

        // The page switcher floats at the bottom as one glass pill; the page you are on is the white one.
        _tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var pill = new Border
        {
            Child = _tabs, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 24),
            Padding = new Thickness(7), Height = 54,
            Background = Brush(Windows.UI.Color.FromArgb(0xB3, 0x51, 0x5B, 0x63)), BorderBrush = Brush(White(14)), BorderThickness = new Thickness(1),
        };

        Squircle.Clip(pill, 27); // G2 corners everywhere: a continuous curve, not a circular arc
        var body = new Grid();
        body.Children.Add(_scroll);
        body.Children.Add(pill);

        var root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = new GridLength(1, GridUnitType.Star) } },
            Background = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0.2, 0), EndPoint = new Windows.Foundation.Point(0.8, 1),
                GradientStops =
                {
                    new GradientStop { Color = Windows.UI.Color.FromArgb(0xF0, 0x2A, 0x37, 0x41), Offset = 0 },
                    new GradientStop { Color = Windows.UI.Color.FromArgb(0xF2, 0x14, 0x18, 0x1B), Offset = 0.55 },
                    new GradientStop { Color = Windows.UI.Color.FromArgb(0xF5, 0x0A, 0x0B, 0x0D), Offset = 1 },
                },
            },
        };
        // The stock controls pick these up: blue for on, white knob, no outlines, soft white fills.
        var r = root.Resources;
        foreach (var key in new[] { "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed" }) r[key] = Brush(Accent);
        foreach (var key in new[] { "ToggleSwitchKnobFillOn", "ToggleSwitchKnobFillOnPointerOver", "ToggleSwitchKnobFillOnPressed", "ToggleSwitchKnobFillOff", "ToggleSwitchKnobFillOffPointerOver", "ToggleSwitchKnobFillOffPressed" }) r[key] = Brush(White(100));
        r["ToggleSwitchFillOff"] = Brush(White(22)); r["ToggleSwitchFillOffPointerOver"] = Brush(White(30)); r["ToggleSwitchFillOffPressed"] = Brush(White(36));
        foreach (var key in new[] { "ToggleSwitchStrokeOn", "ToggleSwitchStrokeOnPointerOver", "ToggleSwitchStrokeOnPressed", "ToggleSwitchStrokeOff", "ToggleSwitchStrokeOffPointerOver", "ToggleSwitchStrokeOffPressed" }) r[key] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        r["ComboBoxBackground"] = Brush(White(14)); r["ComboBoxBackgroundPointerOver"] = Brush(White(20)); r["ComboBoxBackgroundPressed"] = Brush(White(24));
        r["ComboBoxBorderBrush"] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0)); r["ComboBoxBorderBrushPointerOver"] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0)); r["ComboBoxBorderBrushPressed"] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        r["ButtonBackground"] = Brush(White(14)); r["ButtonBackgroundPointerOver"] = Brush(White(20)); r["ButtonBackgroundPressed"] = Brush(White(26));
        r["ButtonBorderBrush"] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0)); r["ButtonBorderBrushPointerOver"] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0)); r["ButtonBorderBrushPressed"] = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        r["ControlCornerRadius"] = new CornerRadius(999); r["ButtonCornerRadius"] = new CornerRadius(999);
        root.Children.Add(titleBar);
        Grid.SetRow(body, 1);
        root.Children.Add(body);
        Content = root;
        SetTitleBar(titleBar);

        Select("general");
        Settings.Changed += OnSettingsChanged;
        Closed += (_, _) => Settings.Changed -= OnSettingsChanged;

        // Sized and centred on the screen it opens on.
        float scale = Native.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96f;
        var size = new SizeInt32((int)(900 * scale), (int)(660 * scale));
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height));

        // Window corners: DWM only draws circular arcs, so turn them off and cut the window to the G2 shape instead (and again on resize).
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        int noRound = 1;
        int noBorder = unchecked((int)0xFFFFFFFE); // DWM's 1px frame is a rectangle: it would show past the shaped corners
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref noRound, 4);
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_BORDER_COLOR, ref noBorder, 4);
        AppWindow.Changed += (_, e) => { if (e.DidSizeChange) Squircle.ShapeWindow(hwnd, 28 * Native.GetDpiForWindow(hwnd) / 96f); };
        Squircle.ShapeWindow(hwnd, 28 * scale);
    }

    /// <summary>Shows a page and moves the white "selected" pill to its tab. The tabs are rebuilt so each reads its resources fresh.</summary>
    void Select(string tag)
    {
        _tag = tag;
        _tabs.Children.Clear();
        foreach (var (t, _, text) in Pages)
        {
            var b = Pill(text, t == tag, 16, new Thickness(20, 0, 20, 0), 40);
            b.Click += (_, _) => { if (t != _tag) Select(t); };
            _tabs.Children.Add(b);
        }
        Show(tag);
    }

    /// <summary>A fully round button: solid white with dark text when selected, bare soft-white text otherwise. Hover adds 12% white.</summary>
    static Button Pill(string text, bool selected, double size, Thickness padding, double height)
    {
        var none = Brush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        var ink = Brush(Windows.UI.Color.FromArgb(255, 0x14, 0x18, 0x1B));
        var b = new Button { Content = text, Padding = padding, FontSize = size, Height = height, CornerRadius = new CornerRadius(0), MinHeight = 0, MinWidth = 0 };
        Squircle.Clip(b, height / 2);
        var res = b.Resources;
        res["ButtonBackground"] = selected ? Brush(White(99)) : none;
        res["ButtonBackgroundPointerOver"] = selected ? Brush(White(99)) : Brush(White(12));
        res["ButtonBackgroundPressed"] = selected ? Brush(White(90)) : Brush(White(18));
        res["ButtonForeground"] = selected ? ink : Brush(White(72));
        res["ButtonForegroundPointerOver"] = selected ? ink : Brush(White(100));
        res["ButtonForegroundPressed"] = selected ? ink : Brush(White(100));
        res["ButtonBorderBrush"] = none; res["ButtonBorderBrushPointerOver"] = none; res["ButtonBorderBrushPressed"] = none;
        return b;
    }

    static readonly (string Tag, string Glyph, string Text)[] Pages =
    [
        ("general", "", "General"),
        ("behaviour", "", "Island behaviour"),
        ("appearance", "", "Appearance"),
        ("power", "", "Power and performance"),
        ("about", "", "About"),
    ];

    /// <summary>Brings an open window to the front, restoring it if minimised.</summary>
    public void Bring()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } p) p.Restore();
        Activate();
    }

    void Show(string tag)
    {
        _sync.Clear();
        var page = new StackPanel { Spacing = 10, MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Stretch };
        page.Children.Add(new TextBlock { Text = Pages.First(p => p.Tag == tag).Text, FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Margin = new Thickness(4, 4, 0, 18) });
        switch (tag)
        {
            case "general":
                page.Children.Add(Card("", "Start with Windows", "On: the island opens when you sign in. Off: it only runs when you open Delos yourself.",
                    Toggle(s => s.StartWithWindows, (s, v) => s.StartWithWindows = v)));
                page.Children.Add(Card("", "Show the island", "Turn the island off without quitting. The icon stays in the hidden icons so you can bring it back.",
                    Toggle(s => s.ShowIsland, (s, v) => s.ShowIsland = v)));
                var quit = new Button { Content = "Quit", CornerRadius = new CornerRadius(0) };
                Squircle.Clip(quit, Squircle.Pill);
                quit.Click += (_, _) => App.Quit();
                page.Children.Add(Card("", "Quit Delos", "Closes the island and its icon until you open the app again.", quit));
                var resetAll = new Button { Content = "Reset", CornerRadius = new CornerRadius(0) };
                Squircle.Clip(resetAll, Squircle.Pill);
                resetAll.Click += async (_, _) =>
                {
                    var ask = new ContentDialog
                    {
                        XamlRoot = Content.XamlRoot, RequestedTheme = ElementTheme.Dark, Title = "Reset all settings?", Content = "Every page goes back to how Delos came. The island's position stays.",
                        PrimaryButtonText = "Reset", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close,
                    };
                    ask.Opened += (_, _) => Squircle.ClipPart(ask, "BackgroundElement", 28);
                    if (await ask.ShowAsync() == ContentDialogResult.Primary) Settings.ResetAll();
                };
                page.Children.Add(Card("", "Reset all settings", "Back to the defaults on every page.", resetAll));
                break;

            case "behaviour":
                page.Children.Add(Section("Islands that appear"));
                page.Children.Add(Card("", "Music", "The playing song as a pill and card, with controls and lyrics.", Toggle(s => s.Music, (s, v) => s.Music = v)));
                page.Children.Add(Card("", "Notifications", "App and Windows notifications drop out of the island.", Toggle(s => s.Notifications, (s, v) => s.Notifications = v)));
                page.Children.Add(Card("", "Screenshots", "A preview of each screenshot you take.", Toggle(s => s.Screenshots, (s, v) => s.Screenshots = v)));
                page.Children.Add(Card("", "Volume and brightness", "A level bar while you change them.", Toggle(s => s.VolumeBrightness, (s, v) => s.VolumeBrightness = v)));
                page.Children.Add(Card("", "Battery and charging", "Plugging in, unplugging, low battery and energy saver.", Toggle(s => s.Battery, (s, v) => s.Battery = v)));
                page.Children.Add(Card("", "Bluetooth", "Devices connecting, with their battery.", Toggle(s => s.Bluetooth, (s, v) => s.Bluetooth = v)));
                page.Children.Add(Card("", "Wi-Fi", "Joining a network.", Toggle(s => s.Wifi, (s, v) => s.Wifi = v)));
                page.Children.Add(Card("", "Microphone and camera", "A dot on the island while an app uses them, and which app when it starts.", Toggle(s => s.Privacy, (s, v) => s.Privacy = v)));
                page.Children.Add(Card("", "Caps Lock", "Caps Lock turning on or off.", Toggle(s => s.CapsLock, (s, v) => s.CapsLock = v)));
                page.Children.Add(Card("", "Copied", "What you copy, in one line. Private copies from password managers are never shown.", Toggle(s => s.Clipboard, (s, v) => s.Clipboard = v)));
                page.Children.Add(Card("\uE896", "Downloads", "A file finishing in Downloads; click it to see the file in its folder.", Toggle(s => s.Downloads, (s, v) => s.Downloads = v)));
                page.Children.Add(Card("\uE717", "Calls", "Zoom, Teams, Google Meet and Discord calls stay in the island with their length; click to go back to the call.", Toggle(s => s.Calls, (s, v) => s.Calls = v)));
                page.Children.Add(Card("\uE709", "Focus and airplane mode", "A Focus session starting or ending, and airplane mode on or off.", Toggle(s => s.FocusAirplane, (s, v) => s.FocusAirplane = v)));
                page.Children.Add(Card("", "Clock timers", "Minimise Clock while a timer or the stopwatch runs and it keeps counting in the island.", Toggle(s => s.ClockTimers, (s, v) => s.ClockTimers = v)));
                page.Children.Add(Section("Behaviour"));
                page.Children.Add(Card("", "Resting island", "What the island shows when nothing is happening.",
                    Choice(["Clock and date", "Slim bar"], s => s.IdleClock ? 0 : 1, (s, i) => s.IdleClock = i == 0)));
                page.Children.Add(Card("", "Notification time", "How long a notification stays before it slides away. Hovering keeps it open.",
                    Choice(["3 seconds", "5 seconds", "8 seconds"], s => s.NotificationSeconds <= 3 ? 0 : s.NotificationSeconds >= 8 ? 2 : 1, (s, i) => s.NotificationSeconds = i switch { 0 => 3, 2 => 8, _ => 5 })));
                page.Children.Add(Card("", "Full-screen apps", "Games, videos and presentations.",
                    Choice(["Show pop-ups over them", "Only the slim bar", "Hide the island"], s => s.HideInFullscreen ? 2 : s.PopUpsInFullscreen ? 0 : 1,
                        (s, i) => { s.HideInFullscreen = i == 2; s.PopUpsInFullscreen = i == 0; })));
                page.Children.Add(Card("", "Drop animation", "Light flows from the music player or Clock into the island when you minimise it.", Toggle(s => s.DropAnimation, (s, v) => s.DropAnimation = v)));
                page.Children.Add(Note(() => Settings.Current.Lively ? null : "Animations are set to Reduced or Off in Power and performance, so the drop doesn't play."));
                break;

            case "appearance":
                page.Children.Add(Card("", "Liquid glass", "The island bends and blurs what's behind it. Off: a solid black island that is lighter on the graphics chip.",
                    Toggle(s => s.LiquidGlass, (s, v) => s.LiquidGlass = v)));
                page.Children.Add(Note(() => { Settings.GlassActive(out var why); return why; }));
                page.Children.Add(Card("", "Size", "Scales the bar, pills and cards.",
                    Choice(["Small", "Default", "Large"], s => (int)s.Size, (s, i) => s.Size = (IslandSize)i)));
                page.Children.Add(Section("Clock"));
                page.Children.Add(Card("", "Time format", null, Choice(["24-hour", "12-hour"], s => s.Clock24h ? 0 : 1, (s, i) => s.Clock24h = i == 0)));
                page.Children.Add(Card("", "Show the date", "Beside the time on the resting island.", Toggle(s => s.ShowDate, (s, v) => s.ShowDate = v)));
                page.Children.Add(Section("Position"));
                var reset = new Button { Content = "Reset", CornerRadius = new CornerRadius(0) };
                Squircle.Clip(reset, Squircle.Pill);
                reset.Click += (_, _) => IslandWindow.Current?.ResetPosition();
                page.Children.Add(Card("", "Centre the island", "Moves it back to the middle of the top edge. You can also drag it.", reset));
                break;

            case "power":
                page.Children.Add(Card("", "Mode", "Quality: smoothest glass. Balanced: the usual. Battery saver: a solid island and fewer redraws.",
                    Choice(["Quality", "Balanced", "Battery saver"], s => (int)s.Power, (s, i) => s.Power = (PowerMode)i)));
                page.Children.Add(Card("", "Animations", "Full: wobble, stretch, drip and the drop from the taskbar. Reduced: islands still glide, but no wobble or drip and a still waveform. Off: everything appears in place, the lightest on the graphics chip.",
                    Choice(["Full", "Reduced", "Off"], s => (int)s.Animations, (s, i) => s.Animations = (AnimationLevel)i)));
                page.Children.Add(Card("", "Pause the glass on battery", "Use the solid island while unplugged.", Toggle(s => s.PauseGlassOnBattery, (s, v) => s.PauseGlassOnBattery = v)));
                page.Children.Add(Note(() => Settings.Current.LiquidGlass ? null : "Liquid glass is off in Appearance, so the island is always solid."));
                break;

            case "about":
                var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new Thickness(0, 0, 0, 16) };
                head.Children.Add(new Microsoft.UI.Xaml.Controls.Image { Width = 56, Height = 56, Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Island.ico"))) });
                var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                name.Children.Add(new TextBlock { Text = "Delos", FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = Brush(White(100)) });
                name.Children.Add(new TextBlock { Text = $"Version {typeof(App).Assembly.GetName().Version?.ToString(3)}", Foreground = Brush(White(72)) });
                head.Children.Add(name);
                page.Children.Add(head);
                var log = new Button { Content = "Open folder", CornerRadius = new CornerRadius(0) };
                Squircle.Clip(log, Squircle.Pill);
                log.Click += (_, _) => Open(Settings.Dir);
                page.Children.Add(Card("", "Crash log and settings file", "Where the island writes errors and keeps your settings.", log));
                var source = new HyperlinkButton { Content = "GitHub", NavigateUri = new Uri("https://github.com/deadmeat-hpb/delos") };
                page.Children.Add(Card("", "Source code", null, source));
                break;
        }
        _scroll.Content = page;
        _scroll.ChangeView(null, 0, null, true);
    }

    static void Open(string path)
    {
        try { Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { Debug.WriteLine($"Couldn't open {path}: {ex.Message}"); }
    }

    static T Res<T>(string key) => (T)Application.Current.Resources[key];

    static TextBlock Section(string text) => new() { Text = text, FontSize = 15, Foreground = Brush(White(52)), Margin = new Thickness(8, 20, 0, 2) };

    /// <summary>A glass setting card: icon tile, title and description on the left, the control on the right. White 12% fill, no outline but a faint rim.</summary>
    static Border Card(string glyph, string title, string? description, FrameworkElement control)
    {
        var grid = new Grid
        {
            ColumnSpacing = 16,
            ColumnDefinitions = { new() { Width = GridLength.Auto }, new() { Width = new GridLength(1, GridUnitType.Star) }, new() { Width = GridLength.Auto } },
        };
        var icon = new Border
        {
            Width = 44, Height = 44, Background = Brush(White(14)), VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon { Glyph = glyph, FontSize = 20, Foreground = Brush(White(100)) },
        };
        Squircle.Clip(icon, 16);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontSize = 17, Foreground = Brush(White(100)), TextWrapping = TextWrapping.Wrap });
        if (description is not null)
            text.Children.Add(new TextBlock { Text = description, FontSize = 14, Foreground = Brush(White(72)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        control.VerticalAlignment = VerticalAlignment.Center;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control, title); // screen readers say "Liquid glass", not "On"
        control.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(control, 2);
        grid.Children.Add(icon);
        grid.Children.Add(text);
        grid.Children.Add(control);
        var card = new Border
        {
            Child = grid,
            Background = Brush(White(12)),
            BorderBrush = Brush(White(8)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 14, 22, 14),
            MinHeight = 76,
        };
        Squircle.Clip(card, 28);
        // Hover lifts the glass 6% white.
        card.PointerEntered += (_, _) => card.Background = Brush(White(18));
        card.PointerExited += (_, _) => card.Background = Brush(White(12));
        return card;
    }

    // Controls on the open page follow changes made elsewhere (the tray menu's Hide island, Reset): each registers how to
    // re-read its value. _syncing stops a control that is being set from writing the value straight back.
    readonly List<Action> _sync = [];
    bool _syncing;

    void OnSettingsChanged()
    {
        _syncing = true;
        try { foreach (var refresh in _sync) refresh(); }
        finally { _syncing = false; }
    }

    ToggleSwitch Toggle(Func<Settings, bool> get, Action<Settings, bool> set)
    {
        var t = new ToggleSwitch { IsOn = get(Settings.Current), OnContent = "", OffContent = "", MinWidth = 0, Width = 44 };
        t.Toggled += (_, _) => { if (!_syncing && t.IsOn != get(Settings.Current)) Settings.Update(s => set(s, t.IsOn)); };
        _sync.Add(() => { if (t.IsOn != get(Settings.Current)) t.IsOn = get(Settings.Current); });
        return t;
    }

    /// <summary>Short lists become a round segmented control (selected = white pill); long ones stay a drop-down.</summary>
    FrameworkElement Choice(string[] items, Func<Settings, int> get, Action<Settings, int> set)
    {
        if (items.Sum(i => i.Length) <= 28) return Segmented(items, get, set);
        var c = new ComboBox { MinWidth = 170, CornerRadius = new CornerRadius(0) };
        Squircle.Clip(c, Squircle.Pill);
        c.DropDownOpened += (_, _) => // the list opens in a popup of its own
        {
            foreach (var p in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(c.XamlRoot))
                if (p.Child is not null) Squircle.ClipPart(p.Child, "PopupBorder", 20);
        };
        foreach (var i in items) c.Items.Add(i);
        c.SelectedIndex = get(Settings.Current);
        c.SelectionChanged += (_, _) => { if (!_syncing && c.SelectedIndex >= 0 && c.SelectedIndex != get(Settings.Current)) Settings.Update(s => set(s, c.SelectedIndex)); };
        _sync.Add(() => { if (c.SelectedIndex != get(Settings.Current)) c.SelectedIndex = get(Settings.Current); });
        return c;
    }

    Border Segmented(string[] items, Func<Settings, int> get, Action<Settings, int> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var box = new Border { Child = row, Padding = new Thickness(5), Height = 44, Background = Brush(Windows.UI.Color.FromArgb(0x2E, 0, 0, 0)) };
        Squircle.Clip(box, 22);
        void Build()
        {
            row.Children.Clear();
            int now = get(Settings.Current);
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var b = Pill(items[i], i == now, 15, new Thickness(14, 0, 14, 0), 34);
                b.Click += (_, _) => { if (index != get(Settings.Current)) { Settings.Update(s => set(s, index)); Build(); } };
                row.Children.Add(b);
            }
        }
        Build();
        _sync.Add(Build);
        return box;
    }

    /// <summary>A note under a card that shows only while <paramref name="text"/> returns something, e.g. why the glass is solid.</summary>
    TextBlock Note(Func<string?> text)
    {
        var t = new TextBlock { TextWrapping = TextWrapping.Wrap, Style = Res<Style>("CaptionTextBlockStyle"), Foreground = Res<Brush>("SystemFillColorCautionBrush"), Margin = new Thickness(24, 2, 16, 6) };
        void Refresh() { string? s = text(); t.Text = s ?? ""; t.Visibility = s is null ? Visibility.Collapsed : Visibility.Visible; }
        Refresh();
        _sync.Add(Refresh);
        return t;
    }
}
