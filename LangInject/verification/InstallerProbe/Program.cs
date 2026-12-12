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
var backup = Path.Combine(targetRoot, "汉化前Web界面-v4.3.1.zip");
using var packStream = assembly.GetManifestResourceStream("pack.lang-pack.zip")
    ?? throw new InvalidOperationException("The installer does not contain its language package.");
using var packZip = new ZipArchive(packStream, ZipArchiveMode.Read);
var manifestEntry = packZip.GetEntry("manifest.json")
    ?? throw new InvalidOperationException("The language package has no manifest.");
using var manifestStream = manifestEntry.Open();
using var manifest = JsonDocument.Parse(manifestStream);
var expectedOriginalHashes = manifest.RootElement.GetProperty("original_wwwroot_sha256");
var actualBackupHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
using (var backupZip = ZipFile.OpenRead(backup))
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

        using var input = entry.Open();
        actualBackupHashes.Add(entry.FullName[prefix.Length..], Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant());
    }
}
if (actualBackupHashes.Count != expectedOriginalHashes.EnumerateObject().Count()
    || expectedOriginalHashes.EnumerateObject().Any(pair => !actualBackupHashes.TryGetValue(pair.Name, out var hash)
        || !string.Equals(hash, pair.Value.GetString(), StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException("The original Web backup does not match the source hashes in the package manifest.");
}

packStream.Position = 0;
var report = new
{
    result = "passed",
    installerVersion = assembly.GetName().Version!.ToString(),
    targetRoot,
    checks = new[] { "Target version is 4.3.1", "Embedded package installs successfully", "Original Web UI backup matches source hashes", "Installed localization is detected", "Launcher decrypts Web JS successfully", "Decrypted JS matches the build byte for byte" },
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
