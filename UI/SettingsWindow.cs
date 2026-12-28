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

public sealed class SettingsWindow : Window
{
    private static readonly (string Id, string Label, string IconPath, string Tip)[] NavItems =
    [
        ("overview", "Přehled", "M3 10 L10 3 L17 10 V17 H12 V12 H8 V17 H3 Z", "Přehled stavu ochrany, časovač Pixel Refresh, statistiky a rychlé akce."),
        ("desktop", "Ikony & Lišta", "M2 4 H18 V14 H2 Z M6 17 H14 M10 14 V17", "Nastavení automatického skrývání ikon na ploše, hlavního panelu a černé tapety."),
        ("dimming", "Stmívání & Focus", "M12 3 A7 7 0 1 0 17 14.5 A5.5 5.5 0 1 1 12 3 Z", "Postupné stmívání při nečinnosti, blackout s posuvnými hodinami a Focus Dimmer."),
        ("zones", "Zóny", "M3 3 H10 V10 H3 Z M12 10 H17 V17 H12 Z M3 13 H9 V17 H3 Z", "Vlastní průsvitné ztmavovací obdélníky přes statické lišty, panely a HUDy."),
        ("monitors", "Monitory & Jas", "M2 3 H18 V13 H2 Z M7 17 H13 M10 13 V17", "Výběr cílových OLED monitorů a hardwarové řízení jasu přes DDC/CI."),
        ("system", "Zkratky & Systém", "M4 6 H16 M4 10 H16 M4 14 H10", "Globální klávesové zkratky, interval Pixel Refresh a automatické spuštění s Windows."),
    ];

    private static readonly (string Key, string Label, string Tip)[] HotkeyItems =
    [
        ("blackout", "Blackout OLED / Probuzení", "Okamžitě zčerní cílový OLED monitor čistou #000000 vrstvou bez uspání PC. Pohyb myší nebo klávesa obraz probudí."),
        ("toggle_icons", "Skrýt / zobrazit ikony", "Ručně přepne viditelnost ikon na ploše bez změny jejich rozložení."),
        ("cycle_taskbar", "Přepnout režim lišty", "Postupně přepíná režim hlavního panelu: Vypnuto → Nativní auto-hide → Agresivní skrytí."),
        ("toggle_focus_dim", "Focus Dimmer", "Zapne nebo vypne ztmavení pozadí a neaktivních oken za právě aktivním oknem."),
        ("toggle_zones", "Ztmavovací zóny", "Rychle zobrazí nebo skryje všechny nastavené ztmavovací zóny."),
        ("brightness_up", "Zvýšit jas monitoru", "Zvýší hardwarový jas cílového monitoru přes DDC/CI o nastavený krok (výchozí Ctrl+Alt+Up)."),
        ("brightness_down", "Snížit jas monitoru", "Sníží hardwarový jas cílového monitoru přes DDC/CI o nastavený krok (výchozí Ctrl+Alt+Down)."),
        ("open_settings", "Otevřít nastavení", "Otevře nebo přenese do popředí toto okno nastavení."),
        ("panic_restore", "Nouzové obnovení vše", "Okamžitě vypne všechny vrstvy a vrátí taskbar, ikony, tapetu i jas do výchozího stavu."),
    ];

    private readonly ISettingsBackend _host;
    private readonly Action _openPicker;
    private readonly Action _exitApp;
    private readonly Dictionary<string, Button> _navButtons = new();
    private readonly Dictionary<string, Border> _navBars = new();
    private readonly Dictionary<string, UIElement> _pages = new();
    private readonly List<Action> _syncActions = new();
    private readonly List<Action> _flushTextBoxes = new();
    private readonly List<Action> _flushHotkeys = new();

    private readonly Border _statusBadge = new();
    private readonly TextBlock _statusText = new();
    private readonly Ellipse _statusDot = new();
    private readonly TextBlock _sessionVal = new();
    private readonly TextBlock _sessionSub = new();
    private readonly Shapes.Path _ringArc = new();
    private readonly TextBlock _kpiTodayActive = new();
    private readonly TextBlock _kpiTodayProtected = new();
    private readonly TextBlock _kpiBlackouts = new();
    private readonly TextBlock _kpiResets = new();
    private readonly WrapPanel _chipsPanel = new();
    private readonly StackPanel _zonesPanel = new();
    private readonly StackPanel _monitorsPanel = new();
    private readonly StackPanel _hotkeysPanel = new();
    private readonly Border _toastWrap = new();
    private readonly TextBlock _toast = new();
    private System.Windows.Threading.DispatcherTimer? _toastTimer;
    private string _activeTab = "overview";

    public SettingsWindow(ISettingsBackend host, Action openPicker, Action exitApp)
    {
        _host = host;
        _openPicker = openPicker;
        _exitApp = exitApp;

        Title = "OLED Care — Nastavení";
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

        var icon = Theme.LoadEmbeddedIcon();
        if (icon is not null) Icon = icon;

        Theme.ApplyTo(this);

        SourceInitialized += (_, _) => Win32.EnableDarkTitleBar(new WindowInteropHelper(this).Handle);
        Content = BuildLayout(icon);
        ShowTab("overview");
        RefreshLive();

        _host.StateChanged += OnHostStateChanged;
        Closing += (_, _) => FlushPendingEdits();
        Closed += (_, _) => _host.StateChanged -= OnHostStateChanged;
    }

