using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OledCare.Core;

namespace OledCare.UI;

public sealed class ZonePickerWindow : Window
{
    private readonly Action<DimZone?> _onDone;
    private readonly Canvas _canvas = new();
    private readonly Border _selection = new();
    private readonly TextBlock _label = new();
    private readonly TextBlock _hint = new();
    private bool _dragging;
    private Point _start;
    private bool _finished;

    public ZonePickerWindow(Action<DimZone?> onDone)
    {
        _onDone = onDone;
        Title = L.T("OLED Care — Select dim zone", "OLED Care — Výběr zóny");
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
        Cursor = Cursors.Cross;

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        _selection.Background = new SolidColorBrush(Color.FromArgb(70, 45, 212, 191));
        _selection.BorderBrush = new SolidColorBrush(Color.FromRgb(45, 212, 191));
        _selection.BorderThickness = new Thickness(2);
        _selection.Visibility = Visibility.Collapsed;

        _label.Foreground = new SolidColorBrush(Color.FromRgb(220, 255, 245));
        _label.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        _label.FontSize = 14;
        _label.FontWeight = FontWeights.SemiBold;
        _label.Visibility = Visibility.Collapsed;

        _hint.Text = L.T("Drag across the area you want to dim  •  Esc or right-click to cancel", "Táhni myší přes oblast, kterou chceš ztmavovat  •  Esc nebo pravý klik = zrušit");
        _hint.Foreground = new SolidColorBrush(Color.FromRgb(185, 245, 232));
        _hint.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        _hint.FontSize = 18;
        _hint.IsHitTestVisible = false;

        _canvas.Children.Add(_selection);
        _canvas.Children.Add(_label);
        var root = new Grid();
        root.Children.Add(_canvas);
        root.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(200, 6, 10, 12)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(110, 45, 212, 191)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20, 12, 20, 12),
            Child = _hint,
            IsHitTestVisible = false,
        });
        Content = root;

        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
        MouseRightButtonUp += (_, _) => Finish(null);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Finish(null); };
        Loaded += (_, _) => Activate();
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _start = e.GetPosition(_canvas);
        CaptureMouse();
        _hint.Visibility = Visibility.Collapsed;
        _selection.Visibility = Visibility.Visible;
        _label.Visibility = Visibility.Visible;
        UpdateRect(_start);
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        UpdateRect(e.GetPosition(_canvas));
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        ReleaseMouseCapture();
        var end = e.GetPosition(_canvas);
        var p1 = PointToScreen(new Point(Math.Min(_start.X, end.X), Math.Min(_start.Y, end.Y)));
        var p2 = PointToScreen(new Point(Math.Max(_start.X, end.X), Math.Max(_start.Y, end.Y)));
        int x = (int)Math.Round(p1.X);
        int y = (int)Math.Round(p1.Y);
        int w = (int)Math.Round(p2.X - p1.X);
        int h = (int)Math.Round(p2.Y - p1.Y);
        if (w < 20 || h < 16)
        {
            Finish(null);
            return;
        }
        var mons = MonitorService.EnumerateMonitors(includeDdc: false);
        var mon = MonitorService.FindMonitorForRect(mons, x, y, x + w, y + h);
        Finish(new DimZone
        {
            Name = L.T($"Zone {w}×{h}", $"Zóna {w}×{h}"),
            MonitorDevice = mon?.Device ?? "",
            X = x, Y = y, W = w, H = h,
            Opacity = 0.72, Enabled = true,
        });
    }

    private void UpdateRect(Point cur)
    {
        double x = Math.Min(_start.X, cur.X);
        double y = Math.Min(_start.Y, cur.Y);
        double w = Math.Max(1, Math.Abs(cur.X - _start.X));
        double h = Math.Max(1, Math.Abs(cur.Y - _start.Y));
        Canvas.SetLeft(_selection, x);
        Canvas.SetTop(_selection, y);
        _selection.Width = w;
        _selection.Height = h;

        var p1 = PointToScreen(new Point(x, y));
        var p2 = PointToScreen(new Point(x + w, y + h));
        _label.Text = $"{(int)Math.Round(p2.X - p1.X)} × {(int)Math.Round(p2.Y - p1.Y)} px";
        Canvas.SetLeft(_label, x + 6);
        Canvas.SetTop(_label, Math.Max(8, y - 26));
    }

    private void Finish(DimZone? zone)
    {
        if (_finished) return;
        _finished = true;
        Close();
        _onDone(zone);
    }
}
