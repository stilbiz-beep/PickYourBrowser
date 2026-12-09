using System.Windows;

namespace PickYourBrowser;

public partial class App : Application
{
    /// <summary>
    /// Command line:
    ///   PickYourBrowser.exe &lt;url-or-file&gt;   show the picker (this is what Windows runs for links)
    ///   PickYourBrowser.exe                   open settings
    ///   PickYourBrowser.exe --settings        open settings
    ///   PickYourBrowser.exe --register        register with Windows as a browser (current user), then exit
    ///   PickYourBrowser.exe --unregister      remove that registration, then exit
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Theme.Apply(Resources);

        var arg = e.Args.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a));
        try
        {
            switch (arg?.ToLowerInvariant())
            {
                case "--register":
                    Registration.Register();
                    Shutdown();
                    return;
                case "--unregister":
                    Registration.Unregister();
                    Shutdown();
                    return;
                case null:
                case "--settings":
                    ShowSettings(firstRun: !AppSettings.Exists, thenPickLink: null);
                    return;
            }

            var target = BrowserLauncher.SanitizeTarget(arg);
            if (target == null)
            {
                MessageBox.Show($"This doesn't look like a link or file that a browser can open:\n\n{arg}",
                    Registration.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            var settings = AppSettings.Load();
            if (!AppSettings.Exists || !settings.EnabledBrowsers.Any())
                ShowSettings(firstRun: true, thenPickLink: target);
            else
                ShowPicker(settings, target);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, Registration.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    public void ShowPicker(AppSettings settings, string target)
    {
        var w = new PickerWindow(settings, target);
        w.Closed += (_, _) => { if (!w.SwitchingToSettings) Shutdown(); };
        w.Show();
    }

    /// <summary>Opens settings. If a link is waiting, the picker comes back for it after settings close.</summary>
    public void ShowSettings(bool firstRun, string? thenPickLink)
    {
        var w = new SettingsWindow(firstRun);
        w.Closed += (_, _) =>
        {
            var settings = AppSettings.Load();
            if (thenPickLink != null && settings.EnabledBrowsers.Any())
                ShowPicker(settings, thenPickLink);
            else
                Shutdown();
        };
        w.Show();
        w.Activate();
    }
}