    public SettingsWindow(DaemonHost host, Action openPicker, Action exitApp) : this(new InProcessSettingsBackend(host), openPicker, exitApp) { }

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
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(234) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Sidebar
        var side = new Border
        {
            Background = Theme.Sidebar,
            BorderBrush = Theme.Border,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(14, 18, 14, 16),
        };
        var sideDock = new DockPanel();

        // Brand block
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
        brandTxt.Children.Add(new TextBlock { Text = "v1.0 • Native .NET 8", FontSize = 11, Foreground = Theme.Muted });
        brand.Children.Add(brandTxt);
        DockPanel.SetDock(brand, Dock.Top);
        sideDock.Children.Add(brand);

        // Footer (FIXED rounded badge — no stretched oval!)
        var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        var sep = new Border { Height = 1, Background = Theme.Border, Margin = new Thickness(0, 0, 0, 12) };
        footer.Children.Add(sep);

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
        Theme.SetTip(_statusBadge, "Aktuální stav ochranné služby OLED Care na pozadí. Zelená = aktivní, žlutá = pozastaveno, šedá = vypnuto.");
        footer.Children.Add(_statusBadge);

        var exitBtn = MakeButton("Ukončit a obnovit vše", Theme.Danger, Theme.DangerBg, Theme.DangerBorder,
            Theme.DangerBgHover, Theme.Danger, Theme.DangerBg, _exitApp,
            "Bezpečně ukončí službu OLED Care a okamžitě vrátí hlavní panel, ikony na ploše, původní tapetu i hardwarový jas do výchozího stavu.");
        exitBtn.HorizontalContentAlignment = HorizontalAlignment.Center;
        footer.Children.Add(exitBtn);

        DockPanel.SetDock(footer, Dock.Bottom);
        sideDock.Children.Add(footer);

        // Navigation items with crisp vector icons
        var nav = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
        foreach (var item in NavItems)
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

        // Content area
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
        var hostPanel = new StackPanel
        {
            MaxWidth = 840,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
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
            v => { _host.Config.Enabled = v; _host.SaveAndApplyConfig(); Toast(v ? "Hlavní ochrana zapnuta" : "Hlavní ochrana vypnuta"); },
            "Hlavní ochrana",
            "Globální vypínač celé OLED Care ochrany. Po vypnutí se skryté ikony, taskbar, černá tapeta i všechny vrstvy dočasně vrátí do běžného stavu.");

        var page = PageHeader(
            "Přehled ochrany",
            "Okamžité ovládání, hygiena panelu a denní statistiky. Najeď myší na libovolný přepínač nebo možnost pro podrobnou nápovědu.",
            master);

        // Hero + KPI symmetric row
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
        center.Children.Add(new TextBlock { Text = "aktivní relace", FontSize = 10.5, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center });
        ringGrid.Children.Add(center);
        Theme.SetTip(ringGrid, "Nepřetržitá doba svícení OLED panelu od posledního resetu / Pixel Refresh. Při blackoutu nebo zamknutém PC se časovač pozastaví.");
        Grid.SetColumn(ringGrid, 0);
        heroRow.Children.Add(ringGrid);

        var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        meta.Children.Add(new TextBlock { Text = "Cyklus Pixel Refresh", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Theme.Title, Margin = new Thickness(0, 0, 0, 4) });
        _sessionSub.Foreground = Theme.Muted; _sessionSub.FontSize = 12; _sessionSub.Margin = new Thickness(0, 0, 0, 12);
        meta.Children.Add(_sessionSub);
        var resetBtn = MakeNeutralButton("Vynulovat časovač", () => { _host.ExecuteAction(TrayAction.ResetSession); Toast("Časovač Pixel Refresh vynulován"); },
            "Ručně vynuluje časovač aktivní relace — například po dokončení Pixel Refresh přímo v menu monitoru.");
        resetBtn.HorizontalAlignment = HorizontalAlignment.Left;
        meta.Children.Add(resetBtn);
        Grid.SetColumn(meta, 1);
        heroRow.Children.Add(meta);
        hero.Child = heroRow;
        Grid.SetColumn(hero, 0);
        topGrid.Children.Add(hero);

        var kpiCard = MakeCard(noBottomMargin: true);
        var kpiStack = new StackPanel();
        kpiStack.Children.Add(CardTitle("Statistiky ochrany", "Přehled souhrnného používání a času, kdy byl panel ztmavený nebo zcela vypnutý."));
        var kg = new Grid();
        kg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        kg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        kg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        kg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        kg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        kg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        void PutKpi(UIElement el, int r, int c) { Grid.SetRow(el, r); Grid.SetColumn(el, c); kg.Children.Add(el); }
        PutKpi(MakeKpi(_kpiTodayActive, "Dnes aktivní", Theme.Title, "Celková dnešní doba, kdy byl displej aktivně zapnutý a neuzamčený."), 0, 0);
        PutKpi(MakeKpi(_kpiTodayProtected, "Dnes chráněno", Theme.Accent, "Doba v blackoutu, ztmavení nebo při zamčené pracovní stanici."), 0, 2);
        PutKpi(MakeKpi(_kpiBlackouts, "Blackouty dnes", Theme.Title, "Kolikrát se dnes aktivovalo plné zčernění OLED panelu."), 2, 0);
        PutKpi(MakeKpi(_kpiResets, "Resetů cyklu", Theme.Title, "Celkový počet vynulování cyklu Pixel Refresh (ručně i automaticky po pauze/spánku)."), 2, 2);
        kpiStack.Children.Add(kg);
        kpiCard.Child = kpiStack;
        Grid.SetColumn(kpiCard, 2);
        topGrid.Children.Add(kpiCard);
        page.Children.Add(topGrid);

