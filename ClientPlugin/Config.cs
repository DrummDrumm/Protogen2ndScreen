using System;
using System.IO;
using VRage.FileSystem;

namespace Protogen2ndScreen;

/// <summary>This plugin's own settings, Storage\Protogen2ndScreen\Settings.ini. Each window's are kept by its own plugin,
/// and the layout in Storage\Protogen\SecondScreenLayout.txt.</summary>
internal static class Config
{
    private static bool loaded, enabled = true;
    private static string monitor = "";

    public static bool Enabled { get { Load(); return enabled; } set { Load(); enabled = value; Save(); } }
    /// <summary>The DeviceName of the monitor for the windows on Auto; "" = where the first window's is.</summary>
    public static string Monitor { get { Load(); return monitor; } set { Load(); monitor = value ?? ""; Save(); } }

    private static string FilePath => Path.Combine(MyFileSystem.UserDataPath, "Storage", "Protogen2ndScreen", "Settings.ini");

    private static void Load()
    {
        if (loaded || string.IsNullOrEmpty(MyFileSystem.UserDataPath)) return;
        loaded = true;
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                int at = line.IndexOf('=');
                if (at < 1 || line[0] == ';') continue;
                string v = line.Substring(at + 1).Trim();
                switch (line.Substring(0, at).Trim())
                {
                    case "Enabled": enabled = !v.Equals("off", StringComparison.OrdinalIgnoreCase); break;
                    case "Monitor": monitor = v; break;
                }
            }
        }
        catch (Exception e) { Plugin.Log.Write("couldn't read the settings: " + e.Message); }
    }

    private static void Save()
    {
        if (!loaded) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, new[]
            {
                "; Enabled = this plugin lays out the second screens (off: the first plugin with a window does, as without it)",
                "Enabled=" + (enabled ? "on" : "off"),
                "; Monitor = for the windows whose own Monitor is Auto (empty: where the first window's is)",
                "Monitor=" + monitor,
            });
        }
        catch (Exception e) { Plugin.Log.Write("couldn't save the settings: " + e.Message); }
    }
}
