using System.Text.Json;
using Microsoft.Win32;

namespace OpenTamilKeyboardWindows;

public sealed class AppSettings
{
    public string? ActiveLayout { get; set; } = "Tamil 26DT.xml";
    public bool ShiftFollowsCapsLock { get; set; } = true;
    public bool CapsLockSwitchesToEnglish { get; set; }
    public bool BackspaceAsUndo { get; set; } = true;
    public bool LegacyShiftInImportedXml { get; set; } = true;
    public bool ShowFontHints { get; set; } = true;
    public List<string>? DisabledKeymaps { get; set; } = [];
    public Dictionary<int, string>? Hotkeys { get; set; } = new()
    {
        [1] = "Tamil 26.xml",
        [2] = "Tamil 26DT.xml",
        [3] = "Simple.xml",
        [4] = "SimpleDT.xml",
        [5] = "Tamil 99.xml",
        [6] = "English.xml",
    };
}

public static class SettingsStore
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "OpenTamilKeyboard";

    public static string AppDataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OpenTamilKeyboard");

    public static string CustomKeymapsDir { get; } = Path.Combine(AppDataDir, "keymaps");
    private static string SettingsPath { get; } = Path.Combine(AppDataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch { }
    }

    public static bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(RunValueName) is string s && !string.IsNullOrWhiteSpace(s);
        }
        catch { return false; }
    }

    public static void SetStartWithWindows(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                    key.SetValue(RunValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            }
        }
        catch { }
    }
}
