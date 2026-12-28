using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using OledCare.Core;
using OledCare.Native;
using Shapes = System.Windows.Shapes;

namespace OledCare.UI;

public sealed partial class SettingsWindow : Window
{
    private static string T(string en, string cs) => L.T(en, cs);

    private static (string Id, string Label, string IconPath, string Tip)[] GetNavItems() =>
    [
        ("overview", T("Overview", "Přehled"), "M3 10 L10 3 L17 10 V17 H12 V12 H8 V17 H3 Z",
            T("Protection status, Pixel Refresh timer, daily stats and quick actions.", "Přehled stavu ochrany, časovač Pixel Refresh, statistiky a rychlé akce.")),
        ("desktop", T("Icons & Taskbar", "Ikony & Lišta"), "M2 4 H18 V14 H2 Z M6 17 H14 M10 14 V17",
            T("Configure desktop icon auto-hide, taskbar hiding and pure black wallpaper.", "Nastavení automatického skrývání ikon na ploše, hlavního panelu a černé tapety.")),
        ("dimming", T("Dimming & Focus", "Stmívání & Focus"), "M12 3 A7 7 0 1 0 17 14.5 A5.5 5.5 0 1 1 12 3 Z",
            T("Idle dimming, #000000 blackout with orbiting clock and Focus Dimmer.", "Postupné stmívání při nečinnosti, blackout s posuvnými hodinami a Focus Dimmer.")),
        ("zones", T("Dim Zones", "Zóny"), "M3 3 H10 V10 H3 Z M12 10 H17 V17 H12 Z M3 13 H9 V17 H3 Z",
            T("Custom click-through dim rectangles over static toolbars, sidebars and HUDs.", "Vlastní průsvitné ztmavovací obdélníky přes statické lišty, panely a HUDy.")),
        ("monitors", T("Monitors & Brightness", "Monitory & Jas"), "M2 3 H18 V13 H2 Z M7 17 H13 M10 13 V17",
            T("Select target OLED monitors and adjust DDC/CI hardware brightness.", "Výběr cílových OLED monitorů a hardwarové řízení jasu přes DDC/CI.")),
        ("system", T("Hotkeys & System", "Zkratky & Systém"), "M4 6 H16 M4 10 H16 M4 14 H10",
            T("Global hotkeys, Pixel Refresh interval, language and Windows auto-start.", "Globální klávesové zkratky, interval Pixel Refresh, jazyk a auto-start s Windows.")),
    ];

    private static (string Key, string Label, string Tip)[] GetHotkeyItems() =>
    [
        ("blackout", T("OLED Blackout / Wake", "Blackout OLED / Probuzení"),
            T("Immediately blanks target OLED monitors with pure #000000 without sleeping the PC. Mouse movement or keypress wakes the screen.", "Okamžitě zčerní cílový OLED monitor čistou #000000 vrstvou bez uspání PC. Pohyb myší nebo klávesa obraz probudí.")),
        ("toggle_icons", T("Toggle desktop icons", "Skrýt / zobrazit ikony"),
            T("Manually toggles desktop icon visibility without changing their layout.", "Ručně přepne viditelnost ikon na ploše bez změny jejich rozložení.")),
        ("cycle_taskbar", T("Cycle taskbar mode", "Přepnout režim lišty"),
            T("Cycles taskbar mode: Off → Native auto-hide → Aggressive hide.", "Postupně přepíná režim hlavního panelu: Vypnuto → Nativní auto-hide → Agresivní skrytí.")),
        ("toggle_focus_dim", T("Focus Dimmer", "Focus Dimmer"),
            T("Toggles dimming of inactive windows and background behind the active window.", "Zapne nebo vypne ztmavení pozadí a neaktivních oken za právě aktivním oknem.")),
        ("toggle_zones", T("Dim zones", "Ztmavovací zóny"),
            T("Quickly shows or hides all configured custom dim zones.", "Rychle zobrazí nebo skryje všechny nastavené ztmavovací zóny.")),
        ("brightness_up", T("Increase brightness", "Zvýšit jas monitoru"),
            T("Increases target monitor DDC/CI hardware brightness by the configured step (default Ctrl+Alt+Up).", "Zvýší hardwarový jas cílového monitoru přes DDC/CI o nastavený krok (výchozí Ctrl+Alt+Up).")),
        ("brightness_down", T("Decrease brightness", "Snížit jas monitoru"),
            T("Decreases target monitor DDC/CI hardware brightness by the configured step (default Ctrl+Alt+Down).", "Sníží hardwarový jas cílového monitoru přes DDC/CI o nastavený krok (výchozí Ctrl+Alt+Down).")),
        ("open_settings", T("Open settings", "Otevřít nastavení"),
            T("Opens or brings this Settings window to the foreground.", "Otevře nebo přenese do popředí toto okno nastavení.")),
        ("panic_restore", T("Emergency Restore all", "Nouzové obnovení vše"),
            T("Restores changed items and pauses protection until Resume.", "Obnoví změněné položky a pozastaví ochranu do volby Pokračovat.")),
    ];

    private readonly ISettingsBackend _host;
    private readonly Action _openPicker;
    private readonly Action _exitApp;
    private readonly ImageSource? _logo;
    private readonly Dictionary<string, Button> _navButtons = new();
    private readonly Dictionary<string, Border> _navBars = new();
    private readonly Dictionary<string, UIElement> _pages = new();
    private readonly List<Action> _syncActions = new();
    private readonly List<Action> _flushTextBoxes = new();
    private readonly List<Action> _flushHotkeys = new();

    private Border _statusBadge = new();
    private TextBlock _statusText = new();
    private Ellipse _statusDot = new();
    private TextBlock _sessionVal = new();
    private TextBlock _sessionSub = new();
    private Shapes.Path _ringArc = new();
    private TextBlock _kpiTodayActive = new();
    private TextBlock _kpiTodayProtected = new();
    private TextBlock _kpiBlackouts = new();
    private TextBlock _kpiResets = new();
    private WrapPanel _chipsPanel = new();
    private StackPanel _zonesPanel = new();
    private StackPanel _monitorsPanel = new();
    private StackPanel _hotkeysPanel = new();
    private Border _toastWrap = new();
    private TextBlock _toast = new();
    private System.Windows.Threading.DispatcherTimer? _toastTimer;
    private string _activeTab = "overview";

    public SettingsWindow(ISettingsBackend host, Action openPicker, Action exitApp)
    {
        _host = host;
        _openPicker = openPicker;
        _exitApp = exitApp;
        L.Current = L.Normalize(_host.Config.Language);

        Title = Storage.SettingsWindowTitle;
        Width = 980;
        Height = 720;
        MinWidth = 820;
        MinHeight = 580;
        Background = Theme.Bg;
        Foreground = Theme.Text;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _logo = Theme.LoadEmbeddedIcon();
        if (_logo is not null) Icon = _logo;

        Theme.ApplyTo(this);
        SourceInitialized += (_, _) => Win32.EnableDarkTitleBar(new WindowInteropHelper(this).Handle);

        RebuildUi("overview");
        _host.StateChanged += OnHostStateChanged;
        Closing += (_, _) => FlushPendingEdits();
        Closed += (_, _) => _host.StateChanged -= OnHostStateChanged;
    }

    public SettingsWindow(DaemonHost host, Action openPicker, Action exitApp) : this(new InProcessSettingsBackend(host), openPicker, exitApp) { }

    private void RebuildUi(string tabId)
    {
        _navButtons.Clear();
        _navBars.Clear();
        _pages.Clear();
        _syncActions.Clear();
        _flushTextBoxes.Clear();
        _flushHotkeys.Clear();

        _statusBadge = new();
        _statusText = new();
        _statusDot = new();
        _sessionVal = new();
        _sessionSub = new();
        _ringArc = new();
        _kpiTodayActive = new();
        _kpiTodayProtected = new();
        _kpiBlackouts = new();
        _kpiResets = new();
        _chipsPanel = new();
        _zonesPanel = new();
        _monitorsPanel = new();
        _hotkeysPanel = new();
        _toastWrap = new();
        _toast = new();

        Content = BuildLayout(_logo);
        ShowTab(tabId);
        RefreshLive();
    }

    private void OnHostStateChanged() => Dispatcher.BeginInvoke(RefreshLive);

    public void FlushPendingEdits()
    {
        foreach (var flush in _flushTextBoxes) flush();
        foreach (var flush in _flushHotkeys.ToList()) flush();
    }

    public void SelectTabForCapture(string tabId)
    {
        ShowTab(tabId);
        RefreshLive();
        if (tabId == "zones") RenderZones();
        if (tabId == "monitors") RenderMonitors();
        if (tabId == "system") RenderHotkeys();
    }