        // Quick actions
        var actCard = MakeCard();
        var actStack = new StackPanel();
        actStack.Children.Add(CardTitle("Rychlé akce", "Okamžité přepínače hlavních ochranných funkcí — dostupné i přes globální klávesové zkratky a menu v trayi."));
        var acts = new WrapPanel();
        acts.Children.Add(MarginBtn(MakeAccentButton("Blackout OLED nyní", () => _host.ExecuteAction(TrayAction.ToggleBlackout),
            "Okamžitě překryje cílové OLED monitory čistě černou #000000 vrstvou bez uspání PC (Ctrl+Alt+B). Pohyb myší nebo klávesa obraz probudí.")));
        acts.Children.Add(MarginBtn(MakeNeutralButton("Přepnout ikony", () => { _host.ExecuteAction(TrayAction.ToggleIcons); Toast("Ikony přepnuty"); },
            "Okamžitě skryje nebo znovu zobrazí ikony na ploše (Ctrl+Alt+I). Rozložení ikon zůstává vždy zachováno.")));
        acts.Children.Add(MarginBtn(MakeNeutralButton("Vybrat zónu myší", () => _openPicker(),
            "Spustí průhledný výběrový režim přes obrazovku — tažením myší označíš statickou lištu, panel nebo HUD, který se má trvale ztmavovat.")));
        acts.Children.Add(MarginBtn(MakeNeutralButton("Pozastavit 15 min", () => { _host.ExecuteAction(TrayAction.Pause15m); Toast("Ochrana pozastavena na 15 min"); },
            "Dočasně pozastaví veškeré skrývání a stmívání na 15 minut. Po uplynutí se ochrana automaticky obnoví.")));
        acts.Children.Add(MarginBtn(MakeNeutralButton("Pozastavit 1 hod", () => { _host.ExecuteAction(TrayAction.Pause60m); Toast("Ochrana pozastavena na 1 hod"); },
            "Dočasně pozastaví ochranu na 60 minut (vhodné např. při prezentaci nebo práci s grafikou).")));
        acts.Children.Add(MarginBtn(MakeNeutralButton("Pokračovat", () => { _host.ExecuteAction(TrayAction.Resume); Toast("Ochrana obnovena"); },
            "Zruší probíhající pozastavení a okamžitě znovu aktivuje nastavenou ochranu.")));
        acts.Children.Add(MarginBtn(MakeDangerButton("Obnovit vše (Panic)", () => { _host.PanicRestore(); Toast("Vše obnoveno do výchozího stavu"); },
            "Nouzová obnova (Ctrl+Alt+Shift+R): vypne všechny ochrany a vrátí taskbar, ikony, původní tapetu i DDC/CI jas.")));
        actStack.Children.Add(acts);
        actCard.Child = actStack;
        page.Children.Add(actCard);

