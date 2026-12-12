using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace KXTrainerV2.LangInstaller;

internal static class LangLaunchService
{
    internal static string? TryLaunch(string kxRoot)
    {
        kxRoot = Path.GetFullPath(kxRoot);
        var appDir = Path.Combine(kxRoot, "app");
        var exePath = Path.Combine(appDir, "KXTrainerV2.exe");

        if (!File.Exists(exePath))
        {
            return "未找到 app\\KXTrainerV2.exe。";
        }

        if (!KxVersionHelper.HasWebLocalization(appDir))
        {
            return "WebUI 汉化资源缺失，请先点击「开始安装」。";
        }

        if (!EnsureWebUiScript(appDir))
        {
            return "WebUI 汉化资源缺失或解密失败，请重新安装汉化包。";
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = appDir,
                UseShellExecute = false,
            };

            startInfo.Environment.Remove("DOTNET_STARTUP_HOOKS");
            startInfo.Environment.Remove("KX_LANG_CONFIG");
            startInfo.Environment.Remove(LangAuth.EnvVarName);

            Process.Start(startInfo);
            return null;
        }
        catch (Exception ex)
        {
            return $"启动失败：{ex.Message}";
        }
    }

    private static bool EnsureWebUiScript(string appDir)
    {
        var assetsDir = Path.Combine(appDir, "wwwroot", "assets");
        var htmlPath = Path.Combine(appDir, "wwwroot", "main-shell.html");
        var jsName = ResolveShellJsFileName(assetsDir, htmlPath);
        if (string.IsNullOrEmpty(jsName))
        {
            return false;
        }

        var jsPath = Path.Combine(assetsDir, jsName);
        var kxjPath = Path.Combine(assetsDir, Path.ChangeExtension(jsName, ".kxj"));

        if (!File.Exists(kxjPath))
        {
            if (!File.Exists(jsPath)) return false;
            return IsLocalizedJs(jsPath);
        }

        try
        {
            var decrypted = LangCrypto.Decrypt(File.ReadAllBytes(kxjPath));
            if (decrypted == null || decrypted.Length == 0)
            {
                return false;
            }

            File.WriteAllBytes(jsPath, decrypted);
            return IsLocalizedJs(jsPath);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsLocalizedJs(string jsPath)
    {
        try
        {
            var text = File.ReadAllText(jsPath);
            return text.Contains("window.__KX_ZH=", StringComparison.Ordinal)
                || text.Contains("function kxZh(", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static string? ResolveShellJsFileName(string assetsDir, string htmlPath)
    {
        if (File.Exists(htmlPath))
        {
            var html = File.ReadAllText(htmlPath);
            var match = Regex.Match(html, "src=\"/assets/(main-shell-[^\"]+\\.js)\"");
            if (match.Success)
            {
                var fromHtml = match.Groups[1].Value;
                var jsPath = Path.Combine(assetsDir, fromHtml);
                var kxjPath = Path.Combine(assetsDir, Path.ChangeExtension(fromHtml, ".kxj"));
                if (File.Exists(jsPath) || File.Exists(kxjPath))
                {
                    return fromHtml;
                }
            }
        }

        if (!Directory.Exists(assetsDir))
        {
            return null;
        }

        var kxjName = Directory.GetFiles(assetsDir, "main-shell-*.kxj")
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderByDescending(name => name, StringComparer.Ordinal)
            .FirstOrDefault();
        if (!string.IsNullOrEmpty(kxjName))
        {
            return Path.ChangeExtension(kxjName, ".js");
        }

        return Directory.GetFiles(assetsDir, "main-shell-*.js")
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderByDescending(name => name, StringComparer.Ordinal)
            .FirstOrDefault();
    }

}
