using System.Text.Json;
using Microsoft.Win32;
namespace BtClipboardBridge;

sealed class AppConfig
{
    public int DelayMs { get; set; } = 150;
    public bool StartupAsked { get; set; }

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BtClipboardBridge");
    static string FilePath => Path.Combine(Dir, "config.json");

    public static AppConfig Load()
    {
        try
        {
            var c = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath)) ?? new AppConfig();
            c.DelayMs = Math.Clamp(c.DelayMs, 0, 5000);
            return c;
        }
        catch { return new AppConfig(); }
    }

    public void Save()
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this)); }
        catch (Exception ex) { Log.Write("Config save failed: " + ex.Message); }
    }
}

static class Log
{
    public static void Write(string m)
    {
        try
        {
            Directory.CreateDirectory(AppConfig.Dir);
            var p = Path.Combine(AppConfig.Dir, "log.txt");
            if (File.Exists(p) && new FileInfo(p).Length > 512_000) File.Delete(p);
            File.AppendAllText(p, $"{DateTime.Now:s} {m}\n");
        }
        catch { }
    }
}

static class Status
{
    static string bt = "Starting", typing = "Idle";
    static readonly object l = new();
    static string FilePath => Path.Combine(AppConfig.Dir, "status.txt");
    public static void Bt(string s) { lock (l) { bt = s; Write(); } }
    public static void Typing(string s) { lock (l) { typing = s; Write(); } }
    static void Write()
    {
        try { Directory.CreateDirectory(AppConfig.Dir); File.WriteAllText(FilePath, bt + "\n" + typing); } catch { }
    }
    public static (string bt, string typing) Read()
    {
        try
        {
            using var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs);
            var parts = sr.ReadToEnd().Split('\n');
            return (parts.ElementAtOrDefault(0) ?? "?", parts.ElementAtOrDefault(1) ?? "?");
        }
        catch { return ("unknown", "unknown"); }
    }
}

static class Startup
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "BtClipboardBridge";
    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        return k?.GetValue(Name) != null;
    }
    public static void Set(bool on)
    {
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        if (on) k.SetValue(Name, $"\"{Environment.ProcessPath}\" --receiver");
        else k.DeleteValue(Name, false);
    }
}
