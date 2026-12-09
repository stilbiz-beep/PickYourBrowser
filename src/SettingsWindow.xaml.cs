using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace PickYourBrowser;

public sealed class SettingsRow
{
    public required BrowserEntry Entry { get; init; }
    public ImageSource? Icon { get; init; }
    public Visibility GlobeVisibility => Icon == null ? Visibility.Visible : Visibility.Collapsed;
    public bool Enabled { get => Entry.Enabled; set => Entry.Enabled = value; }
    public bool CanHaveArguments => !string.IsNullOrEmpty(Entry.Path);
    public string Subtitle =>
        !string.IsNullOrEmpty(Entry.Path) ? Entry.Path :
        !string.IsNullOrEmpty(Entry.ProgId) ? "Microsoft Store app" : "";

    public static SettingsRow For(BrowserEntry e) => new() { Entry = e, Icon = IconLoader.Load(e) };
}

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly ObservableCollection<SettingsRow> _rows;

    public SettingsWindow(bool firstRun)
    {
        InitializeComponent();
        _settings = AppSettings.Load();

        if (firstRun || !AppSettings.Exists)
        {
            // First run: offer everything we detected, ticked. Untick the ones you don't want.
            _settings.Browsers = BrowserDetector.Detect();
            IntroText.Text = "Welcome! These are the browsers found on this PC. Untick any you don't want, " +
                             "add others (any app or shortcut), and put them in the order you like. " +
                             "The first nine get the shortcut keys 1 to 9.";
            SaveButton.Content = "Save and continue";
        }

        _rows = new ObservableCollection<SettingsRow>(_settings.Browsers.Select(SettingsRow.For));
        _rows.CollectionChanged += (_, _) => UpdateEmpty();
        BrowserRows.ItemsSource = _rows;
        UpdateEmpty();

        CloseOnFocusLossBox.IsChecked = _settings.CloseOnFocusLoss;
        OpenNearCursorBox.IsChecked = _settings.OpenNearCursor;
        VersionText.Text = $"Version {typeof(App).Assembly.GetName().Version?.ToString(3)} · Settings are saved in {AppSettings.FilePath}";

        Activated += (_, _) => RefreshDefaultStatus();
        Loaded += (_, _) =>
        {
            // Grow with the list, but stay on screen.
            MaxHeight = SystemParameters.WorkArea.Height - 40;
            RefreshDefaultStatus();
        };
    }

    private void UpdateEmpty() => EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void RefreshDefaultStatus()
    {
        if (Registration.IsDefaultBrowser)
        {
            DefaultGlyph.Text = "";
            DefaultGlyph.Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x9D, 0x58));
            DefaultStatus.Text = "PickYourBrowser is your default browser.";
        }
        else
        {
            DefaultGlyph.Text = "";
            DefaultGlyph.Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0x8A, 0x00));
            DefaultStatus.Text = Registration.IsRegistered
                ? "PickYourBrowser isn't your default browser yet."
                : "PickYourBrowser isn't registered with Windows yet. The link below registers it for your account first.";
        }
    }

    private SettingsRow? RowOf(object sender) => (sender as FrameworkElement)?.Tag as SettingsRow;

    private void MoveUp_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } r && _rows.IndexOf(r) is var i and > 0) _rows.Move(i, i - 1);
    }

    private void MoveDown_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } r && _rows.IndexOf(r) is var i && i >= 0 && i < _rows.Count - 1) _rows.Move(i, i + 1);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } r) _rows.Remove(r);
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choose a browser, app or shortcut",
            Filter = "Apps and shortcuts (*.exe;*.lnk)|*.exe;*.lnk|All files (*.*)|*.*",
            DereferenceLinks = false, // keep .lnk files so shortcut arguments (e.g. browser profiles) are used
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        };
        if (dlg.ShowDialog(this) != true) return;
        var entry = BrowserDetector.FromFile(dlg.FileName);
        _rows.Add(SettingsRow.For(entry));
    }

    private void Rescan_Click(object sender, RoutedEventArgs e)
    {
        var known = _rows.Select(r => r.Entry.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var b in BrowserDetector.Detect().Where(b => !known.Contains(b.Key)))
        {
            _rows.Add(SettingsRow.For(b));
            added++;
        }
        MessageBox.Show(this, added == 0 ? "No new browsers found." : $"Added {added} browser(s) to the end of the list.",
            Registration.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OpenDefaultApps_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Registration.IsRegistered) Registration.Register();
            Registration.OpenDefaultAppsSettings();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Registration.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        RefreshDefaultStatus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows)
            if (string.IsNullOrWhiteSpace(r.Entry.Name)) r.Entry.Name = System.IO.Path.GetFileNameWithoutExtension(r.Entry.Path);

        if (!_rows.Any(r => r.Entry.Enabled))
        {
            MessageBox.Show(this, "Tick at least one browser to show in the picker.", Registration.AppName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _settings.Browsers = _rows.Select(r => r.Entry).ToList();
        _settings.CloseOnFocusLoss = CloseOnFocusLossBox.IsChecked == true;
        _settings.OpenNearCursor = OpenNearCursorBox.IsChecked == true;
        try
        {
            _settings.Save();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Couldn't save settings.\n\n{ex.Message}", Registration.AppName,
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
