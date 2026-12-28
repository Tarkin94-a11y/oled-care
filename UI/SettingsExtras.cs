using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace OledCare.UI;

public sealed partial class SettingsWindow
{
    private UIElement Section(string title, string tip, Action<StackPanel> build)
    {
        var card = MakeCard();
        var box = new StackPanel();
        var body = new StackPanel { Visibility = Visibility.Collapsed };
        var button = MakeNeutralButton(title, () =>
        {
            if (body.Children.Count == 0) build(body);
            body.Visibility = body.IsVisible ? Visibility.Collapsed : Visibility.Visible;
        }, tip);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        box.Children.Add(button);
        box.Children.Add(body);
        card.Child = box;
        return card;
    }

    private UIElement Number(string label, Func<int> read, Action<int> set, int max, string unit = "%") =>
        MakeSliderRow(label, "", label, 0, max, max > 100 ? 15 : 1, () => read(),
            v => unit == "h" ? $"{v:00}:00" : $"{v} {unit}",
            v => { set((int)v); _host.SaveAndApplyConfig(); }, commitOnDragDone: true);

    private UIElement Profiles()
    {
        var tip = T("One .exe per line. First match wins. Empty profiles are off. Zero disables a timer or Focus Dimmer.",
            "Jeden .exe na řádek. Platí první shoda. Prázdný profil je vypnutý. Nula vypne časovač nebo Focus Dimmer.");
        return Section(T("App profiles", "Profily aplikací"), tip, box =>
        {
            var o = _host.Config.Automation;
            box.Children.Add(MakeToggleRow(T("Use profiles", "Použít profily"), "", tip,
                () => o.ProfilesEnabled, v => { o.ProfilesEnabled = v; _host.SaveAndApplyConfig(); }));
            string[] names = [T("Work", "Práce"), T("Gaming", "Hraní"), T("Movies", "Filmy"), T("Night", "Noc")];
            for (int i = 0; i < names.Length; i++)
            {
                var p = o.Profiles[i];
                box.Children.Add(Section(names[i], tip, b =>
                {
                    b.Children.Add(MakeAppsBox(T("Foreground apps (e.g. game.exe)", "Aktivní aplikace (např. hra.exe)"),
                        tip, () => p.Apps, apps => { p.Apps = apps; _host.SaveAndApplyConfig(); }));
                    b.Children.Add(Number(T("Brightness", "Jas"), () => p.Brightness, v => p.Brightness = v, 100));
                    b.Children.Add(Number("Focus Dimmer", () => p.Focus, v => p.Focus = v, 92));
                    b.Children.Add(Number(T("Dim after", "Ztmavit po"), () => p.Dim, v => p.Dim = v, 7200, "s"));
                    b.Children.Add(Number("Blackout", () => p.Blackout, v => p.Blackout = v, 14400, "s"));
                    b.Children.Add(MakeToggleRow(T("Hide desktop icons", "Skrýt ikony plochy"), "", tip,
                        () => p.HideIcons, v => { p.HideIcons = v; _host.SaveAndApplyConfig(); }));
                }));
            }
        });
    }

    private UIElement Schedule()
    {
        var o = _host.Config.Automation;
        var tip = T("Local time. Matching hours disable the schedule. App profiles take priority.",
            "Místní čas. Shodné hodiny plán vypnou. Profily aplikací mají přednost.");
        return Section(T("Day and night brightness", "Denní a noční jas"), tip, b =>
        {
            b.Children.Add(MakeToggleRow(T("Schedule", "Časový plán"), "DDC/CI", tip,
                () => o.Schedule, v => { o.Schedule = v; _host.SaveAndApplyConfig(); }));
            b.Children.Add(Number(T("Day starts", "Začátek dne"), () => o.DayStart, v => o.DayStart = v, 23, "h"));
            b.Children.Add(Number(T("Day", "Den"), () => o.DayPercent, v => o.DayPercent = v, 100));
            b.Children.Add(Number(T("Night starts", "Začátek noci"), () => o.NightStart, v => o.NightStart = v, 23, "h"));
            b.Children.Add(Number(T("Night", "Noc"), () => o.NightPercent, v => o.NightPercent = v, 100));
        });
    }

