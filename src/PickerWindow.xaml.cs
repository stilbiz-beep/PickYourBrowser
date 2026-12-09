using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace PickYourBrowser;

public sealed class PickerItem : INotifyPropertyChanged
{
    public required BrowserEntry Entry { get; init; }
    public required string Number { get; init; }
    public string Name => Entry.Name;
    public ImageSource? Icon { get; init; }
    public string Tooltip => string.IsNullOrEmpty(Number) ? Name : $"{Name}  ({Number})";

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnChanged([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new(p));
}

public partial class PickerWindow : Window
{
    private readonly AppSettings _settings;
    private readonly string _target;
    private readonly List<PickerItem> _items;
    private int _selected;
    private bool _busy;          // true while a launch or error dialog is in progress, so focus loss doesn't close us
    private bool _closing;
    private readonly DispatcherTimer _copiedTimer = new() { Interval = TimeSpan.FromSeconds(1.4) };

    public bool SwitchingToSettings { get; private set; }

    public PickerWindow(AppSettings settings, string target)
    {
        InitializeComponent();
        _settings = settings;
        _target = target;

        // 1..9 then 0 for the tenth entry; entries past ten are listed without a number.
        _items = settings.EnabledBrowsers.Select((b, i) => new PickerItem
        {
            Entry = b,
            Number = i < 9 ? (i + 1).ToString() : i == 9 ? "0" : "",
            Icon = IconLoader.Load(b),
        }).ToList();
        BrowserList.ItemsSource = _items;
        Select(0);

        LinkText.Text = Shorten(target);
        LinkText.ToolTip = target;

        _copiedTimer.Tick += (_, _) =>
        {
            _copiedTimer.Stop();
            CopyButton.Content = "";
            CopyButton.ToolTip = "Copy link (Ctrl+C)";
        };

        SourceInitialized += (_, _) =>
        {
            // Drop the system menu so DWM doesn't paint caption buttons (the close X) over our header.
            var hwnd = new WindowInteropHelper(this).Handle;
            var style = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_STYLE);
            style &= ~(long)(Native.WS_SYSMENU | Native.WS_MINIMIZEBOX | Native.WS_MAXIMIZEBOX);
            Native.SetWindowLongPtr(hwnd, Native.GWL_STYLE, (IntPtr)style);
            Theme.ApplyBackdrop(this, Native.DWMSBT_TRANSIENTWINDOW);
        };
        Loaded += (_, _) => PositionAndActivate();
        Deactivated += (_, _) =>
        {
            if (_settings.CloseOnFocusLoss && !_busy && !_closing) SafeClose();
        };
        PreviewKeyDown += OnKey;
    }

    // ---------- Layout ----------

    private void PositionAndActivate()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Native.GetCursorPos(out var pt);
        var mon = Native.MonitorFromPoint(pt, Native.MONITOR_DEFAULTTONEAREST);
        var mi = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFO>() };
        Native.GetMonitorInfo(mon, ref mi);
        Native.GetDpiForMonitor(mon, 0, out var dpi, out _);
        var scale = dpi == 0 ? 1.0 : dpi / 96.0;
        var work = mi.rcWork;

        // Never taller than the screen; the list scrolls in that (rare) case.
        MaxHeight = (work.Bottom - work.Top) / scale - 24;
        UpdateLayout();

        int w = (int)Math.Ceiling(ActualWidth * scale);
        int h = (int)Math.Ceiling(ActualHeight * scale);
        int margin = (int)(12 * scale);
        int x, y;
        if (_settings.OpenNearCursor)
        {
            // Like the clipboard flyout: appear right by the pointer, flipping above it if there's no room below.
            x = pt.X - w / 2;
            y = pt.Y + margin;
            if (y + h > work.Bottom - margin) y = pt.Y - h - margin;
        }
        else
        {
            x = work.Left + (work.Right - work.Left - w) / 2;
            y = work.Top + (work.Bottom - work.Top - h) / 2;
        }
        x = Math.Clamp(x, work.Left + margin, Math.Max(work.Left + margin, work.Right - w - margin));
        y = Math.Clamp(y, work.Top + margin, Math.Max(work.Top + margin, work.Bottom - h - margin));
        Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER);

        Activate();
        Native.SetForegroundWindow(hwnd);
        Focus();
    }

    // ---------- Selection & keyboard ----------

    private void Select(int index)
    {
        if (_items.Count == 0) return;
        _selected = Math.Clamp(index, 0, _items.Count - 1);
        for (int i = 0; i < _items.Count; i++) _items[i].IsSelected = i == _selected;
        if (BrowserList.ItemContainerGenerator.ContainerFromIndex(_selected) is FrameworkElement fe)
            fe.BringIntoView();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (ctrl && key == Key.C) { CopyLink(); e.Handled = true; return; }
        if (ctrl && key == Key.OemComma) { OpenSettings(); e.Handled = true; return; }

        int? number = key switch
        {
            >= Key.D1 and <= Key.D9 => key - Key.D1,
            >= Key.NumPad1 and <= Key.NumPad9 => key - Key.NumPad1,
            Key.D0 or Key.NumPad0 => 9,
            _ => null,
        };
        if (number is int n && !ctrl)
        {
            if (n < _items.Count) Launch(_items[n]);
            e.Handled = true;
            return;
        }

        switch (key)
        {
            case Key.Escape: SafeClose(); break;
            case Key.Down: Select(_selected + 1); break;
            case Key.Up: Select(_selected - 1); break;
            case Key.Home: Select(0); break;
            case Key.End: Select(_items.Count - 1); break;
            case Key.Tab: Select((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? _selected - 1 : _selected + 1); break;
            case Key.Enter or Key.Space:
                if (_items.Count > 0) Launch(_items[_selected]);
                break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------- Actions ----------

    private void Card_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PickerItem item }) Launch(item);
    }

    private void Launch(PickerItem item)
    {
        _busy = true;
        try
        {
            BrowserLauncher.Open(item.Entry, _target);
            SafeClose();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Couldn't start {item.Name}.\n\n{ex.Message}", Registration.AppName,
                MessageBoxButton.OK, MessageBoxImage.Error);
            _busy = false;
            Activate();
        }
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e) => CopyLink();

    private void CopyLink()
    {
        // The clipboard can be briefly locked by another app; retry a few times.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(_target, copy: true);
                CopyButton.Content = ""; // checkmark
                CopyButton.ToolTip = "Copied";
                _copiedTimer.Stop();
                _copiedTimer.Start();
                return;
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                Thread.Sleep(40);
            }
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        SwitchingToSettings = true;
        SafeClose();
        ((App)Application.Current).ShowSettings(firstRun: false, thenPickLink: _target);
    }

    private void SafeClose()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    // ---------- Helpers ----------

    /// <summary>"https://www.example.com/a/very/long/path?x=1" becomes "example.com/a/very/lo…path?x=1".</summary>
    public static string Shorten(string target, int max = 46)
    {
        string s;
        if (File.Exists(target)) s = System.IO.Path.GetFileName(target);
        else if (Uri.TryCreate(target, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https"))
        {
            var host = u.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? u.Host[4..] : u.Host;
            var rest = Uri.UnescapeDataString(u.PathAndQuery + u.Fragment);
            s = rest == "/" ? host : host + rest;
        }
        else s = target;

        if (s.Length <= max) return s;
        int tail = max / 3;
        return s[..(max - tail - 1)] + "…" + s[^tail..];
    }
}
