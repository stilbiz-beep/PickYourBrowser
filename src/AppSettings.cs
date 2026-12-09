using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PickYourBrowser;

public sealed class BrowserEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";

    /// <summary>Path to an .exe or a .lnk shortcut. Empty for packaged (Store) browsers launched by ProgId.</summary>
    public string Path { get; set; } = "";

    /// <summary>Extra arguments placed before the link, e.g. --incognito or --profile-directory="Profile 1".</summary>
    public string Arguments { get; set; } = "";

    /// <summary>For packaged browsers with no exe we can call directly: the URL ProgId to hand the link to.</summary>
    public string ProgId { get; set; } = "";

    /// <summary>"file,index", an indirect "@{...}" resource string, or a .png path.</summary>
    public string Icon { get; set; } = "";

    public bool Enabled { get; set; } = true;
    public bool IsCustom { get; set; }

    [JsonIgnore] public string Key => !string.IsNullOrEmpty(Path) ? Path.ToLowerInvariant() : ProgId.ToLowerInvariant();
}

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public List<BrowserEntry> Browsers { get; set; } = new();
    public bool CloseOnFocusLoss { get; set; } = true;
    public bool OpenNearCursor { get; set; } = true;

    [JsonIgnore] public IEnumerable<BrowserEntry> EnabledBrowsers => Browsers.Where(b => b.Enabled);

    public static string Folder =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PickYourBrowser");

    public static string FilePath => System.IO.Path.Combine(Folder, "settings.json");

    public static bool Exists => File.Exists(FilePath);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions) ?? new AppSettings();
        }
        catch
        {
            // Corrupt file: fall through to defaults; the settings window will rewrite it.
        }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(tmp, FilePath, overwrite: true);
    }
}