    private UIElement ToolsCard()
    {
        var card = MakeCard();
        var buttons = new WrapPanel();
        void Add(string text, Action run, string tip) => buttons.Children.Add(MarginBtn(MakeNeutralButton(text, run, tip)));
        Add(T("Export", "Exportovat"), Export, T("Save settings to JSON", "Uložit nastavení do JSON"));
        Add(T("Import", "Importovat"), Import, T("Load a settings backup", "Načíst zálohu nastavení"));
        Add(T("Setup", "Průvodce"), Welcome, T("Quick setup", "Rychlé nastavení"));
        Add(T("Check for updates", "Ověřit aktualizace"), CheckVersion,
            T("Contact GitHub once. No installation.", "Jednorázový dotaz na GitHub bez instalace."));
        card.Child = buttons;
        return card;
    }

    public void Welcome()
    {
        var names = _host.GetSnapshot().Monitors.Where(m => m.OledHint).Select(m => m.FriendlyName);
        string oled = string.Join(", ", names);
        var text = T("Use idle dimming and blackout only? Icons, taskbar and wallpaper will be left alone. Choose No to keep current settings.",
            "Chceš zapnout jen ztmavení při nečinnosti? Toto jednoduché nastavení ponechá ikony, hlavní panel i tapetu beze změny. Volbou Ne zachováš současné nastavení.");
        if (oled.Length > 0) text += "\n\nOLED • " + oled;
        var answer = MessageBox.Show(this, text, T("Use minimal setup?", "Použít jednoduché nastavení?"),
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return;
        if (answer == MessageBoxResult.Yes)
        {
            var c = _host.Config;
            c.Enabled = c.IdleDim.Enabled = true;
            c.DesktopIcons.Mode = c.Taskbar.Mode = "off";
            c.IdleDim.DimAfterSeconds = 120;
            c.IdleDim.BlackoutAfterSeconds = 300;
            c.DesktopIcons.HiddenManual = c.Wallpaper.BlackEnabled = c.Ddc.IdleDropEnabled = false;
            c.FocusDim.Enabled = c.Zones.Enabled = c.Hygiene.Enabled = false;
            c.Automation.Schedule = false;
            c.Automation.ProfilesEnabled = false;
            _host.SaveAndApplyConfig();
            RebuildUi("dimming");
        }
        else ShowTab("monitors");
    }

    private void Export()
    {
        var dialog = new SaveFileDialog { Filter = "JSON|*.json", FileName = "OLED-Care.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            FlushPendingEdits();
            Storage.AtomicWriteJson(dialog.FileName, _host.Config);
            Toast(T("Settings exported", "Nastavení exportováno"));
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message); }
    }

    private void Import()
    {
        var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > 1048576) throw new InvalidDataException();
            using var json = JsonDocument.Parse(File.ReadAllBytes(dialog.FileName));
            var root = json.RootElement;
            if (root.GetProperty("version").GetInt32() != 1 || !root.TryGetProperty("idle_dim", out _))
                throw new InvalidDataException();
            var c = root.Deserialize<AppConfig>(Storage.JsonOptions) ?? throw new InvalidDataException();
            c.Normalize();
            if (c.Zones.Items.Count > 128) throw new InvalidDataException();
            string prompt = T("Replace settings? This may change brightness or hide desktop elements.",
                "Nahradit nastavení? Import může změnit jas nebo skrýt prvky plochy.");
            if (MessageBox.Show(this, prompt, "OLED Care", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _host.Config.CopyFrom(c);
            _host.SaveAndApplyConfig();
            Core.L.Current = c.Language;
            RebuildUi("system");
            Toast(T("Settings imported", "Nastavení importováno"));
        }
        catch (Exception ex) { MessageBox.Show(this, T("Import failed. ", "Import se nezdařil. ") + ex.Message); }
    }

    private bool _checking;
    private async void CheckVersion()
    {
        if (_checking) return;
        _checking = true;
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 524288 };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OLED-Care");
            using var data = JsonDocument.Parse(await client.GetStringAsync(
                "https://api.github.com/repos/Tarkin94-a11y/oled-care/releases/latest"));
            var latest = Version.Parse(data.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v', 'V'));
            var here = typeof(AppConfig).Assembly.GetName().Version!;
            if (!IsLoaded) return;
            if (latest <= here) Toast(T("Up to date", "Máš aktuální verzi"));
            else if (MessageBox.Show(this, T($"Open release {latest} on GitHub?", $"Otevřít vydání {latest} na GitHubu?"),
                "OLED Care", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://github.com/Tarkin94-a11y/oled-care/releases/latest") { UseShellExecute = true });
        }
        catch { if (IsLoaded) Toast(T("Could not check GitHub", "GitHub se nepodařilo ověřit")); }
        finally { _checking = false; }
    }
}
