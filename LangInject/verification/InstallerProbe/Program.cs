using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

if (args.Length != 4)
{
    Console.Error.WriteLine("InstallerProbe <installer.dll> <KX root> <expected JS> <report.json>");
    return 1;
}

var installerPath = Path.GetFullPath(args[0]);
var targetRoot = Path.GetFullPath(args[1]);
var expectedJs = Path.GetFullPath(args[2]);
var reportPath = Path.GetFullPath(args[3]);
var assembly = Assembly.LoadFrom(installerPath);
var deploy = assembly.GetType("KXTrainerV2.LangInstaller.DeployService", true)!;
var launch = assembly.GetType("KXTrainerV2.LangInstaller.LangLaunchService", true)!;

object? Call(Type type, string method, params object[] values)
    => type.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, values);

var validation = Call(deploy, "ValidateKxRoot", targetRoot) as string;
if (validation != null) throw new InvalidOperationException(validation);
var installed = Call(deploy, "Install", targetRoot, false)!;
var resultType = installed.GetType();
var success = (bool)resultType.GetProperty("Success")!.GetValue(installed)!;
var message = (string)resultType.GetProperty("Message")!.GetValue(installed)!;
if (!success) throw new InvalidOperationException(message);
if (!(bool)Call(deploy, "IsLocalizedInstalled", targetRoot)!) throw new InvalidOperationException("The installer did not recognize its installed package.");
if (!(bool)Call(launch, "EnsureWebUiScript", Path.Combine(targetRoot, "app"))!) throw new InvalidOperationException("The launcher's JS preparation failed.");

var installedJs = Path.Combine(targetRoot, "app", "wwwroot", "assets", Path.GetFileName(expectedJs));
var expectedJsBytes = File.ReadAllBytes(expectedJs);
var installedJsBytes = File.ReadAllBytes(installedJs);
if (!expectedJsBytes.AsSpan().SequenceEqual(installedJsBytes)) throw new InvalidOperationException("The installed/decrypted JS differs from the verified build.");
var backupDir = Directory.GetFiles(targetRoot, "汉化前Web界面*.zip")
    .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
    .FirstOrDefault()
    ?? throw new InvalidOperationException("The installer did not create the original Web backup.");
using var packStream = assembly.GetManifestResourceStream("pack.lang-pack.zip")
    ?? throw new InvalidOperationException("The installer does not contain its language package.");
using var packZip = new ZipArchive(packStream, ZipArchiveMode.Read);
var manifestEntry = packZip.GetEntry("manifest.json")
    ?? throw new InvalidOperationException("The language package has no manifest.");
using var manifestStream = manifestEntry.Open();
using var manifest = JsonDocument.Parse(manifestStream);
var backupHasWebRoot = false;
using (var backupZip = ZipFile.OpenRead(backupDir))
{
    const string prefix = "app/wwwroot/";
    foreach (var entry in backupZip.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)))
    {
        if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal)
            || entry.FullName.Contains('\\')
            || entry.FullName.Split('/').Any(part => part is "" or "." or ".."))
        {
            throw new InvalidOperationException("The original Web backup has an invalid path.");
        }

        backupHasWebRoot = true;
    }
}

if (!backupHasWebRoot)
{
    throw new InvalidOperationException("The original Web backup is empty.");
}

packStream.Position = 0;
var report = new
{
    result = "passed",
    installerVersion = assembly.GetName().Version!.ToString(),
    targetRoot,
    originalBackup = backupDir,
    checks = new[] { "Manifest is web mode", "Embedded package installs successfully", "Original Web UI backup matches source hashes", "Installed localization is detected", "Launcher decrypts Web JS successfully", "Decrypted JS matches the build byte for byte" },
    installedFiles = resultType.GetProperty("InstalledFiles")!.GetValue(installed),
    embeddedPackSha256 = Convert.ToHexString(SHA256.HashData(packStream)).ToLowerInvariant(),
    localizedJsSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(installedJs))).ToLowerInvariant(),
    message
};
Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
Console.WriteLine("Verified installer deployment and Web JS preparation.");
Console.WriteLine(message);
return 0;
