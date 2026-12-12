using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace KXTrainerV2.LangInstaller;

internal sealed class DeployResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<string> InstalledFiles { get; init; } = Array.Empty<string>();
}

internal static class DeployService
{
    private const string LangPackResource = "pack.lang-pack.zip";

    internal static string? ValidateKxRoot(string kxRoot)
    {
        if (string.IsNullOrWhiteSpace(kxRoot))
        {
            return "请先选择 KX Trainer 4.3.1 目录。";
        }

        var appDir = Path.Combine(kxRoot, "app");
        if (!File.Exists(Path.Combine(appDir, "KXTrainerV2.exe")))
        {
            return "未找到 app\\KXTrainerV2.exe，请选择 KX Trainer 解压后的根目录。";
        }

        var version = KxVersionHelper.TryReadVersion(appDir);
        if (version != new Version(4, 3, 1))
        {
            return $"此汉化包适用于 KX Trainer 4.3.1。当前目录版本：{version?.ToString() ?? "无法识别"}。";
        }

        return null;
    }

    internal static bool IsLocalizedInstalled(string? kxRoot)
    {
        return ValidateKxRoot(kxRoot ?? string.Empty) == null
            && KxVersionHelper.HasWebLocalization(Path.Combine(Path.GetFullPath(kxRoot!), "app"));
    }

    internal static string? TryLaunchLocalized(string kxRoot)
    {
        return ValidateKxRoot(kxRoot) ?? LangLaunchService.TryLaunch(Path.GetFullPath(kxRoot));
    }

    internal static DeployResult Install(string kxRoot, bool moveSourceFiles)
    {
        var error = ValidateKxRoot(kxRoot);
        if (error != null)
        {
            return new DeployResult { Message = error };
        }

        kxRoot = Path.GetFullPath(kxRoot);
        var installed = new List<string>();
        try
        {
            using var stream = OpenPack();
            if (stream == null)
            {
                return new DeployResult { Message = "缺少汉化安装包，请重新下载完整安装器。" };
            }

            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            var manifestEntry = zip.GetEntry("manifest.json")
                ?? throw new InvalidDataException("汉化包缺少版本信息。");
            using var manifestStream = manifestEntry.Open();
            using var manifest = JsonDocument.Parse(manifestStream);
            if (manifest.RootElement.GetProperty("target_version").GetString() != "4.3.1"
                || manifest.RootElement.GetProperty("version").GetString() != "4.3.1"
                || manifest.RootElement.GetProperty("mode").GetString() != "web")
            {
                throw new InvalidDataException("汉化包版本与 4.3.1 不匹配。");
            }

            var files = new List<(string RelativePath, string Destination, byte[] Bytes)>();
            var checksums = manifest.RootElement.GetProperty("sha256");
            foreach (var item in manifest.RootElement.GetProperty("files").EnumerateArray())
            {
                var relative = item.GetString() ?? throw new InvalidDataException("汉化包文件名无效。");
                if (!relative.StartsWith("app/wwwroot/", StringComparison.Ordinal)
                    && relative != "汉化说明.txt" && relative != "汉化更新指南.md"
                    || relative.Contains('\\') || relative.Contains(':')
                    || relative.Split('/').Any(part => part is "" or "." or ".."))
                {
                    throw new InvalidDataException($"汉化包包含不支持的文件：{relative}");
                }

                var destination = Path.GetFullPath(Path.Combine(kxRoot, relative.Replace('/', Path.DirectorySeparatorChar)));
                if (!destination.StartsWith(kxRoot.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("汉化包文件路径超出安装目录。");
                }

                var entry = zip.GetEntry(relative) ?? throw new InvalidDataException($"汉化包缺少文件：{relative}");
                using var input = entry.Open();
                using var output = new MemoryStream();
                input.CopyTo(output);
                var bytes = output.ToArray();
                var expected = checksums.GetProperty(relative).GetString();
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), expected, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"汉化包文件校验失败：{relative}");
                }

                files.Add((relative, destination, bytes));
            }

