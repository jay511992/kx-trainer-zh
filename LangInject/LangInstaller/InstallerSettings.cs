using System.IO;
using System.Text.Json;

namespace KXTrainerV2.LangInstaller;

internal static class InstallerSettings
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KXTrainerV2.LangInstaller",
        "settings.json");

    internal static string? LoadKxRoot()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return null;
            }

            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<SettingsModel>(json);
            return string.IsNullOrWhiteSpace(settings?.KxRoot) ? null : settings.KxRoot;
        }
        catch
        {
            return null;
        }
    }

    internal static void SaveKxRoot(string? kxRoot)
    {
        if (string.IsNullOrWhiteSpace(kxRoot))
        {
            return;
        }

        try
        {
            var normalized = Path.GetFullPath(kxRoot.Trim());
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(new SettingsModel { KxRoot = normalized });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
        }
    }

    private sealed class SettingsModel
    {
        public string? KxRoot { get; set; }
    }
}
