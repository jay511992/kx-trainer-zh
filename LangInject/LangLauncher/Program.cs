using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

var appDir = Path.GetFullPath(AppContext.BaseDirectory.TrimEnd('\\', '/'));
var exePath = Path.Combine(appDir, "KXTrainerV2.exe");
var hookPath = Path.Combine(appDir, "KXTrainerV2.LangStartupHook.dll");
var packPath = Path.Combine(appDir, LangCrypto.PackFileName);

if (!File.Exists(exePath))
{
    return 1;
}

if (!File.Exists(hookPath) || !File.Exists(packPath))
{
    return 2;
}

RestoreProtectedDlls(appDir);
if (!EnsureWebUiScript(appDir))
{
    return 4;
}

try
{
    var startInfo = new ProcessStartInfo
    {
        FileName = exePath,
        WorkingDirectory = appDir,
        UseShellExecute = false,
    };

    startInfo.EnvironmentVariables["DOTNET_STARTUP_HOOKS"] = hookPath;
    startInfo.EnvironmentVariables["KX_LANG_CONFIG"] = packPath;
    startInfo.EnvironmentVariables[LangAuth.EnvVarName] = LangAuth.CreateLaunchToken();

    Process.Start(startInfo);
    return 0;
}
catch
{
    return 3;
}

static bool EnsureWebUiScript(string appDir)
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
        return File.Exists(jsPath);
    }

    try
    {
        var decrypted = LangCrypto.Decrypt(File.ReadAllBytes(kxjPath));
        if (decrypted == null || decrypted.Length == 0)
        {
            return false;
        }

        File.WriteAllBytes(jsPath, decrypted);
        return true;
    }
    catch
    {
        return false;
    }
}

static string? ResolveShellJsFileName(string assetsDir, string htmlPath)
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

static void RestoreProtectedDlls(string appDir)
{
    RestoreIfNeeded(
        Path.Combine(appDir, "KXTrainerV2.dll"),
        Path.Combine(appDir, "KXTrainerV2.dll.bak"));
    RestoreIfNeeded(
        Path.Combine(appDir, "KXTrainerV2.WebUi.dll"),
        Path.Combine(appDir, "KXTrainerV2.WebUi.dll.bak"));
}

static void RestoreIfNeeded(string dllPath, string backupPath)
{
    if (!File.Exists(backupPath))
    {
        return;
    }

    if (!File.Exists(dllPath) || !FilesEqual(dllPath, backupPath))
    {
        File.Copy(backupPath, dllPath, true);
    }
}

static bool FilesEqual(string leftPath, string rightPath)
{
    var leftInfo = new FileInfo(leftPath);
    var rightInfo = new FileInfo(rightPath);
    if (leftInfo.Length != rightInfo.Length)
    {
        return false;
    }

    return CryptographicOperations.FixedTimeEquals(
        SHA256.HashData(File.ReadAllBytes(leftPath)),
        SHA256.HashData(File.ReadAllBytes(rightPath)));
}