    private UIElement BuildLayout(ImageSource? logo)
    {
        var root = new Grid { Background = Theme.Bg };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(238) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var side = new Border
        {
            Background = Theme.Sidebar,
            BorderBrush = Theme.Border,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(14, 18, 14, 16),
        };
        var sideDock = new DockPanel();

        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 18) };
        if (logo is not null)
        {
            brand.Children.Add(new Image
            {
                Source = logo,
                Width = 32, Height = 32,
                Margin = new Thickness(0, 0, 11, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        var brandTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandTxt.Children.Add(new TextBlock { Text = "OLED Care", FontSize = 15.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Title });
        brandTxt.Children.Add(new TextBlock { Text = "v1.1.0 • Native .NET 8", FontSize = 11, Foreground = Theme.Muted });
        brand.Children.Add(brandTxt);
        DockPanel.SetDock(brand, Dock.Top);
        sideDock.Children.Add(brand);

        var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        footer.Children.Add(new Border { Height = 1, Background = Theme.Border, Margin = new Thickness(0, 0, 0, 12) });

        _statusBadge.CornerRadius = new CornerRadius(10);
        _statusBadge.BorderThickness = new Thickness(1);
        _statusBadge.Padding = new Thickness(12, 8, 12, 8);
        _statusBadge.Margin = new Thickness(0, 0, 0, 10);
        var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _statusDot.Width = 8; _statusDot.Height = 8;
        _statusDot.VerticalAlignment = VerticalAlignment.Center;
        _statusDot.Margin = new Thickness(0, 0, 9, 0);
        _statusText.FontSize = 12.5; _statusText.FontWeight = FontWeights.Medium;
        pillRow.Children.Add(_statusDot);
        pillRow.Children.Add(_statusText);
        _statusBadge.Child = pillRow;
        Theme.SetTip(_statusBadge, T("Current background protection status. Teal = active, amber = paused, gray = disabled.", "Aktuální stav ochranné služby na pozadí. Zelená = aktivní, žlutá = pozastaveno, šedá = vypnuto."));
        footer.Children.Add(_statusBadge);

        var exitBtn = MakeButton(T("Exit and restore all", "Ukončit a obnovit vše"), Theme.Danger, Theme.DangerBg, Theme.DangerBorder,
            Theme.DangerBgHover, Theme.Danger, Theme.DangerBg, _exitApp,
            T("Cleanly exits OLED Care and restores the taskbar, desktop icons, original wallpaper and automatic brightness.", "Bezpečně ukončí OLED Care a obnoví hlavní panel, ikony na ploše, původní tapetu i automatický jas."));
        exitBtn.HorizontalContentAlignment = HorizontalAlignment.Center;
        footer.Children.Add(exitBtn);

        DockPanel.SetDock(footer, Dock.Bottom);
        sideDock.Children.Add(footer);

        var nav = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
        foreach (var item in GetNavItems())
        {
            var bar = new Border
            {
                Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5),
                Background = Theme.Accent, Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var iconPath = new Shapes.Path
            {
                Data = Geometry.Parse(item.IconPath),
                Width = 15, Height = 15, Stretch = Stretch.Uniform,
                Stroke = Theme.Muted, StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
            };
            var lbl = new TextBlock { Text = item.Label, VerticalAlignment = VerticalAlignment.Center };
            var contentRow = new StackPanel { Orientation = Orientation.Horizontal };
            contentRow.Children.Add(bar);
            contentRow.Children.Add(iconPath);
            contentRow.Children.Add(lbl);

            var btn = new Button
            {
                Content = contentRow,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                BorderThickness = new Thickness(1),
                Style = Theme.BuildButtonStyle(Theme.Surface2, Theme.Border, Theme.SurfacePress),
                Tag = iconPath,
            };
            Theme.SetTip(btn, item.Tip);
            var id = item.Id;
            btn.Click += (_, _) => ShowTab(id);
            _navButtons[id] = btn;
            _navBars[id] = bar;
            nav.Children.Add(btn);
        }
        sideDock.Children.Add(nav);
        side.Child = sideDock;
        Grid.SetColumn(side, 0);
        root.Children.Add(side);

        _pages["overview"] = BuildOverviewPage();
        _pages["desktop"] = BuildDesktopPage();
        _pages["dimming"] = BuildDimmingPage();
        _pages["zones"] = BuildZonesPage();
        _pages["monitors"] = BuildMonitorsPage();
        _pages["system"] = BuildSystemPage();

        var right = new Grid { Background = Theme.Bg };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(28, 22, 28, 28),
        };
        var hostPanel = new StackPanel { MaxWidth = 840, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var p in _pages.Values) hostPanel.Children.Add(p);
        scroll.Content = hostPanel;
        right.Children.Add(scroll);

        _toastWrap.Background = Theme.Freeze(Color.FromRgb(9, 24, 22));
        _toastWrap.BorderBrush = Theme.AccentBorder;
        _toastWrap.BorderThickness = new Thickness(1);
        _toastWrap.CornerRadius = new CornerRadius(9);
        _toastWrap.Padding = new Thickness(14, 9, 14, 9);
        _toastWrap.HorizontalAlignment = HorizontalAlignment.Right;
        _toastWrap.VerticalAlignment = VerticalAlignment.Bottom;
        _toastWrap.Margin = new Thickness(0, 0, 24, 20);
        _toastWrap.Visibility = Visibility.Collapsed;
        _toastWrap.IsHitTestVisible = false;
        _toast.Foreground = Theme.Accent;
        _toast.FontSize = 12.5;
        _toast.FontWeight = FontWeights.Medium;
        _toastWrap.Child = _toast;
        right.Children.Add(_toastWrap);

        Grid.SetColumn(right, 1);
        root.Children.Add(right);
        return root;
    }

    private void ShowTab(string id)
    {
        _activeTab = id;
        foreach (var (k, el) in _pages) el.Visibility = k == id ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (k, btn) in _navButtons)
        {
            bool active = k == id;
            btn.Foreground = active ? Theme.Title : Theme.Muted;
            btn.Background = active ? Theme.AccentBg : Brushes.Transparent;
            btn.BorderBrush = active ? Theme.AccentBorder : Brushes.Transparent;
            _navBars[k].Visibility = active ? Visibility.Visible : Visibility.Hidden;
            if (btn.Tag is Shapes.Path ip) ip.Stroke = active ? Theme.Accent : Theme.Muted;
        }
        if (id == "zones") RenderZones();
        if (id == "monitors") RenderMonitors();
        if (id == "system") RenderHotkeys();
    }

    private UIElement BuildOverviewPage()
    {
        var master = MakeSyncedToggle(
            () => _host.Config.Enabled,
            v => { _host.Config.Enabled = v; _host.SaveAndApplyConfig(); Toast(v ? T("Protection enabled", "Hlavní ochrana zapnuta") : T("Protection disabled", "Hlavní ochrana vypnuta")); },
            T("Master protection", "Hlavní ochrana"),
            T("Global toggle for all OLED Care protections. Turning it off temporarily restores hidden icons, taskbar, wallpaper and overlays.", "Globální vypínač celé OLED Care ochrany. Po vypnutí se skryté ikony, taskbar, černá tapeta i všechny vrstvy dočasně vrátí."));

        var page = PageHeader(
            T("Protection overview", "Přehled ochrany"),
            T("Quick controls, panel hygiene and daily stats. Hover over any switch or option for detailed help.", "Okamžité ovládání, hygiena panelu a denní statistiky. Najeď myší na libovolný prvek pro podrobnou nápovědu."),
            master);

        var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var hero = MakeCard(noBottomMargin: true);
        var heroRow = new Grid();
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var ringGrid = new Grid { Width = 108, Height = 108, Margin = new Thickness(0, 0, 18, 0) };
        ringGrid.Children.Add(new Ellipse { Stroke = Theme.Freeze(Color.FromRgb(22, 28, 39)), StrokeThickness = 8 });
        _ringArc.Stroke = Theme.Accent;
        _ringArc.StrokeThickness = 8;
        _ringArc.StrokeStartLineCap = PenLineCap.Round;
        _ringArc.StrokeEndLineCap = PenLineCap.Round;
        ringGrid.Children.Add(_ringArc);
        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        _sessionVal.FontSize = 19; _sessionVal.FontWeight = FontWeights.SemiBold; _sessionVal.Foreground = Theme.Title;
        _sessionVal.HorizontalAlignment = HorizontalAlignment.Center;
        center.Children.Add(_sessionVal);
        center.Children.Add(new TextBlock { Text = T("active session", "aktivní relace"), FontSize = 10.5, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center });
        ringGrid.Children.Add(center);
        Theme.SetTip(ringGrid, T("Continuous screen-on time since last reset / Pixel Refresh. Pauses automatically during blackout or when the PC is locked.", "Nepřetržitá doba svícení OLED panelu od posledního resetu / Pixel Refresh. Při blackoutu nebo zamknutém PC se časovač pozastaví."));
        Grid.SetColumn(ringGrid, 0);
        heroRow.Children.Add(ringGrid);

        var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        meta.Children.Add(new TextBlock { Text = T("Pixel Refresh cycle", "Cyklus Pixel Refresh"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Theme.Title, Margin = new Thickness(0, 0, 0, 4) });
        _sessionSub.Foreground = Theme.Muted; _sessionSub.FontSize = 12; _sessionSub.Margin = new Thickness(0, 0, 0, 12);
        meta.Children.Add(_sessionSub);
        var resetBtn = MakeNeutralButton(T("Reset timer", "Vynulovat časovač"),
            () => { _host.ExecuteAction(TrayAction.ResetSession); Toast(T("Pixel Refresh timer reset", "Časovač Pixel Refresh vynulován")); },
            T("Manually resets the active session timer (for example, right after running Pixel Refresh in your monitor menu).", "Ručně vynuluje časovač aktivní relace — například po dokončení Pixel Refresh přímo v menu monitoru."));
        resetBtn.HorizontalAlignment = HorizontalAlignment.Left;
        meta.Children.Add(resetBtn);
        Grid.SetColumn(meta, 1);
        heroRow.Children.Add(meta);
        hero.Child = heroRow;
        Grid.SetColumn(hero, 0);
        topGrid.Children.Add(hero);

        var kpiCard = MakeCard(noBottomMargin: true);
        var kpiStack = new StackPanel();
        kpiStack.Children.Add(CardTitle(T("Protection stats", "Statistiky ochrany"),
            T("Summary of daily screen-on time and time spent dimmed or fully blacked out.", "Přehled souhrnného používání a času, kdy byl panel ztmavený nebo vypnutý.")));
        var kg = new Grid();
        kg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        kg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        kg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        kg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        kg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        kg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        void PutKpi(UIElement el, int r, int c) { Grid.SetRow(el, r); Grid.SetColumn(el, c); kg.Children.Add(el); }
        PutKpi(MakeKpi(_kpiTodayActive, T("Active today", "Dnes aktivní"), Theme.Title, T("Total time today with the display active and unlocked.", "Celková dnešní doba, kdy byl displej aktivně zapnutý a neuzamčený.")), 0, 0);
        PutKpi(MakeKpi(_kpiTodayProtected, T("Protected today", "Dnes chráněno"), Theme.Accent, T("Total time today spent dimmed, in blackout or locked.", "Doba v blackoutu, ztmavení nebo při zamčené pracovní stanici.")), 0, 2);
        PutKpi(MakeKpi(_kpiBlackouts, T("Blackouts today", "Blackouty dnes"), Theme.Title, T("How many times full OLED blackout activated today.", "Kolikrát se dnes aktivovalo plné zčernění OLED panelu.")), 2, 0);
        PutKpi(MakeKpi(_kpiResets, T("Cycle resets", "Resetů cyklu"), Theme.Title, T("Total number of Pixel Refresh cycle resets (manual and automatic).", "Celkový počet vynulování cyklu Pixel Refresh (ručně i automaticky po pauze/spánku).")), 2, 2);
        kpiStack.Children.Add(kg);
        kpiCard.Child = kpiStack;
        Grid.SetColumn(kpiCard, 2);
        topGrid.Children.Add(kpiCard);
        page.Children.Add(topGrid);

        var actCard = MakeCard();
        var actStack = new StackPanel();
        actStack.Children.Add(CardTitle(T("Quick actions", "Rychlé akce"),
            T("Instant controls for core protections — also accessible via global hotkeys and the tray menu.", "Okamžité přepínače hlavních ochranných funkcí — dostupné i přes zkratky a tray menu.")));
        var acts = new WrapPanel();
        acts.Children.Add(MarginBtn(MakeAccentButton(T("Blackout OLED now", "Blackout OLED nyní"), () => _host.ExecuteAction(TrayAction.ToggleBlackout),
            T("Immediately covers target OLED monitors with pure #000000 without sleeping the PC (Ctrl+Alt+B).", "Okamžitě překryje cílové OLED monitory čistou #000000 vrstvou bez uspání PC (Ctrl+Alt+B)."))));
        acts.Children.Add(MarginBtn(MakeNeutralButton(T("Toggle icons", "Přepnout ikony"), () => { _host.ExecuteAction(TrayAction.ToggleIcons); Toast(T("Desktop icons toggled", "Ikony přepnuty")); },
            T("Instantly hides or shows desktop icons (Ctrl+Alt+I) while preserving icon layout.", "Okamžitě skryje nebo zobrazí ikony na ploše (Ctrl+Alt+I) bez rozhození rozložení."))));
        acts.Children.Add(MarginBtn(MakeNeutralButton(T("Pick zone", "Vybrat zónu myší"), () => _openPicker(),
            T("Opens a translucent screen overlay to drag-select a static bar, sidebar or HUD to dim.", "Spustí výběrový režim přes obrazovku — tažením myší označíš oblast, která se má ztmavovat."))));
        acts.Children.Add(MarginBtn(MakeNeutralButton(T("Pause 15 min", "Pozastavit 15 min"), () => { _host.ExecuteAction(TrayAction.Pause15m); Toast(T("Paused for 15 minutes", "Pozastaveno na 15 min")); },
            T("Temporarily pauses all hiding and dimming for 15 minutes.", "Dočasně pozastaví skrývání a stmívání na 15 minut."))));
        acts.Children.Add(MarginBtn(MakeNeutralButton(T("Pause 1 hour", "Pozastavit 1 hod"), () => { _host.ExecuteAction(TrayAction.Pause60m); Toast(T("Paused for 1 hour", "Pozastaveno na 1 hod")); },
            T("Temporarily pauses protection for 60 minutes (useful for presentations or color work).", "Dočasně pozastaví ochranu na 60 minut."))));
        acts.Children.Add(MarginBtn(MakeNeutralButton(T("Resume", "Pokračovat"), () => { _host.ExecuteAction(TrayAction.Resume); Toast(T("Protection resumed", "Ochrana obnovena")); },
            T("Ends an active pause and resumes protection immediately.", "Zruší probíhající pozastavení a hned obnoví ochranu."))));
        acts.Children.Add(MarginBtn(MakeDangerButton(T("Restore all (Panic)", "Obnovit vše (Panic)"), () => { _host.PanicRestore(); Toast(T("Paused until Resume", "Pozastaveno do volby Pokračovat")); },
            T("Emergency restore (Ctrl+Alt+Shift+R): disables all protections and restores taskbar, icons, wallpaper and automatic brightness.", "Nouzová obnova (Ctrl+Alt+Shift+R): vypne všechny ochrany a vrátí taskbar, ikony, původní tapetu i jas."))));
        actStack.Children.Add(acts);
        actCard.Child = actStack;
        page.Children.Add(actCard);

        var stCard = MakeCard();
        var stStack = new StackPanel();
        stStack.Children.Add(CardTitle(T("Live module status", "Aktuální stav modulů"),
            T("Real-time overview of enabled features and current idle duration.", "Živý přehled zapnutých funkcí a naměřené doby nečinnosti.")));
        stStack.Children.Add(_chipsPanel);
        stCard.Child = stStack;
        page.Children.Add(stCard);
        return page;
    }

    private UIElement BuildDesktopPage()
    {
        var cfg = _host.Config;
        var page = PageHeader(T("Desktop icons & Taskbar", "Ikony na ploše & Hlavní panel"),
            T("Safely hides static Windows UI elements without resetting your icon layout.", "Bezpečné skrývání statických prvků Windows bez rozhození rozložení ikon."));

        var ic = MakeCard();
        var is_ = new StackPanel();
        is_.Children.Add(CardTitle(T("Desktop icons", "Ikony na ploše"),
            T("Toggles icon visibility via Win32 SysListView32 — right-clicking the desktop continues to work.", "Ovládá viditelnost ikon přes Win32 SysListView32 — pravý klik na plochu zůstává funkční.")));
        is_.Children.Add(MakeComboRow(
            T("Icon hiding mode", "Režim skrývání ikon"),
            T("Controls when desktop icons automatically hide.", "Rozhoduje, kdy mají ikony na ploše automaticky zmizet."),
            T("Off = leave icons untouched.\nHide when idle = hide after idle timeout and show again on input.\nAlways hidden = keep hidden (toggle anytime with Ctrl+Alt+I).", "Vypnuto = ponechá ikony beze změny.\nSkrýt při nečinnosti = ikony zmizí po nastavené době a vrátí se při pohybu myší.\nVždy skryté = ikony jsou schované neustále (přepíná Ctrl+Alt+I)."),
            [("off", T("Off (unchanged)", "Vypnuto (nezměněno)")), ("idle", T("Hide when idle", "Skrýt při nečinnosti")), ("always", T("Always hidden", "Vždy skryté"))],
            () => cfg.DesktopIcons.Mode,
            v => { cfg.DesktopIcons.Mode = v; if (v == "off") cfg.DesktopIcons.HiddenManual = false; _host.SaveAndApplyConfig(); Toast(T("Icon mode saved", "Režim ikon uložen")); }));
        is_.Children.Add(MakeDivider());
        is_.Children.Add(MakeSliderRow(
            T("Idle delay before hiding icons", "Čas nečinnosti pro skrytí ikon"), "",
            T("Seconds without mouse or keyboard input before icons hide in 'Hide when idle' mode.", "Po kolika sekundách bez vstupu se ikony v režimu „Při nečinnosti“ skryjí."),
            5, 600, 5, () => cfg.DesktopIcons.IdleSeconds, v => $"{(int)v} s",
            v => { cfg.DesktopIcons.IdleSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ic.Child = is_;
        page.Children.Add(ic);

        var tb = MakeCard();
        var ts = new StackPanel();
        ts.Children.Add(CardTitle(T("Taskbar", "Hlavní panel (Taskbar)"),
            T("Eliminates the bright bottom bar and the 1–2 px Windows auto-hide sliver.", "Odstraní jasný spodní pruh i 2px prosvítající linku Windows auto-hide lišty.")));
        ts.Children.Add(MakeComboRow(
            T("Taskbar mode", "Režim hlavního panelu"),
            T("Aggressive mode hides the taskbar window completely so not even a thin line remains.", "Agresivní režim úplně skryje okno lišty, takže neprosvítá ani tenká linka."),
            T("Off = Windows default.\nNative auto-hide = enables standard Windows auto-hide (often leaves a 1–2 px line).\nAggressive hide = fully hides the taskbar window with zero sliver and reveals on edge hover or Start menu.", "Vypnuto = výchozí Windows.\nNativní auto-hide = standardní skrývání Windows (může zůstat 1–2 px linka).\nAgresivní skrytí = skryje celé okno lišty bez linky a vysune se při najetí k okraji nebo Start menu."),
            [("off", T("Off (Windows default)", "Vypnuto (výchozí Windows)")), ("native", T("Native auto-hide", "Nativní auto-hide")), ("aggressive", T("Aggressive hide (no sliver)", "Agresivní skrytí (bez linky)"))],
            () => cfg.Taskbar.Mode,
            v => { cfg.Taskbar.Mode = v; _host.SaveAndApplyConfig(); Toast(T("Taskbar mode saved", "Režim lišty uložen")); }));
        ts.Children.Add(MakeDivider());
        ts.Children.Add(MakeSliderRow(
            T("Edge reveal delay", "Zpoždění zobrazení u okraje"),
            T("Prevents accidental pop-up when moving quickly past the screen edge.", "Zabraňuje náhodnému vysunutí lišty při rychlém přejezdu myší."),
            T("Milliseconds the cursor must stay at the screen edge before revealing the hidden taskbar.", "Jak dlouho musí kurzor zůstat na okraji obrazovky, než se skrytý panel zobrazí."),
            0, 800, 20, () => cfg.Taskbar.RevealDelayMs, v => $"{(int)v} ms",
            v => { cfg.Taskbar.RevealDelayMs = (int)v; _host.SaveAndApplyConfig(); }));
        ts.Children.Add(MakeDivider());
        ts.Children.Add(MakeSliderRow(
            T("Auto-rehide delay", "Zpoždění opětovného skrytí"), "",
            T("Milliseconds the taskbar stays visible after the cursor leaves the bar area.", "Jak dlouho zůstane lišta viditelná poté, co kurzor opustí její oblast."),
            150, 2000, 50, () => cfg.Taskbar.HideDelayMs, v => $"{(int)v} ms",
            v => { cfg.Taskbar.HideDelayMs = (int)v; _host.SaveAndApplyConfig(); }));
        ts.Children.Add(MakeDivider());
        ts.Children.Add(MakeSliderRow(
            T("Edge trigger width", "Citlivost okraje obrazovky"), "",
            T("Active edge zone thickness in pixels that triggers taskbar reveal (2–3 px recommended).", "Tloušťka aktivní zóny u okraje monitoru v pixelech pro vysunutí panelu."),
            1, 10, 1, () => cfg.Taskbar.EdgeTriggerPx, v => $"{(int)v} px",
            v => { cfg.Taskbar.EdgeTriggerPx = (int)v; _host.SaveAndApplyConfig(); }));
        tb.Child = ts;
        page.Children.Add(tb);

        var wp = MakeCard();
        wp.Child = MakeToggleRow(
            T("Pure black OLED wallpaper (#000000)", "Čistě černá OLED tapeta (#000000)"),
            T("Original wallpaper is backed up and automatically restored when disabled or on exit.", "Původní tapeta je zálohována a při vypnutí nebo ukončení se automaticky obnoví."),
            T("Sets the desktop background to true #000000 black so OLED pixels remain off. Original wallpaper path is stored in recovery_state.json.", "Nastaví plochu na skutečnou černou (#000000). Původní tapeta se uloží do recovery_state.json."),
            () => cfg.Wallpaper.BlackEnabled,
            v => { cfg.Wallpaper.BlackEnabled = v; _host.SaveAndApplyConfig(); Toast(v ? T("Black wallpaper enabled", "Černá tapeta zapnuta") : T("Original wallpaper restored", "Původní tapeta obnovena")); });
        page.Children.Add(wp);
        return page;
    }

    private UIElement BuildDimmingPage()
    {
        var cfg = _host.Config;
        var page = PageHeader(T("Dimming, Blackout & Focus Dimmer", "Stmívání, Blackout & Focus Dimmer"),
            T("Native GDI #000000 layered overlays — HDR-safe and completely click-through.", "Nativní GDI černé vrstvy (#000000) — bezpečné pro HDR a plně průchozí pro klikání."));

        var idc = MakeCard();
        var ids = new StackPanel();
        ids.Children.Add(CardTitleToggle(
            T("Progressive idle dim & Blackout", "Postupné stmívání & Blackout"),
            T("Automatically dims and eventually blanks target OLED monitors after inactivity.", "Automaticky ztmaví a po delší nečinnosti zcela zčerní vybrané OLED monitory."),
            () => cfg.IdleDim.Enabled,
            v => { cfg.IdleDim.Enabled = v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeSliderRow(
            T("Soft dim after", "Jemné ztmavení po"),
            T("Set to 0 to skip soft dimming.", "Hodnota 0 tento mezikrok vypne."),
            T("Seconds of inactivity before applying the intermediate dim overlay.", "Po kolika sekundách nečinnosti se aktivuje přechodové ztmavení."),
            0, 1800, 15, () => cfg.IdleDim.DimAfterSeconds, v => $"{(int)v} s",
            v => { cfg.IdleDim.DimAfterSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            T("Dim intensity", "Intenzita ztmavení"), "",
            T("Opacity of the #000000 overlay during soft idle dimming. Higher = darker.", "Průhlednost černé vrstvy během jemného ztmavení. Vyšší = tmavší obraz."),
            15, 95, 1, () => cfg.IdleDim.DimOpacity * 100, v => $"{(int)v} %",
            v => { cfg.IdleDim.DimOpacity = Math.Round(v / 100.0, 2); _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            T("Full blackout after", "Plný Blackout po"),
            T("Set to 0 to disable automatic blackout.", "Hodnota 0 vypne automatický blackout."),
            T("Seconds of inactivity before covering target monitors with 100% pure #000000.", "Po kolika sekundách nečinnosti se monitor překryje 100% černou (#000000)."),
            0, 3600, 30, () => cfg.IdleDim.BlackoutAfterSeconds, v => $"{(int)v} s",
            v => { cfg.IdleDim.BlackoutAfterSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeToggleRow(
            T("Orbiting dim clock during blackout", "Posuvné tmavé hodiny při Blackoutu"),
            T("Ultra-dim gray clock that shifts along a Lissajous path.", "Jemně šedé hodiny se pravidelně posouvají po dráze Lissajous."),
            T("Shows a minimal very dim clock during blackout. Regular shifting prevents static pixel wear.", "Zobrazí minimalistické tlumené hodiny během blackoutu s pravidelným posunem."),
            () => cfg.IdleDim.ShowClockOnBlackout,
            v => { cfg.IdleDim.ShowClockOnBlackout = v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            T("Clock brightness (gray level)", "Jas hodin (úroveň šedé)"), "",
            T("Clock text intensity from 10–80 (out of 255). Lower values are gentler on OLED panels in dark rooms.", "Jas textu hodin 10–80 (z 255). Nižší hodnota je šetrnější ve tmě."),
            10, 80, 2, () => cfg.IdleDim.ClockColorLevel, v => $"{(int)v}",
            v => { cfg.IdleDim.ClockColorLevel = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            T("Clock shift interval", "Interval posunu hodin"), "",
            T("How often the blackout clock moves to a new position.", "Jak často se hodiny při blackoutu přesunou na novou pozici."),
            10, 120, 5, () => cfg.IdleDim.ClockShiftSeconds, v => $"{(int)v} s",
            v => { cfg.IdleDim.ClockShiftSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            T("Mouse wake deadzone", "Práh probuzení myší"),
            T("Ignores tiny optical sensor jitter while blacked out.", "Ignoruje drobné zachvění senzoru během blackoutu."),
            T("Minimum distance in pixels the cursor must move to wake from blackout. Clicks and keypresses always wake immediately.", "Minimální vzdálenost pohybu myši pro probuzení. Kliknutí a klávesa probudí vždy."),
            1, 40, 1, () => cfg.IdleDim.WakeDeadzonePx, v => $"{(int)v} px",
            v => { cfg.IdleDim.WakeDeadzonePx = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeToggleRow(
            T("Pause dimming during fullscreen video / games", "Nestmívat při fullscreen videu / hře"), "",
            T("Prevents idle dimming and blackout when a foreground app covers the entire monitor.", "Zabraňuje ztmavení a blackoutu při běhu hry nebo videa přes celou obrazovku."),
            () => cfg.IdleDim.IgnoreFullscreen,
            v => { cfg.IdleDim.IgnoreFullscreen = v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeAppsBox(
            T("Excluded apps for idle dimming (1 .exe per line)", "Vyjmuté aplikace pro idle stmívání (1 .exe na řádek)"),
            T("Automatic dimming and blackout pause while any listed app is in the foreground (e.g. mpv.exe, vlc.exe).", "Pokud je některá z uvedených aplikací v popředí, stmívání a blackout se nespustí."),
            () => cfg.IdleDim.ExcludedApps,
            list => { cfg.IdleDim.ExcludedApps = list; _host.SaveAndApplyConfig(); Toast(T("Exclusions saved", "Výjimky uloženy")); }));
        idc.Child = ids;
        page.Children.Add(idc);

        var fdc = MakeCard();
        var fds = new StackPanel();
        fds.Children.Add(CardTitleToggle(
            T("Focus Dimmer (dim everything behind active window)", "Focus Dimmer (ztmaví pozadí za aktivním oknem)"),
            T("Places a click-through black layer strictly behind the active window so bright inactive windows stop wasting OLED luminance.", "Vloží click-through černou vrstvu těsně za aktivní okno, aby neaktivní okna zbytečně nesvítila."),
            () => cfg.FocusDim.Enabled,
            v => { cfg.FocusDim.Enabled = v; _host.SaveAndApplyConfig(); }));
        fds.Children.Add(MakeSliderRow(
            T("Background dim strength", "Síla ztmavení pozadí"), "",
            T("How strongly to dim inactive windows and desktop behind the active window.", "Jak moc se má ztmavit vše za aktivním oknem."),
            10, 90, 2, () => cfg.FocusDim.Opacity * 100, v => $"{(int)v} %",
            v => { cfg.FocusDim.Opacity = Math.Round(v / 100.0, 2); _host.SaveAndApplyConfig(); }));
        fds.Children.Add(MakeDivider());
        fds.Children.Add(MakeToggleRow(
            T("Disable Focus Dimmer in fullscreen", "Vypnout Focus Dimmer ve fullscreenu"), "",
            T("Temporarily disables Focus Dimmer while a game or video runs fullscreen.", "Při fullscreen hře nebo videu dočasně vypne ztmavovací vrstvu za oknem."),
            () => cfg.FocusDim.DisableInFullscreen,
            v => { cfg.FocusDim.DisableInFullscreen = v; _host.SaveAndApplyConfig(); }));
        fds.Children.Add(MakeAppsBox(
            T("Excluded apps for Focus Dimmer", "Vyjmuté aplikace pro Focus Dimmer"),
            T("Apps that should not trigger Focus Dimmer (typically Windows shell processes).", "Aplikace, při jejichž aktivaci se Focus Dimmer nemá zapínat."),
            () => cfg.FocusDim.ExcludedApps,
            list => { cfg.FocusDim.ExcludedApps = list; _host.SaveAndApplyConfig(); Toast(T("Exclusions saved", "Výjimky uloženy")); }));
        fdc.Child = fds;
        page.Children.Add(fdc);
        page.Children.Add(Profiles());
        return page;
    }

    private UIElement BuildZonesPage()
    {
        var cfg = _host.Config;
        var znMaster = MakeSyncedToggle(
            () => cfg.Zones.Enabled,
            v => { cfg.Zones.Enabled = v; _host.SaveAndApplyConfig(); },
            T("Zones enabled", "Zóny aktivní"),
            T("Master toggle for showing or hiding all custom dim zones (Ctrl+Alt+Z).", "Hlavní přepínač pro zobrazení nebo skrytí všech ztmavovacích zón (Ctrl+Alt+Z)."));

        var page = PageHeader(T("Custom dim zones", "Vlastní ztmavovací zóny"),
            T("Click-through #000000 overlays over static browser toolbars, sidebars, widgets or game HUDs.", "Click-through vrstvy přes statické lišty prohlížeče, postranní panely, widgety nebo HUDy."),
            znMaster);

        var top = MakeCard();
        var ts = new StackPanel();
        ts.Children.Add(MakeToggleRow(
            T("Hide zones during fullscreen apps / games", "Skrýt zóny při fullscreen aplikaci / hře"), "",
            T("Automatically hides custom dim zones when an app or game runs fullscreen.", "Automaticky skryje vlastní zóny při hře nebo videu na celou obrazovku."),
            () => cfg.Zones.HideInFullscreen,
            v => { cfg.Zones.HideInFullscreen = v; _host.SaveAndApplyConfig(); }));
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(MarginBtn(MakeAccentButton(T("Pick zone on screen", "Vybrat zónu myší"), () => _openPicker(),
            T("Hides this window briefly and lets you drag any rectangle on screen (Esc or right-click cancels).", "Dočasně skryje okno a dovolí natáhnout myší přesný obdélník (Esc / pravý klik zruší)."))));
        foreach (var (key, label, tip) in new[]
        {
            ("browser_top", T("+ Top bar", "+ Horní lišta"), T("Adds a horizontal dim zone across the browser toolbar.", "Přidá vodorovnou zónu přes horní panel prohlížeče.")),
            ("left_sidebar", T("+ Left panel", "+ Levý panel"), T("Adds a vertical zone along the left edge (e.g. Discord servers or IDE sidebar).", "Přidá svislou zónu podél levého okraje.")),
            ("right_sidebar", T("+ Right panel", "+ Pravý panel"), T("Adds a vertical zone along the right edge of the monitor.", "Přidá svislou zónu podél pravého okraje monitoru.")),
            ("bottom_strip", T("+ Bottom strip", "+ Spodní pruh"), T("Adds a thin strip along the bottom edge (e.g. status bar).", "Přidá tenkou spodní zónu (např. stavový řádek).")),
        })
        {
            row.Children.Add(MarginBtn(MakeNeutralButton(label, () =>
            {
                var mons = _host.GetSnapshot().Monitors;
                if (mons.Count == 0) return;
                var target = mons.FirstOrDefault(m => cfg.TargetMonitors.Contains(m.Device)) ?? mons[0];
                _host.AddZone(AppConfig.CreatePreset(key, target));
                RenderZones();
                Toast(T("Zone preset added", "Předvolba zóny přidána"));
            }, tip)));
        }
        ts.Children.Add(row);
        top.Child = ts;
        page.Children.Add(top);

        var listCard = MakeCard();
        var ls = new StackPanel();
        ls.Children.Add(CardTitle(T("Active zones", "Aktivní zóny"),
            T("Adjust opacity, toggle or remove each zone individually. All overlays pass mouse clicks through.", "Každou zónu můžeš zvlášť ztmavit, vypnout nebo smazat. Vrstvy vždy propouštějí klikání.")));
        ls.Children.Add(_zonesPanel);
        listCard.Child = ls;
        page.Children.Add(listCard);
        return page;
    }

    private UIElement BuildMonitorsPage()
    {
        var cfg = _host.Config;
        var page = PageHeader(T("Monitors & hardware brightness (DDC/CI)", "Monitory & hardwarový jas (DDC/CI)"),
            T("Choose target OLED monitors. When none are selected, protections apply to every connected display.", "Vyber cílové OLED monitory. Pokud není vybrán žádný, ochrana působí na všechny připojené displeje."));
        page.Children.Add(_monitorsPanel);

        var ddcCard = MakeCard();
        var ds = new StackPanel();
        ds.Children.Add(CardTitleToggle(
            T("Auto-drop hardware brightness when idle", "Automatické snížení HW jasu při nečinnosti"),
            T("If your monitor supports DDC/CI, lowers actual hardware brightness during idle dimming/blackout and restores it on wake.", "Pokud monitor podporuje DDC/CI, při stmívání sníží skutečný jas a po probuzení jej vrátí."),
            () => cfg.Ddc.IdleDropEnabled,
            v => { cfg.Ddc.IdleDropEnabled = v; _host.SaveAndApplyConfig(); }));
        ds.Children.Add(MakeSliderRow(
            T("Target brightness while idle / blackout", "Cílový jas během nečinnosti / blackoutu"),
            T("Requires DDC/CI support (some monitors restrict it in HDR).", "Vyžaduje podporu DDC/CI (některé monitory jej v HDR omezují)."),
            T("Hardware brightness (0–60%) used during idle dimming/blackout. Restored automatically on exit.", "Úroveň hardwarového jasu (0–60 %) během nečinnosti. Při ukončení se obnoví."),
            0, 60, 5, () => cfg.Ddc.IdleBrightness, v => $"{(int)v} %",
            v => { cfg.Ddc.IdleBrightness = (int)v; _host.SaveAndApplyConfig(); }));
        ds.Children.Add(MakeDivider());
        ds.Children.Add(MakeSliderRow(
            T("Brightness step (hotkey / tray menu)", "Krok úpravy jasu (hotkey / tray menu)"),
            T("Percentage change per hotkey press or tray menu click.", "O kolik procent se jas změní jedním stiskem zkratky nebo klikem v menu."),
            T("Step size for global Increase/Decrease brightness hotkeys (default Ctrl+Alt+Up / Ctrl+Alt+Down) and quick tray controls.", "Velikost kroku pro globální zkratky jasu a rychlé ovládání v tray menu."),
            1, 25, 1, () => cfg.Ddc.StepPercent, v => $"{(int)v} %",
            v => { cfg.Ddc.StepPercent = (int)v; _host.SaveAndApplyConfig(); }));
        ddcCard.Child = ds;
        page.Children.Add(ddcCard);
        page.Children.Add(Schedule());
        return page;
    }

    private UIElement BuildSystemPage()
    {
        var cfg = _host.Config;
        var page = PageHeader(T("Hotkeys & System", "Klávesové zkratky & Systém"),
            T("Passive Windows RegisterHotKey with zero low-level hooks — anti-cheat friendly.", "Pasivní Windows RegisterHotKey bez low-level hooků — šetrné k anti-cheatu ve hrách."));

        var hkCard = MakeCard();
        var hs = new StackPanel();
        hs.Children.Add(CardTitle(T("Global hotkeys", "Globální zkratky"),
            T("Edit any shortcut (e.g. Ctrl+Alt+B) and press Enter or click outside to re-register immediately.", "Uprav kombinaci (např. Ctrl+Alt+B) a stiskni Enter nebo klikni mimo — změna se hned zaregistruje.")));
        hs.Children.Add(_hotkeysPanel);
        hkCard.Child = hs;
        page.Children.Add(hkCard);

        var hyCard = MakeCard();
        var hys = new StackPanel();
        hys.Children.Add(CardTitle(T("Panel hygiene (Pixel Refresh)", "Hygiena panelu (Pixel Refresh)"),
            T("Tracks continuous OLED screen-on time and reminds you when it is time for a break or compensation cycle.", "Sleduje nepřetržitou dobu svícení OLED panelu a upozorní na vhodnou chvíli pro Pixel Refresh.")));
        hys.Children.Add(MakeToggleRow(
            T("Enable Pixel Refresh reminders", "Povolit připomínky Pixel Refresh"), "",
            T("Shows a subtle tray notification when the display runs continuously past the reminder limit.", "Zobrazí nevtíravé oznámení v trayi po překročení nastavené doby svícení."),
            () => cfg.Hygiene.Enabled,
            v => { cfg.Hygiene.Enabled = v; _host.SaveAndApplyConfig(); }));
        hys.Children.Add(MakeDivider());
        hys.Children.Add(MakeSliderRow(
            T("Reminder interval", "Interval připomínky"), "",
            T("Continuous runtime in minutes before reminding. 240 min (4 hours) matches most OLED panel cycles.", "Doba provozu v minutách před upozorněním (výchozí 240 min = 4 hod)."),
            30, 480, 15, () => cfg.Hygiene.ReminderMinutes, v => $"{(int)v} min",
            v => { cfg.Hygiene.ReminderMinutes = (int)v; _host.SaveAndApplyConfig(); }));
        hys.Children.Add(MakeDivider());
        hys.Children.Add(MakeSliderRow(
            T("Auto-reset after blackout longer than", "Auto-reset po blackoutu delším než"), "",
            T("Automatically resets the session timer after resting in blackout or lock screen for at least this long.", "Po delším blackoutu nebo zamknutí PC se časovač relace automaticky vynuluje."),
            1, 60, 1, () => cfg.Hygiene.AutoResetBlackoutMinutes, v => $"{(int)v} min",
            v => { cfg.Hygiene.AutoResetBlackoutMinutes = (int)v; _host.SaveAndApplyConfig(); }));
        hys.Children.Add(MakeDivider());
        hys.Children.Add(MakeSliderRow(
            T("Auto-reset after PC sleep longer than", "Auto-reset po spánku PC delším než"), "",
            T("Automatically resets the session timer when waking from sleep after at least this duration.", "Pokud bylo PC uspáno alespoň po tuto dobu, časovač se automaticky vynuluje."),
            1, 60, 1, () => cfg.Hygiene.AutoResetSleepMinutes, v => $"{(int)v} min",
            v => { cfg.Hygiene.AutoResetSleepMinutes = (int)v; _host.SaveAndApplyConfig(); }));
        hyCard.Child = hys;
        page.Children.Add(hyCard);

        var sysCard = MakeCard();
        var sysStack = new StackPanel();
        sysStack.Children.Add(MakeComboRow(
            T("Language / Jazyk", "Jazyk / Language"),
            T("Switches UI, tray menu, OSD and notifications immediately.", "Okamžitě přepne rozhraní, tray menu, OSD i oznámení."),
            T("English is the default language. Switch to Czech anytime.", "Výchozí jazyk je angličtina. Kdykoli můžeš přepnout na češtinu."),
            [("en", "English"), ("cs", "Čeština")],
            () => cfg.Language,
            v =>
            {
                cfg.Language = L.Normalize(v);
                L.Current = cfg.Language;
                _host.SaveAndApplyConfig();
                RebuildUi("system");
                Toast(T("Language switched to English", "Jazyk přepnut do češtiny"));
            }));
        sysStack.Children.Add(MakeDivider());
        sysStack.Children.Add(MakeToggleRow(
            T("Start automatically at Windows sign-in", "Spouštět automaticky při přihlášení do Windows"),
            T(@"Writes only to per-user HKCU\...\Run without administrator privileges.", @"Zapisuje pouze do uživatelského klíče HKCU\...\Run bez potřeby administrátora."),
            T("Launches OledCare.exe silently into the system tray when you sign in to Windows.", "Po přihlášení do Windows spustí OledCare.exe tiše přímo do tray oblasti."),
            () => AutostartService.IsEnabled(),
            v => { AutostartService.SetEnabled(v); Toast(v ? T("Auto-start enabled", "Auto-start zapnut") : T("Auto-start disabled", "Auto-start vypnut")); }));
        sysCard.Child = sysStack;
        page.Children.Add(sysCard);
        page.Children.Add(ToolsCard());
        return page;
    }

    private void RefreshLive()
    {
        if (_activeTab == "monitors" && DisplaySignature() != _displaySignature) RenderMonitors();
        foreach (var sync in _syncActions) sync();

        var snap = _host.GetSnapshot();
        if (snap.Paused)
        {
            _statusDot.Fill = Theme.Warn;
            _statusBadge.Background = Theme.WarnBg;
            _statusBadge.BorderBrush = Theme.WarnBorder;
            _statusText.Foreground = Theme.Warn;
            _statusText.Text = T("Protection paused", "Ochrana pozastavena");
        }
        else if (snap.Blackout)
        {
            _statusDot.Fill = Theme.Accent;
            _statusBadge.Background = Theme.AccentBg;
            _statusBadge.BorderBrush = Theme.AccentBorder;
            _statusText.Foreground = Theme.Accent;
            _statusText.Text = T("Blackout active", "Blackout aktivní");
        }
        else if (snap.Enabled)
        {
            _statusDot.Fill = Theme.Accent;
            _statusBadge.Background = Theme.AccentBg;
            _statusBadge.BorderBrush = Theme.AccentBorder;
            _statusText.Foreground = Theme.Title;
            _statusText.Text = T("Protection active", "Ochrana běží");
        }
        else
        {
            _statusDot.Fill = Theme.Muted;
            _statusBadge.Background = Theme.Card;
            _statusBadge.BorderBrush = Theme.Border;
            _statusText.Foreground = Theme.Muted;
            _statusText.Text = T("Protection off", "Ochrana vypnuta");
        }

        int sm = (int)(snap.SessionActiveS / 60);
        _sessionVal.Text = $"{sm / 60}:{sm % 60:00}";
        int lm = (int)(snap.ReminderLimitS / 60);
        _sessionSub.Text = T($"Limit {lm / 60} h {lm % 60:00} m", $"Limit {lm / 60} h {lm % 60:00} m");
        UpdateArcGeometry(snap.SessionProgress);

        _kpiTodayActive.Text = FmtShort(snap.TodayActiveS);
        _kpiTodayProtected.Text = FmtShort(snap.TodayProtectedS);
        _kpiBlackouts.Text = snap.TodayBlackouts.ToString();
        _kpiResets.Text = snap.RefreshSessions.ToString();

        _chipsPanel.Children.Clear();
        var tbLabel = snap.TaskbarMode switch
        {
            "native" => T("native", "nativní"),
            "aggressive" => T("aggressive", "agresivní"),
            _ => T("off", "vypnuto"),
        };
        foreach (var (k, v, on, tip) in new[]
        {
            (T("Icons", "Ikony"), snap.IconsHidden ? T("hidden", "skryté") : T("visible", "viditelné"), snap.IconsHidden, T("Desktop icon visibility state.", "Stav ikon na ploše.")),
            (T("Taskbar", "Lišta"), tbLabel, snap.TaskbarMode != "off", T("Active taskbar hiding mode.", "Aktivní režim hlavního panelu.")),
            ("Blackout", snap.Blackout ? T("active", "aktivní") : T("off", "ne"), snap.Blackout, T("Whether target monitors are currently blanked with #000000.", "Zda jsou monitory právě překryté čistou #000000 vrstvou.")),
            ("Focus Dimmer", snap.FocusDimEnabled ? T("on", "zapnuto") : T("off", "vypnuto"), snap.FocusDimEnabled, T("Dimming inactive windows behind the active window.", "Ztmavování neaktivních oken v pozadí.")),
            (T("Zones", "Zóny"), $"{(snap.ZonesEnabled ? T("on", "zap") : T("off", "vyp"))} ({snap.ZonesCount})", snap.ZonesEnabled && snap.ZonesCount > 0, T("Status and count of custom dim zones.", "Stav a počet vlastních ztmavovacích zón.")),
            (T("Black wallpaper", "Černá tapeta"), snap.BlackWallpaper ? T("active", "aktivní") : T("off", "vypnuto"), snap.BlackWallpaper, T("Whether pure black OLED wallpaper is enabled.", "Zda je nastavena čistě černá OLED tapeta.")),
            (T("Idle", "Nečinnost"), $"{Math.Round(snap.IdleSeconds)} s", false, T("Seconds since last mouse or keyboard input.", "Počet sekund od posledního vstupu.")),
        })
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                BorderBrush = on ? Theme.AccentBorder : Theme.Border,
                Background = on ? Theme.AccentBg : Theme.Bg,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 8, 8),
                Child = new TextBlock { Text = $"{k}: {v}", FontSize = 12, Foreground = on ? Theme.Accent : Theme.Muted },
            };
            Theme.SetTip(chip, tip);
            _chipsPanel.Children.Add(chip);
        }

        if (_activeTab == "system") RenderHotkeys();
    }

    public void RenderZones()
    {
        _zonesPanel.Children.Clear();
        var items = _host.Config.Zones.Items;
        if (items.Count == 0)
        {
            _zonesPanel.Children.Add(new TextBlock
            {
                Text = T("No dim zones yet. Use 'Pick zone on screen' or a quick preset above.", "Zatím nemáš žádné ztmavovací zóny. Použij výběr myší nebo rychlou předvolbu výše."),
                Foreground = Theme.Muted, FontSize = 12.5,
            });
            return;
        }
        foreach (var z in items.ToList())
        {
            var box = new Border
            {
                Background = Theme.Bg, BorderBrush = Theme.Border, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(13, 10, 13, 10), Margin = new Thickness(0, 0, 0, 8),
            };
            var row = new DockPanel();
            var ctrls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var pctTxt = new TextBlock
            {
                Text = $"{(int)Math.Round(z.Opacity * 100)} %", Width = 44, TextAlignment = TextAlignment.Right,
                Foreground = Theme.Accent, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 12, 0),
            };
            var sl = new Slider { Minimum = 10, Maximum = 100, Value = Math.Round(z.Opacity * 100), Width = 110 };
            Theme.SetTip(sl, T("Opacity of this dim zone (100% = solid #000000).", "Intenzita ztmavení této zóny (100 % = čistě černá #000000)."));
            sl.ValueChanged += (_, e) =>
            {
                z.Opacity = Math.Round(e.NewValue / 100.0, 2);
                pctTxt.Text = $"{(int)Math.Round(e.NewValue)} %";
                _host.SaveAndApplyConfig();
            };
            var sw = MakeStandaloneToggle(z.Enabled, v => { z.Enabled = v; _host.SaveAndApplyConfig(); },
                T("Enable or temporarily hide this dim zone.", "Zapne nebo dočasně skryje tuto ztmavovací zónu."));
            sw.Margin = new Thickness(0, 0, 10, 0);
            var del = MakeDangerButton(T("Delete", "Smazat"), () =>
            {
                _host.Config.Zones.Items.Remove(z);
                _host.SaveAndApplyConfig();
                RenderZones();
                Toast(T("Zone deleted", "Zóna smazána"));
            }, T("Permanently remove this dim zone.", "Trvale odstraní tuto ztmavovací zónu."));
            ctrls.Children.Add(sl); ctrls.Children.Add(pctTxt); ctrls.Children.Add(sw); ctrls.Children.Add(del);
            DockPanel.SetDock(ctrls, Dock.Right);
            row.Children.Add(ctrls);

            var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(new TextBlock { Text = z.Name, FontWeight = FontWeights.Medium, Foreground = Theme.Text });
            meta.Children.Add(new TextBlock { Text = $"x={z.X}, y={z.Y}  •  {z.W}×{z.H} px", FontSize = 11.5, Foreground = Theme.Muted, FontFamily = new FontFamily("Consolas") });
            row.Children.Add(meta);
            box.Child = row;
            _zonesPanel.Children.Add(box);
        }
    }

    private string _displaySignature = "";
    private string DisplaySignature() => string.Join("|", _host.GetSnapshot().Monitors.Select(m =>
        $"{m.Device}/{m.FriendlyName}/{m.W}/{m.H}/{m.DdcSupported}"));

    private void RenderMonitors()
    {
        _displaySignature = DisplaySignature();
        _monitorsPanel.Children.Clear();
        var mons = _host.GetSnapshot().Monitors;
        foreach (var m in mons)
        {
            var card = MakeCard();
            var st = new StackPanel();
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            bool isTarget = _host.Config.TargetMonitors.Contains(m.Device, StringComparer.OrdinalIgnoreCase);
            var sw = MakeStandaloneToggle(isTarget, v =>
            {
                var set = _host.Config.TargetMonitors.ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (v) set.Add(m.Device); else set.Remove(m.Device);
                _host.Config.TargetMonitors = set.ToList();
                _host.SaveAndApplyConfig();
            }, T("Enable to target this display with OLED protection. If no display is selected, all displays are protected.", "Zapni pro zařazení displeje do cílové OLED ochrany. Pokud není vybrán žádný, chrání se všechny."),
               T("Target OLED protection", "Cílit OLED ochranu"));
            DockPanel.SetDock(sw, Dock.Right);
            head.Children.Add(sw);

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = $"{m.FriendlyName}{(m.Primary ? T(" (primary)", " (hlavní)") : "")}", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Title });
            info.Children.Add(new TextBlock { Text = $"{m.W}×{m.H}{(m.RefreshHz > 0 ? $" @ {m.RefreshHz} Hz" : "")}  •  {m.Device}", FontSize = 12, Foreground = Theme.Muted });
            if (m.OledHint) info.Children.Add(new TextBlock { Foreground = Theme.Accent,
                Text = T("OLED indicated by display name", "Název monitoru uvádí OLED") });
            head.Children.Add(info);
            st.Children.Add(head);

            st.Children.Add(MakeDivider());
            if (m.DdcSupported)
            {
                st.Children.Add(MakeSliderRow(
                    T("Hardware brightness (DDC/CI)", "Hardwarový jas (DDC/CI)"), "",
                    T("Directly adjusts monitor brightness over DisplayPort/HDMI (dxva2.dll). Applied when you release the slider.", "Přímo mění jas samotného monitoru přes kabel DisplayPort/HDMI (dxva2.dll)."),
                    0, 100, 1, () => _host.GetSnapshot().Monitors.FirstOrDefault(x => x.Device == m.Device)?.Brightness ?? 50, v => $"{(int)v} %",
                    v => { if (_host.SetMonitorBrightness(m.Index, (int)v)) Toast(T($"Requested {(int)v} %", $"Požadovaný jas {(int)v} %")); },
                    commitOnDragDone: true));
            }
            else
            {
                var na = new TextBlock
                {
                    Text = T("DDC/CI is unavailable on this monitor / current mode.", "DDC/CI není na tomto monitoru / v aktuálním režimu dostupné."),
                    Foreground = Theme.Muted, FontSize = 12, Margin = new Thickness(0, 4, 0, 2),
                };
                Theme.SetTip(na, T("Some monitors, KVM switches or HDR modes restrict DDC/CI brightness commands.", "Některé monitory, KVM přepínače nebo režimy HDR blokují DDC/CI."));
                st.Children.Add(na);
            }
            card.Child = st;
            _monitorsPanel.Children.Add(card);
        }
    }

    private void RenderHotkeys()
    {
        if (_hotkeysPanel.Children.Count > 0 && _hotkeysPanel.IsKeyboardFocusWithin) return;
        _hotkeysPanel.Children.Clear();
        _flushHotkeys.Clear();
        var snap = _host.GetSnapshot();
        var map = _host.Config.Hotkeys.AsDictionary();
        foreach (var item in GetHotkeyItems())
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });

            var t = MakeLabelWithHelp(item.Label, item.Tip);
            t.VerticalAlignment = VerticalAlignment.Center;

            var tb = new TextBox
            {
                Text = map.GetValueOrDefault(item.Key, ""),
                Height = 32,
                Padding = new Thickness(10, 4, 10, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 12, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12.5,
            };
            Theme.SetTip(tb, $"{item.Tip}\n{T("Format: e.g. Ctrl+Alt+B, Alt+F12, Ctrl+Shift+O. Leave empty to disable.", "Formát: např. Ctrl+Alt+B, Alt+F12, Ctrl+Shift+O. Prázdné pole zkratku vypne.")}");
            void Commit()
            {
                var trimmed = tb.Text.Trim();
                if (_host.Config.Hotkeys.AsDictionary().GetValueOrDefault(item.Key) == trimmed) return;
                _host.Config.Hotkeys.SetByKey(item.Key, trimmed);
                _host.SaveAndApplyConfig();
                RenderHotkeys();
            }
            tb.LostFocus += (_, _) => Commit();
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); Keyboard.ClearFocus(); } };
            _flushHotkeys.Add(Commit);

            string statusTxt = T("Inactive", "Neaktivní");
            Brush statusCol = Theme.Muted;
            if (snap.HotkeyErrors.TryGetValue(item.Key, out var err)) { statusTxt = err; statusCol = Theme.Danger; }
            else if (snap.RegisteredHotkeys.ContainsKey(item.Key)) { statusTxt = T("Registered", "Registrováno"); statusCol = Theme.Accent; }
            var st = new TextBlock { Text = statusTxt, Foreground = statusCol, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };

            Grid.SetColumn(t, 0); Grid.SetColumn(tb, 1); Grid.SetColumn(st, 2);
            g.Children.Add(t); g.Children.Add(tb); g.Children.Add(st);
            _hotkeysPanel.Children.Add(g);
        }
    }

    private void UpdateArcGeometry(double progress)
    {
        double clamped = Math.Clamp(progress, 0.0, 0.9999);
        if (clamped <= 0.002) { _ringArc.Data = null; return; }
        const double cx = 54, cy = 54, r = 50;
        double startAngle = -Math.PI / 2;
        double endAngle = startAngle + clamped * 2 * Math.PI;
        var p1 = new Point(cx + r * Math.Cos(startAngle), cy + r * Math.Sin(startAngle));
        var p2 = new Point(cx + r * Math.Cos(endAngle), cy + r * Math.Sin(endAngle));
        var fig = new PathFigure { StartPoint = p1, IsClosed = false };
        fig.Segments.Add(new ArcSegment(p2, new Size(r, r), 0, clamped > 0.5, SweepDirection.Clockwise, true));
        _ringArc.Data = new PathGeometry([fig]);
    }

    private void Toast(string message)
    {
        _toast.Text = message;
        _toastWrap.Visibility = Visibility.Visible;
        _toastTimer?.Stop();
        _toastTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.1) };
        _toastTimer.Tick += (_, _) => { _toastWrap.Visibility = Visibility.Collapsed; _toastTimer.Stop(); };
        _toastTimer.Start();
    }

    private static StackPanel PageHeader(string title, string sub, FrameworkElement? right = null)
    {
        var page = new StackPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        if (right is not null) { DockPanel.SetDock(right, Dock.Right); right.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(right); }
        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = Theme.Title, Margin = new Thickness(0, 0, 0, 4) });
        left.Children.Add(new TextBlock { Text = sub, FontSize = 12.5, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap });
        head.Children.Add(left);
        page.Children.Add(head);
        return page;
    }

    private static Border MakeCard(bool noBottomMargin = false) => new()
    {
        Background = Theme.Card,
        BorderBrush = Theme.Border,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(18, 15, 18, 15),
        Margin = new Thickness(0, 0, 0, noBottomMargin ? 0 : 12),
    };

    private static UIElement MakeDivider() => new Border { Height = 1, Background = Theme.Freeze(Color.FromRgb(18, 22, 30)), Margin = new Thickness(0, 6, 0, 6) };

    private static FrameworkElement MakeLabelWithHelp(string text, string tip)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.Medium, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });
        if (!string.IsNullOrEmpty(tip))
        {
            var badge = new Border
            {
                Width = 15, Height = 15, CornerRadius = new CornerRadius(8),
                BorderBrush = Theme.BorderHi, BorderThickness = new Thickness(1),
                Background = Theme.CardAlt, Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Help,
                Child = new TextBlock
                {
                    Text = "?", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Theme.Muted,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Theme.SetTip(badge, tip);
            sp.Children.Add(badge);
        }
        return sp;
    }

    private static FrameworkElement CardTitle(string text, string tip = "")
    {
        var el = MakeLabelWithHelp(text, tip);
        if (el is StackPanel sp && sp.Children[0] is TextBlock tb)
        {
            tb.FontSize = 13.5;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Foreground = Theme.Title;
        }
        el.Margin = new Thickness(0, 0, 0, 12);
        return el;
    }

    private DockPanel CardTitleToggle(string text, string tip, Func<bool> getter, Action<bool> onChanged)
    {
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var sw = MakeSyncedToggle(getter, onChanged, null, tip);
        DockPanel.SetDock(sw, Dock.Right);
        d.Children.Add(sw);
        var title = MakeLabelWithHelp(text, tip);
        if (title is StackPanel sp && sp.Children[0] is TextBlock tb)
        {
            tb.FontSize = 13.5;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Foreground = Theme.Title;
        }
        d.Children.Add(title);
        Theme.SetTip(d, tip);
        return d;
    }

    private static Border MakeKpi(TextBlock valBlock, string label, Brush color, string tip)
    {
        valBlock.FontSize = 20; valBlock.FontWeight = FontWeights.SemiBold; valBlock.Foreground = color;
        var s = new StackPanel();
        s.Children.Add(valBlock);
        s.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = Theme.Muted, Margin = new Thickness(0, 1, 0, 0) });
        var b = new Border
        {
            Background = Theme.Bg, BorderBrush = Theme.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9), Padding = new Thickness(11, 8, 11, 8),
            Child = s,
        };
        Theme.SetTip(b, tip);
        return b;
    }

    private UIElement MakeToggleRow(string label, string hint, string tip, Func<bool> getter, Action<bool> onChanged)
    {
        var d = new DockPanel { Margin = new Thickness(0, 4, 0, 4), Background = Brushes.Transparent };
        var sw = MakeSyncedToggle(getter, onChanged, null, tip);
        sw.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(sw, Dock.Right);
        d.Children.Add(sw);
        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(MakeLabelWithHelp(label, tip));
        if (hint.Length > 0) left.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        d.Children.Add(left);
        Theme.SetTip(d, tip);
        return d;
    }

    private UIElement MakeComboRow(string label, string hint, string tip, (string Value, string Label)[] options, Func<string> getter, Action<string> onChanged)
    {
        var d = new DockPanel { Margin = new Thickness(0, 4, 0, 6), Background = Brushes.Transparent };
        var cb = new ComboBox { Width = 240, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (val, txt) in options)
            cb.Items.Add(new ComboBoxItem { Content = txt, Tag = val });
        bool syncing = false;
        void Sync()
        {
            syncing = true;
            var cur = getter();
            cb.SelectedItem = cb.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == cur) ?? cb.Items[0];
            syncing = false;
        }
        Sync();
        _syncActions.Add(Sync);
        cb.SelectionChanged += (_, _) =>
        {
            if (syncing) return;
            if (cb.SelectedItem is ComboBoxItem ci && ci.Tag is string s) onChanged(s);
        };
        Theme.SetTip(cb, tip);
        DockPanel.SetDock(cb, Dock.Right);
        d.Children.Add(cb);

        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(MakeLabelWithHelp(label, tip));
        if (hint.Length > 0) left.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        d.Children.Add(left);
        Theme.SetTip(d, tip);
        return d;
    }

    private UIElement MakeSliderRow(string label, string hint, string tip, double min, double max, double step, Func<double> getter, Func<double, string> fmt, Action<double> onChanged, bool commitOnDragDone = false)
    {
        var d = new DockPanel { Margin = new Thickness(0, 4, 0, 4), Background = Brushes.Transparent };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var initial = getter();
        var valTxt = new TextBlock { Text = fmt(initial), Width = 62, TextAlignment = TextAlignment.Right, Foreground = Theme.Accent, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        var sl = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, Value = Math.Clamp(initial, min, max), Width = 160 };
        bool syncing = false;
        _syncActions.Add(() =>
        {
            if (sl.IsMouseCaptureWithin) return;
            syncing = true;
            var cur = Math.Clamp(getter(), min, max);
            sl.Value = cur;
            valTxt.Text = fmt(cur);
            syncing = false;
        });
        sl.ValueChanged += (_, e) =>
        {
            valTxt.Text = fmt(e.NewValue);
            if (!syncing && !commitOnDragDone) onChanged(e.NewValue);
        };
        if (commitOnDragDone)
        {
            sl.PreviewMouseLeftButtonUp += (_, _) => onChanged(sl.Value);
            sl.KeyUp += (_, _) => onChanged(sl.Value);
        }
        Theme.SetTip(sl, tip);
        right.Children.Add(sl); right.Children.Add(valTxt);
        DockPanel.SetDock(right, Dock.Right);
        d.Children.Add(right);

        var left = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        left.Children.Add(MakeLabelWithHelp(label, tip));
        if (hint.Length > 0) left.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        d.Children.Add(left);
        Theme.SetTip(d, tip);
        return d;
    }

    private UIElement MakeAppsBox(string label, string tip, Func<List<string>> getter, Action<List<string>> onSave)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        sp.Children.Add(MakeLabelWithHelp(label, tip));
        var tb = new TextBox
        {
            Text = string.Join(Environment.NewLine, getter()),
            AcceptsReturn = true, Height = 68, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(9, 7, 9, 7),
            FontFamily = new FontFamily("Consolas"), FontSize = 12,
            Margin = new Thickness(0, 6, 0, 0),
        };
        Theme.SetTip(tb, tip);
        void Commit()
        {
            var list = tb.Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.ToLowerInvariant()).Distinct().ToList();
            var prev = getter();
            if (!list.SequenceEqual(prev)) onSave(list);
        }
        tb.LostFocus += (_, _) => Commit();
        _flushTextBoxes.Add(Commit);
        sp.Children.Add(tb);
        return sp;
    }

    private FrameworkElement MakeSyncedToggle(Func<bool> getter, Action<bool> onChanged, string? label, string tip)
    {
        var (el, paint) = BuildToggleVisual(getter(), () =>
        {
            bool next = !getter();
            onChanged(next);
            return next;
        }, label, tip);
        _syncActions.Add(() => paint(getter()));
        return el;
    }

    private static FrameworkElement MakeStandaloneToggle(bool initial, Action<bool> onChanged, string tip, string? label = null)
    {
        bool cur = initial;
        var (el, _) = BuildToggleVisual(initial, () =>
        {
            cur = !cur;
            onChanged(cur);
            return cur;
        }, label, tip);
        return el;
    }

    private static (FrameworkElement Element, Action<bool> Paint) BuildToggleVisual(bool initial, Func<bool> onToggle, string? label, string tip)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        if (!string.IsNullOrEmpty(label))
            sp.Children.Add(new TextBlock { Text = label, Foreground = Theme.Text, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5 });

        var track = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1) };
        var knob = new Ellipse { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        track.Child = knob;

        void Paint(bool on)
        {
            track.Background = on ? Theme.AccentBgHover : Theme.Freeze(Color.FromRgb(22, 27, 38));
            track.BorderBrush = on ? Theme.Accent : Theme.BorderHi;
            knob.Fill = on ? Theme.Accent : Theme.Freeze(Color.FromRgb(136, 148, 168));
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            knob.Margin = on ? new Thickness(0, 0, 2, 0) : new Thickness(2, 0, 0, 0);
        }
        Paint(initial);
        sp.MouseLeftButtonUp += (_, _) => Paint(onToggle());
        if (!string.IsNullOrEmpty(tip)) Theme.SetTip(sp, tip);
        sp.Children.Add(track);
        return (sp, Paint);
    }

    private static Button MakeNeutralButton(string text, Action onClick, string tip) =>
        MakeButton(text, Theme.Text, Theme.Surface2, Theme.Border, Theme.SurfaceHover, Theme.BorderHi, Theme.SurfacePress, onClick, tip);

    private static Button MakeAccentButton(string text, Action onClick, string tip) =>
        MakeButton(text, Theme.Accent, Theme.AccentBg, Theme.AccentBorder, Theme.AccentBgHover, Theme.Accent, Theme.AccentBg, onClick, tip);

    private static Button MakeDangerButton(string text, Action onClick, string tip) =>
        MakeButton(text, Theme.Danger, Theme.DangerBg, Theme.DangerBorder, Theme.DangerBgHover, Theme.Danger, Theme.DangerBg, onClick, tip);

    private static Button MakeButton(string text, Brush fg, Brush bg, Brush border, Brush hoverBg, Brush hoverBorder, Brush pressBg, Action onClick, string tip)
    {
        var b = new Button
        {
            Content = text,
            Foreground = fg, Background = bg, BorderBrush = border, BorderThickness = new Thickness(1),
            Padding = new Thickness(13, 8, 13, 8),
            Cursor = Cursors.Hand,
            FontWeight = FontWeights.Medium,
            FontSize = 12.5,
            Style = Theme.BuildButtonStyle(hoverBg, hoverBorder, pressBg),
        };
        if (!string.IsNullOrEmpty(tip)) Theme.SetTip(b, tip);
        b.Click += (_, _) => onClick();
        return b;
    }

    private static Button MarginBtn(Button b) { b.Margin = new Thickness(0, 0, 8, 8); return b; }

    private static string FmtShort(double sec)
    {
        int s = Math.Max(0, (int)sec);
        int h = s / 3600, m = (s % 3600) / 60;
        return h > 0 ? $"{h}h {m}m" : $"{m}m";
    }
}
