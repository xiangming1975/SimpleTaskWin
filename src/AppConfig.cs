using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Encodings.Web;

namespace SimpleTaskWin;

public enum SortMode { FileOrder, Priority, DueDate, DueThenPriority, Created, Alpha }
public enum EffectMode { Auto, Acrylic, Blur, None }
public enum ThemeMode { System, Dark, Light }

/// <summary>Process-wide config singleton.</summary>
public static class Config
{
    public static readonly AppConfig I = AppConfig.Load();
}

public class FilterState
{
    public List<string> Contexts { get; set; } = new();
    public List<string> Projects { get; set; } = new();
    public List<string> Priorities { get; set; } = new();
    public string Search { get; set; } = "";
    [JsonIgnore]
    public bool IsEmpty => Contexts.Count == 0 && Projects.Count == 0 && Priorities.Count == 0
                           && string.IsNullOrWhiteSpace(Search);
    public void Clear() { Contexts.Clear(); Projects.Clear(); Priorities.Clear(); Search = ""; }
}

public class AppConfig
{
    public string? TodoPath { get; set; }
    public int L { get; set; } = -1;
    public int T { get; set; } = -1;
    public int W { get; set; } = 430;
    public int H { get; set; } = 560;
    public double Opacity { get; set; } = 1.0;      // whole-window opacity
    public int GlassOpacity { get; set; } = 45;      // glass background alpha 0-100 (GlassTXT style)
    public int TextOpacity { get; set; } = 100;      // text alpha 0-100, independent of glass
    public bool TopMost { get; set; } = true;
    public EffectMode Effect { get; set; } = EffectMode.Auto;
    public ThemeMode Theme { get; set; } = ThemeMode.System;
    public float FontPt { get; set; } = 10.0f;
    public SortMode Sort { get; set; } = SortMode.Priority;
    public bool ShowCompleted { get; set; } = false;
    public bool ShowFuture { get; set; } = true;
    public bool ShowHidden { get; set; } = false;
    public bool AppendAtEnd { get; set; } = false;      // new/recurring tasks at end
    public bool AddCreatedDate { get; set; } = true;    // stamp created date on new tasks
    public bool AddUuid { get; set; } = false;          // stamp uuid: on new tasks (hidden in list)
    // Ported from SimpleTask Slim settings
    public bool KeepPriorityOnComplete { get; set; } = true;
    public bool ColorDueDates { get; set; } = true;
    public bool SeparateDateLine { get; set; } = true;
    public bool UppercaseHeaders { get; set; } = true;
    public int SaveDelayMs { get; set; } = 500;
    public string LastDir { get; set; } = "";
    public List<string> RecentFiles { get; set; } = new();
    public FilterState Filters { get; set; } = new();

    /// <summary>Config dir: portable (exe side) when config.json exists there, else %APPDATA%.</summary>
    public static string Dir { get; private set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SimpleTaskWin");

    /// <summary>GlassTXT-style portable mode: exe, todo.txt and config.json stay together.</summary>
    public static void DetectPortableDir()
    {
        try
        {
            var exeDir = AppContext.BaseDirectory;
            if (System.IO.File.Exists(Path.Combine(exeDir, "config.json")))
                Dir = exeDir;
        }
        catch { }
    }

    static string File_ => Path.Combine(Dir, "config.json");

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppConfig Load()
    {
        try
        {
            if (System.IO.File.Exists(File_))
                return JsonSerializer.Deserialize<AppConfig>(System.IO.File.ReadAllText(File_), JsonOpts) ?? new AppConfig();
        }
        catch { }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            System.IO.File.WriteAllText(File_, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch { }
    }

    public void RememberFile(string path)
    {
        RecentFiles.RemoveAll(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, path);
        if (RecentFiles.Count > 10) RecentFiles.RemoveRange(10, RecentFiles.Count - 10);
        LastDir = Path.GetDirectoryName(path) ?? LastDir;
    }

    public static bool SystemPrefersDark()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var v = key?.GetValue("AppsUseLightTheme");
            if (v is int i) return i == 0;
        }
        catch { }
        return true;
    }
}
