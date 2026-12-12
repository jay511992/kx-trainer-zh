using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class KxVersionHelper
{
    internal static bool RequiresStartupHook(string appDir)
    {
        var version = TryReadVersion(appDir);
        return version is null || version < new Version(4, 2);
    }

    internal static bool HasWebLocalization(string appDir)
    {
        var assetsDir = Path.Combine(appDir, "wwwroot", "assets");
        if (!Directory.Exists(assetsDir))
        {
            return false;
        }

        if (Directory.GetFiles(assetsDir, "main-shell-*.kxj").Length > 0)
        {
            return File.Exists(Path.Combine(appDir, "wwwroot", "main-shell.html"));
        }

        foreach (var jsPath in Directory.GetFiles(assetsDir, "main-shell-*.js"))
        {
            try
            {
                var text = File.ReadAllText(jsPath);
                if (text.Contains("function kxZh(", StringComparison.Ordinal) ||
                    text.Contains("window.__KX_ZH=", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch
            {
                // ignore unreadable js
            }
        }

        return false;
    }

    internal static Version? TryReadVersion(string appDir)
    {
        var depsPath = Path.Combine(appDir, "KXTrainerV2.deps.json");
        if (!File.Exists(depsPath))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(depsPath));
            foreach (var property in doc.RootElement.GetProperty("targets").EnumerateObject())
            {
                foreach (var target in property.Value.EnumerateObject())
                {
                    var match = Regex.Match(target.Name, @"KXTrainerV2/(\d+\.\d+\.\d+)");
                    if (match.Success && Version.TryParse(match.Groups[1].Value, out var version))
                    {
                        return version;
                    }
                }
            }
        }
        catch
        {
            // ignore malformed deps.json
        }

        return null;
    }
}