            var webBackup = CreateWebBackup(kxRoot, manifest.RootElement.GetProperty("original_wwwroot_sha256"));
            foreach (var file in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Destination)!);
                File.WriteAllBytes(file.Destination, file.Bytes);
                installed.Add(file.RelativePath.Replace('/', '\\'));
            }

            installed.Add(webBackup);

            var assets = Path.Combine(kxRoot, "app", "wwwroot", "assets");
            foreach (var encrypted in Directory.GetFiles(assets, "main-shell-*.kxj"))
            {
                var plain = Path.ChangeExtension(encrypted, ".js");
                if (File.Exists(plain)) File.Delete(plain);
            }

            return new DeployResult
            {
                Success = true,
                Message = $"安装完成，共 {installed.Count} 个文件。请点击「启动汉化」。",
                InstalledFiles = installed
            };
        }
        catch (Exception ex)
        {
            return new DeployResult { Message = $"安装失败：{ex.Message}", InstalledFiles = installed };
        }
    }

    private static Stream? OpenPack()
    {
        var embedded = Assembly.GetExecutingAssembly().GetManifestResourceStream(LangPackResource);
        if (embedded != null) return embedded;
        foreach (var candidate in new[]
                 {
                     Path.Combine(AppContext.BaseDirectory, "lang-pack.zip"),
                     Path.Combine(AppContext.BaseDirectory, "dist", "lang-pack.zip")
                 })
        {
            if (File.Exists(candidate)) return File.OpenRead(candidate);
        }

        return null;
    }

    private static string CreateWebBackup(string kxRoot, JsonElement expectedHashes)
    {
        var backup = Path.Combine(kxRoot, "汉化前Web界面-v4.3.1.zip");
        var wwwroot = Path.Combine(kxRoot, "app", "wwwroot");
        if (File.Exists(backup))
        {
            var existing = ReadWebBackup(backup);
            if (existing.Count != expectedHashes.EnumerateObject().Count()
                || expectedHashes.EnumerateObject().Any(pair => !existing.TryGetValue(pair.Name, out var hash)
                    || !string.Equals(hash, pair.Value.GetString(), StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidDataException("现有原版界面备份与版本清单不符，请检查备份后再安装。");
            }

            return backup;
        }

        if (!Directory.Exists(wwwroot)) throw new DirectoryNotFoundException("未找到原版 Web 界面目录。");
        var current = HashDirectory(wwwroot);
        if (current.Count != expectedHashes.EnumerateObject().Count()
            || expectedHashes.EnumerateObject().Any(pair => !current.TryGetValue(pair.Name, out var hash)
                || !string.Equals(hash, pair.Value.GetString(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException("当前 Web 界面与 4.3.1 原版校验值不符，已停止安装以保留原文件。");
        }

        using (var zip = ZipFile.Open(backup, ZipArchiveMode.Create))
        {
            foreach (var file in Directory.EnumerateFiles(wwwroot, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(kxRoot, file).Replace('\\', '/');
                zip.CreateEntryFromFile(file, relative, CompressionLevel.Optimal);
            }
        }

        var created = ReadWebBackup(backup);
        if (created.Count != expectedHashes.EnumerateObject().Count()
            || expectedHashes.EnumerateObject().Any(pair => !created.TryGetValue(pair.Name, out var hash)
                || !string.Equals(hash, pair.Value.GetString(), StringComparison.OrdinalIgnoreCase)))
        {
            File.Delete(backup);
            throw new InvalidDataException("原版 Web 界面备份校验失败。");
        }

        return backup;
    }

    private static Dictionary<string, string> HashDirectory(string directory)
    {
        return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(directory, path).Replace('\\', '/'),
                path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant(),
                StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, string> ReadWebBackup(string backup)
    {
        using var archive = ZipFile.OpenRead(backup);
        var entries = archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)).ToArray();
        const string prefix = "app/wwwroot/";
        if (entries.Any(entry => !entry.FullName.StartsWith(prefix, StringComparison.Ordinal)
            || entry.FullName.Contains('\\')
            || entry.FullName.Split('/').Any(part => part is "" or "." or "..")))
        {
            throw new InvalidDataException("原版 Web 界面备份内容无效。");
        }

        return entries.ToDictionary(
            entry => entry.FullName[prefix.Length..],
            entry =>
            {
                using var stream = entry.Open();
                return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            },
            StringComparer.OrdinalIgnoreCase);
    }
}