        // Status chips
        var stCard = MakeCard();
        var stStack = new StackPanel();
        stStack.Children.Add(CardTitle("Aktuální stav modulů", "Živý přehled zapnutých funkcí a naměřené doby nečinnosti."));
        stStack.Children.Add(_chipsPanel);
        stCard.Child = stStack;
        page.Children.Add(stCard);
        return page;
    }

    private UIElement BuildDesktopPage()
    {
        var cfg = _host.Config;
        var page = PageHeader("Ikony na ploše & Hlavní panel", "Bezpečné skrývání statických prvků Windows bez rozhození rozložení ikon.");

        var ic = MakeCard();
        var is_ = new StackPanel();
        is_.Children.Add(CardTitle("Ikony na ploše", "Ovládá viditelnost ikon přes Win32 SysListView32 — pravý klik na plochu zůstává funkční."));
        is_.Children.Add(MakeComboRow(
            "Režim skrývání ikon",
            "Rozhoduje, kdy mají ikony na ploše automaticky zmizet.",
            "Vypnuto = ponechá ikony beze změny.\nSkrýt při nečinnosti = ikony zmizí po nastavené době a vrátí se při pohybu myší.\nVždy skryté = ikony jsou schované neustále (dají se kdykoli přepnout zkratkou Ctrl+Alt+I).",
            [("off", "Vypnuto (nezměněno)"), ("idle", "Skrýt při nečinnosti"), ("always", "Vždy skryté")],
            () => cfg.DesktopIcons.Mode,
            v => { cfg.DesktopIcons.Mode = v; if (v == "off") cfg.DesktopIcons.HiddenManual = false; _host.SaveAndApplyConfig(); Toast("Režim ikon uložen"); }));
        is_.Children.Add(MakeDivider());
        is_.Children.Add(MakeSliderRow(
            "Čas nečinnosti pro skrytí ikon", "",
            "Po kolika sekundách bez vstupu myši/klávesnice se ikony v režimu „Při nečinnosti“ automaticky skryjí.",
            5, 600, 5, () => cfg.DesktopIcons.IdleSeconds, v => $"{(int)v} s",
            v => { cfg.DesktopIcons.IdleSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ic.Child = is_;
        page.Children.Add(ic);

        var tb = MakeCard();
        var ts = new StackPanel();
        ts.Children.Add(CardTitle("Hlavní panel (Taskbar)", "Odstraní jasný spodní pruh i 2px prosvítající linku Windows auto-hide lišty."));
        ts.Children.Add(MakeComboRow(
            "Režim hlavního panelu",
            "Agresivní režim úplně skryje okno lišty, takže neprosvítá ani tenká linka.",
            "Vypnuto = výchozí chování Windows.\nNativní auto-hide = zapne standardní skrývání Windows (na některých OLED monitorech zůstává 1–2 px linka).\nAgresivní skrytí = skryje celé okno lišty bez linky a při najetí myší na okraj nebo otevření Startu ji zase vysune.",
            [("off", "Vypnuto (výchozí Windows)"), ("native", "Nativní auto-hide"), ("aggressive", "Agresivní skrytí (bez linky)")],
            () => cfg.Taskbar.Mode,
            v => { cfg.Taskbar.Mode = v; _host.SaveAndApplyConfig(); Toast("Režim lišty uložen"); }));
        ts.Children.Add(MakeDivider());
        ts.Children.Add(MakeSliderRow(
            "Zpoždění zobrazení u okraje", "Zabraňuje náhodnému vysunutí lišty při rychlém přejezdu myší.",
            "Jak dlouho (v milisekundách) musí kurzor zůstat na okraji obrazovky, než se skrytý hlavní panel znovu zobrazí.",
            0, 800, 20, () => cfg.Taskbar.RevealDelayMs, v => $"{(int)v} ms",
            v => { cfg.Taskbar.RevealDelayMs = (int)v; _host.SaveAndApplyConfig(); }));
        ts.Children.Add(MakeDivider());
        ts.Children.Add(MakeSliderRow(
            "Zpoždění opětovného skrytí", "",
            "Jak dlouho zůstane hlavní panel zobrazený poté, co kurzor opustí oblast lišty. Vyšší hodnota zabrání problikávání.",
            150, 2000, 50, () => cfg.Taskbar.HideDelayMs, v => $"{(int)v} ms",
            v => { cfg.Taskbar.HideDelayMs = (int)v; _host.SaveAndApplyConfig(); }));
        ts.Children.Add(MakeDivider());
        ts.Children.Add(MakeSliderRow(
            "Citlivost okraje obrazovky", "",
            "Tloušťka aktivní zóny u okraje monitoru v pixelech, která spustí vysunutí skrytého panelu (doporučeno 2–3 px).",
            1, 10, 1, () => cfg.Taskbar.EdgeTriggerPx, v => $"{(int)v} px",
            v => { cfg.Taskbar.EdgeTriggerPx = (int)v; _host.SaveAndApplyConfig(); }));
        tb.Child = ts;
        page.Children.Add(tb);

        var wp = MakeCard();
        wp.Child = MakeToggleRow(
            "Čistě černá OLED tapeta (#000000)",
            "Původní tapeta je zálohována a při vypnutí nebo ukončení se automaticky obnoví.",
            "Nastaví plochu na skutečnou černou (#000000), takže pixely na pozadí zůstávají zcela vypnuté. Cesta k původní tapetě se uloží do recovery_state.json.",
            () => cfg.Wallpaper.BlackEnabled,
            v => { cfg.Wallpaper.BlackEnabled = v; _host.SaveAndApplyConfig(); Toast(v ? "Černá tapeta zapnuta" : "Původní tapeta obnovena"); });
        page.Children.Add(wp);
        return page;
    }

    private UIElement BuildDimmingPage()
    {
        var cfg = _host.Config;
        var page = PageHeader("Stmívání, Blackout & Focus Dimmer", "Nativní GDI černé vrstvy (#000000) — bezpečné pro HDR a plně průchozí pro klikání.");

        var idc = MakeCard();
        var ids = new StackPanel();
        ids.Children.Add(CardTitleToggle(
            "Postupné stmívání & Blackout",
            "Automaticky ztmaví a po delší nečinnosti zcela zčerní vybrané OLED monitory.",
            () => cfg.IdleDim.Enabled,
            v => { cfg.IdleDim.Enabled = v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeSliderRow(
            "Jemné ztmavení po", "Hodnota 0 tento mezikrok vypne.",
            "Po kolika sekundách nečinnosti se aktivuje přechodové ztmavení obrazovky (např. před plným blackoutem).",
            0, 1800, 15, () => cfg.IdleDim.DimAfterSeconds, v => $"{(int)v} s",
            v => { cfg.IdleDim.DimAfterSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            "Intenzita ztmavení", "",
            "Průhlednost černé vrstvy během jemného ztmavení. Vyšší procento = tmavší obraz.",
            15, 95, 1, () => cfg.IdleDim.DimOpacity * 100, v => $"{(int)v} %",
            v => { cfg.IdleDim.DimOpacity = Math.Round(v / 100.0, 2); _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            "Plný Blackout po", "Hodnota 0 vypne automatický blackout.",
            "Po kolika sekundách nečinnosti se celý cílový monitor překryje 100% černou (#000000) a pixely se vypnou.",
            0, 3600, 30, () => cfg.IdleDim.BlackoutAfterSeconds, v => $"{(int)v} s",
            v => { cfg.IdleDim.BlackoutAfterSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeToggleRow(
            "Posuvné tmavé hodiny při Blackoutu",
            "Jemně šedé hodiny se pravidelně posouvají po dráze Lissajous.",
            "Zobrazí minimalistické, velmi tlumené hodiny během blackoutu. Díky pravidelnému posunu nezůstávají na stejných pixelech.",
            () => cfg.IdleDim.ShowClockOnBlackout,
            v => { cfg.IdleDim.ShowClockOnBlackout = v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            "Jas hodin (úroveň šedé)", "",
            "Jas textu hodin v rozsahu 10–80 (z 255). Nižší hodnota je šetrnější k OLED panelu ve tmě.",
            10, 80, 2, () => cfg.IdleDim.ClockColorLevel, v => $"{(int)v}",
            v => { cfg.IdleDim.ClockColorLevel = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            "Interval posunu hodin", "",
            "Jak často se hodiny při blackoutu přesunou na novou pozici obrazovky.",
            10, 120, 5, () => cfg.IdleDim.ClockShiftSeconds, v => $"{(int)v} s",
            v => { cfg.IdleDim.ClockShiftSeconds = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeSliderRow(
            "Práh probuzení myší", "Ignoruje drobné zachvění senzoru během blackoutu.",
            "Minimální vzdálenost v pixelech, o kterou se musí myš pohnout, aby se obraz z blackoutu probudil. Kliknutí nebo klávesa probudí vždy.",
            1, 40, 1, () => cfg.IdleDim.WakeDeadzonePx, v => $"{(int)v} px",
            v => { cfg.IdleDim.WakeDeadzonePx = (int)v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeDivider());
        ids.Children.Add(MakeToggleRow(
            "Nestmívat při fullscreen videu / hře", "",
            "Zabraňuje ztmavení a blackoutu v případě, že některá aplikace běží přes celou obrazovku (např. film nebo hra).",
            () => cfg.IdleDim.IgnoreFullscreen,
            v => { cfg.IdleDim.IgnoreFullscreen = v; _host.SaveAndApplyConfig(); }));
        ids.Children.Add(MakeAppsBox(
            "Vyjmuté aplikace pro idle stmívání (1 .exe na řádek)",
            "Pokud je některá z uvedených aplikací aktivní v popředí, automatické stmívání a blackout se nespustí (např. mpv.exe, vlc.exe).",
            () => cfg.IdleDim.ExcludedApps,
            list => { cfg.IdleDim.ExcludedApps = list; _host.SaveAndApplyConfig(); Toast("Výjimky uloženy"); }));
        idc.Child = ids;
        page.Children.Add(idc);

        var fdc = MakeCard();
        var fds = new StackPanel();
        fds.Children.Add(CardTitleToggle(
            "Focus Dimmer (ztmaví pozadí za aktivním oknem)",
            "Vloží click-through černou vrstvu těsně za aktivní okno, takže neaktivní světlá okna a plocha zbytečně nesvítí.",
            () => cfg.FocusDim.Enabled,
            v => { cfg.FocusDim.Enabled = v; _host.SaveAndApplyConfig(); }));
        fds.Children.Add(MakeSliderRow(
            "Síla ztmavení pozadí", "",
            "Určuje, jak moc se má ztmavit vše za právě aktivním oknem. Vyšší hodnota znamená vyšší kontrast a úsporu OLED panelu.",
            10, 90, 2, () => cfg.FocusDim.Opacity * 100, v => $"{(int)v} %",
            v => { cfg.FocusDim.Opacity = Math.Round(v / 100.0, 2); _host.SaveAndApplyConfig(); }));
        fds.Children.Add(MakeDivider());
        fds.Children.Add(MakeToggleRow(
            "Vypnout Focus Dimmer ve fullscreenu", "",
            "Při hraní her nebo sledování filmů přes celou obrazovku dočasně vypne ztmavovací vrstvu za oknem.",
            () => cfg.FocusDim.DisableInFullscreen,
            v => { cfg.FocusDim.DisableInFullscreen = v; _host.SaveAndApplyConfig(); }));
        fds.Children.Add(MakeAppsBox(
            "Vyjmuté aplikace pro Focus Dimmer",
            "Aplikace, při jejichž aktivaci se Focus Dimmer nemá zapínat (typicky systémové součásti Windows).",
            () => cfg.FocusDim.ExcludedApps,
            list => { cfg.FocusDim.ExcludedApps = list; _host.SaveAndApplyConfig(); Toast("Výjimky uloženy"); }));
        fdc.Child = fds;
        page.Children.Add(fdc);
        return page;
    }

    private UIElement BuildZonesPage()
    {
        var cfg = _host.Config;
        var znMaster = MakeSyncedToggle(
            () => cfg.Zones.Enabled,
            v => { cfg.Zones.Enabled = v; _host.SaveAndApplyConfig(); },
            "Zóny aktivní",
            "Hlavní přepínač pro zobrazení nebo skrytí všech vlastních ztmavovacích zón (zkratka Ctrl+Alt+Z).");

        var page = PageHeader("Vlastní ztmavovací zóny", "Click-through vrstvy přes statické lišty prohlížeče, postranní panely, widgety nebo herní HUDy.", znMaster);

        var top = MakeCard();
        var ts = new StackPanel();
        ts.Children.Add(MakeToggleRow(
            "Skrýt zóny při fullscreen aplikaci / hře", "",
            "Automaticky vypne všechny vlastní ztmavovací zóny, když spustíš hru nebo video na celou obrazovku.",
            () => cfg.Zones.HideInFullscreen,
            v => { cfg.Zones.HideInFullscreen = v; _host.SaveAndApplyConfig(); }));
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(MarginBtn(MakeAccentButton("Vybrat zónu myší", () => _openPicker(),
            "Dočasně skryje toto okno a dovolí ti natáhnout myší přesný obdélník kdekoli na obrazovce (Esc nebo pravý klik zruší).")));
        foreach (var (key, label, tip) in new[]
        {
            ("browser_top", "+ Horní lišta", "Přidá vodorovnou zónu přes horní panel prohlížeče (záložky, adresní řádek)."),
            ("left_sidebar", "+ Levý panel", "Přidá svislou zónu podél levého okraje (např. Discord servery nebo lišta editoru)."),
            ("right_sidebar", "+ Pravý panel", "Přidá svislou zónu podél pravého okraje monitoru."),
            ("bottom_strip", "+ Spodní pruh", "Přidá tenkou spodní zónu (např. stavový řádek aplikace)."),
        })
        {
            row.Children.Add(MarginBtn(MakeNeutralButton(label, () =>
            {
                var mons = _host.GetSnapshot().Monitors;
                if (mons.Count == 0) return;
                var target = mons.FirstOrDefault(m => cfg.TargetMonitors.Contains(m.Device)) ?? mons[0];
                _host.AddZone(AppConfig.CreatePreset(key, target));
                RenderZones();
                Toast("Předvolba zóny přidána");
            }, tip)));
        }
        ts.Children.Add(row);
        top.Child = ts;
        page.Children.Add(top);

        var listCard = MakeCard();
        var ls = new StackPanel();
        ls.Children.Add(CardTitle("Aktivní zóny", "Každou zónu můžeš zvlášť ztmavit, dočasně vypnout nebo odstranit. Vrstvy vždy propouštějí klikání."));
        ls.Children.Add(_zonesPanel);
        listCard.Child = ls;
        page.Children.Add(listCard);
        return page;
    }

    private UIElement BuildMonitorsPage()
    {
        var cfg = _host.Config;
        var page = PageHeader("Monitory & hardwarový jas (DDC/CI)", "Vyber cílové OLED monitory. Pokud není vybrán žádný, ochrana působí na všechny připojené displeje.");
        page.Children.Add(_monitorsPanel);

        var ddcCard = MakeCard();
        var ds = new StackPanel();
        ds.Children.Add(CardTitleToggle(
            "Automatické snížení HW jasu při nečinnosti",
            "Pokud monitor podporuje DDC/CI, při stmívání nebo blackoutu sníží i skutečný hardwarový jas podsvícení / OLED panelu a po probuzení jej vrátí.",
            () => cfg.Ddc.IdleDropEnabled,
            v => { cfg.Ddc.IdleDropEnabled = v; _host.SaveAndApplyConfig(); }));
        ds.Children.Add(MakeSliderRow(
            "Cílový jas během nečinnosti / blackoutu",
            "Vyžaduje podporu DDC/CI (některé monitory jej v HDR omezují).",
            "Úroveň hardwarového jasu (0–60 %), na kterou monitor přejde během nečinnosti. Po ukončení aplikace se obnoví původní hodnota.",
            0, 60, 5, () => cfg.Ddc.IdleBrightness, v => $"{(int)v} %",
            v => { cfg.Ddc.IdleBrightness = (int)v; _host.SaveAndApplyConfig(); }));
        ds.Children.Add(MakeDivider());
        ds.Children.Add(MakeSliderRow(
            "Krok úpravy jasu (hotkey / tray menu)",
            "O kolik procent se jas změní jedním stiskem zkratky nebo kliknutím v menu.",
            "Určuje velikost kroku pro globální zkratky Zvýšit/Snížit jas (výchozí Ctrl+Alt+Up / Ctrl+Alt+Down) a rychlé volby v menu u ikony v trayi.",
            1, 25, 1, () => cfg.Ddc.StepPercent, v => $"{(int)v} %",
            v => { cfg.Ddc.StepPercent = (int)v; _host.SaveAndApplyConfig(); }));
        ddcCard.Child = ds;
        page.Children.Add(ddcCard);
        return page;
    }

    private UIElement BuildSystemPage()
    {
        var cfg = _host.Config;
        var page = PageHeader("Klávesové zkratky & Systém", "Pasivní Windows RegisterHotKey bez low-level hooků — šetrné k anti-cheatu ve hrách.");

        var hkCard = MakeCard();
        var hs = new StackPanel();
        hs.Children.Add(CardTitle("Globální zkratky", "Klikni do pole, uprav kombinaci (např. Ctrl+Alt+B) a klikni mimo — změna se hned zaregistruje."));
        hs.Children.Add(_hotkeysPanel);
        hkCard.Child = hs;
        page.Children.Add(hkCard);

        var hyCard = MakeCard();
        var hys = new StackPanel();
        hys.Children.Add(CardTitle("Hygiena panelu (Pixel Refresh)", "Sleduje nepřetržitou dobu svícení OLED panelu a upozorní na vhodnou chvíli pro pauzu nebo kompenzační cyklus."));
        hys.Children.Add(MakeToggleRow(
            "Povolit připomínky Pixel Refresh", "",
            "Zobrazí nevtíravé oznámení v oblasti traye, když displej svítí nepřetržitě déle než nastavený limit.",
            () => cfg.Hygiene.Enabled,
            v => { cfg.Hygiene.Enabled = v; _host.SaveAndApplyConfig(); }));
        hys.Children.Add(MakeDivider());
        hys.Children.Add(MakeSliderRow(
            "Interval připomínky", "",
            "Doba nepřetržitého provozu v minutách před upozorněním. Pro většinu OLED monitorů (včetně Alienware QD-OLED) se doporučuje 240 min (4 hod).",
            30, 480, 15, () => cfg.Hygiene.ReminderMinutes, v => $"{(int)v} min",
            v => { cfg.Hygiene.ReminderMinutes = (int)v; _host.SaveAndApplyConfig(); }));
        hys.Children.Add(MakeDivider());
        hys.Children.Add(MakeSliderRow(
            "Auto-reset po blackoutu delším než", "",
            "Pokud je monitor v blackoutu nebo uzamčeném stavu alespoň po tuto dobu, časovač relace se automaticky vynuluje.",
            1, 60, 1, () => cfg.Hygiene.AutoResetBlackoutMinutes, v => $"{(int)v} min",
            v => { cfg.Hygiene.AutoResetBlackoutMinutes = (int)v; _host.SaveAndApplyConfig(); }));
        hys.Children.Add(MakeDivider());
        hys.Children.Add(MakeSliderRow(
            "Auto-reset po spánku PC delším než", "",
            "Pokud bylo PC uspáno alespoň po tuto dobu (typicky stačí na automatický Pixel Refresh v monitoru), časovač se vynuluje.",
            1, 60, 1, () => cfg.Hygiene.AutoResetSleepMinutes, v => $"{(int)v} min",
            v => { cfg.Hygiene.AutoResetSleepMinutes = (int)v; _host.SaveAndApplyConfig(); }));
        hyCard.Child = hys;
        page.Children.Add(hyCard);

        var sysCard = MakeCard();
        sysCard.Child = MakeToggleRow(
            "Spouštět automaticky při přihlášení do Windows",
            @"Zapisuje pouze do uživatelského klíče HKCU\...\Run bez potřeby administrátora.",
            "Po přihlášení do Windows spustí OledCare.exe tiše přímo do systémové lišty (tray oblasti).",
            () => AutostartService.IsEnabled(),
            v => { AutostartService.SetEnabled(v); Toast(v ? "Auto-start zapnut" : "Auto-start vypnut"); });
        page.Children.Add(sysCard);
        return page;
    }

    private void RefreshLive()
    {
        foreach (var sync in _syncActions) sync();

        var snap = _host.GetSnapshot();
        if (snap.Paused)
        {
            _statusDot.Fill = Theme.Warn;
            _statusBadge.Background = Theme.WarnBg;
            _statusBadge.BorderBrush = Theme.WarnBorder;
            _statusText.Foreground = Theme.Warn;
            _statusText.Text = "Ochrana pozastavena";
        }
        else if (snap.Blackout)
        {
            _statusDot.Fill = Theme.Accent;
            _statusBadge.Background = Theme.AccentBg;
            _statusBadge.BorderBrush = Theme.AccentBorder;
            _statusText.Foreground = Theme.Accent;
            _statusText.Text = "Blackout aktivní";
        }
        else if (snap.Enabled)
        {
            _statusDot.Fill = Theme.Accent;
            _statusBadge.Background = Theme.AccentBg;
            _statusBadge.BorderBrush = Theme.AccentBorder;
            _statusText.Foreground = Theme.Title;
            _statusText.Text = "Ochrana běží";
        }
        else
        {
            _statusDot.Fill = Theme.Muted;
            _statusBadge.Background = Theme.Card;
            _statusBadge.BorderBrush = Theme.Border;
            _statusText.Foreground = Theme.Muted;
            _statusText.Text = "Ochrana vypnuta";
        }

        int sm = (int)(snap.SessionActiveS / 60);
        _sessionVal.Text = $"{sm / 60}:{sm % 60:00}";
        int lm = (int)(snap.ReminderLimitS / 60);
        _sessionSub.Text = $"Limit {lm / 60} h {lm % 60:00} m";
        UpdateArcGeometry(snap.SessionProgress);

        _kpiTodayActive.Text = FmtShort(snap.TodayActiveS);
        _kpiTodayProtected.Text = FmtShort(snap.TodayProtectedS);
        _kpiBlackouts.Text = snap.TodayBlackouts.ToString();
        _kpiResets.Text = snap.RefreshSessions.ToString();

        _chipsPanel.Children.Clear();
        var tbLabel = snap.TaskbarMode switch { "native" => "nativní", "aggressive" => "agresivní", _ => "vypnuto" };
        foreach (var (k, v, on, tip) in new[]
        {
            ("Ikony", snap.IconsHidden ? "skryté" : "viditelné", snap.IconsHidden, "Stav ikon na ploše."),
            ("Lišta", tbLabel, snap.TaskbarMode != "off", "Aktivní režim hlavního panelu (taskbaru)."),
            ("Blackout", snap.Blackout ? "aktivní" : "ne", snap.Blackout, "Zda jsou monitory právě překryté čistou #000000 vrstvou."),
            ("Focus Dimmer", snap.FocusDimEnabled ? "zapnuto" : "vypnuto", snap.FocusDimEnabled, "Ztmavování neaktivních oken v pozadí."),
            ("Zóny", $"{(snap.ZonesEnabled ? "zap" : "vyp")} ({snap.ZonesCount})", snap.ZonesEnabled && snap.ZonesCount > 0, "Stav a počet vlastních ztmavovacích zón."),
            ("Černá tapeta", snap.BlackWallpaper ? "aktivní" : "vypnuto", snap.BlackWallpaper, "Zda je nastavena čistě černá OLED tapeta."),
            ("Nečinnost", $"{Math.Round(snap.IdleSeconds)} s", false, "Počet sekund od posledního vstupu myši nebo klávesnice."),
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
                Text = "Zatím nemáš žádné ztmavovací zóny. Použij výběr myší nebo rychlou předvolbu výše.",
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
            Theme.SetTip(sl, "Intenzita ztmavení této konkrétní zóny (100 % = čistě černá #000000).");
            sl.ValueChanged += (_, e) =>
            {
                z.Opacity = Math.Round(e.NewValue / 100.0, 2);
                pctTxt.Text = $"{(int)Math.Round(e.NewValue)} %";
                _host.SaveAndApplyConfig();
            };
            var sw = MakeStandaloneToggle(z.Enabled, v => { z.Enabled = v; _host.SaveAndApplyConfig(); },
                "Zapne nebo dočasně skryje tuto ztmavovací zónu.");
            sw.Margin = new Thickness(0, 0, 10, 0);
            var del = MakeDangerButton("Smazat", () =>
            {
                _host.Config.Zones.Items.Remove(z);
                _host.SaveAndApplyConfig();
                RenderZones();
                Toast("Zóna smazána");
            }, "Trvale odstraní tuto ztmavovací zónu.");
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

    private void RenderMonitors()
    {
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
            }, "Zapni pro zařazení tohoto displeje do cílové OLED ochrany. Pokud není označen žádný monitor, chrání se všechny.", "Cílit OLED ochranu");
            DockPanel.SetDock(sw, Dock.Right);
            head.Children.Add(sw);

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = $"{m.FriendlyName}{(m.Primary ? " (hlavní)" : "")}", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Title });
            info.Children.Add(new TextBlock { Text = $"{m.W}×{m.H}{(m.RefreshHz > 0 ? $" @ {m.RefreshHz} Hz" : "")}  •  {m.Device}", FontSize = 12, Foreground = Theme.Muted });
            head.Children.Add(info);
            st.Children.Add(head);

            st.Children.Add(MakeDivider());
            if (m.DdcSupported)
            {
                st.Children.Add(MakeSliderRow(
                    "Hardwarový jas (DDC/CI)", "",
                    "Přímo mění jas samotného monitoru přes kabel DisplayPort/HDMI (dxva2.dll). Uvolněním posuvníku se hodnota odešle monitoru.",
                    0, 100, 1, () => m.Brightness ?? 50, v => $"{(int)v} %",
                    v => { if (_host.SetMonitorBrightness(m.Index, (int)v)) Toast($"Jas nastaven na {(int)v} %"); },
                    commitOnDragDone: true));
            }
            else
            {
                var na = new TextBlock
                {
                    Text = "DDC/CI není na tomto monitoru / v aktuálním režimu dostupné.",
                    Foreground = Theme.Muted, FontSize = 12, Margin = new Thickness(0, 4, 0, 2),
                };
                Theme.SetTip(na, "Některé monitory nebo KVM přepínače blokují DDC/CI (často také v režimu HDR nebo přes určité adaptéry).");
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
        foreach (var item in HotkeyItems)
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
            Theme.SetTip(tb, $"{item.Tip}\nFormát: např. Ctrl+Alt+B, Alt+F12, Ctrl+Shift+O. Prázdné pole zkratku vypne.");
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

            string statusTxt = "Neaktivní";
            Brush statusCol = Theme.Muted;
            if (snap.HotkeyErrors.TryGetValue(item.Key, out var err)) { statusTxt = err; statusCol = Theme.Danger; }
            else if (snap.RegisteredHotkeys.ContainsKey(item.Key)) { statusTxt = "Registrováno"; statusCol = Theme.Accent; }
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

    // Builders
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
