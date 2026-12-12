using System.Reflection;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal static class StartupHook
{
    private static int _resolverRegistered;

    public static void Initialize()
    {
        try
        {
            RegisterAssemblyResolver();
            PreloadFromAppDirectory("0Harmony");
            TranslationCore.Install();
        }
        catch (Exception ex)
        {
            TranslationCore.WriteBootstrapLog(ex.ToString());
        }
    }

    private static void RegisterAssemblyResolver()
    {
        if (Interlocked.Exchange(ref _resolverRegistered, 1) != 0)
        {
            return;
        }

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var requested = new AssemblyName(args.Name).Name;
            if (string.IsNullOrEmpty(requested))
            {
                return null;
            }

            foreach (var directory in GetProbeDirectories())
            {
                var candidate = Path.Combine(directory, requested + ".dll");
                if (!File.Exists(candidate))
                {
                    continue;
                }

                try
                {
                    return Assembly.LoadFrom(candidate);
                }
                catch
                {
                    // Try the next probe directory.
                }
            }

            return null;
        };
    }

    private static void PreloadFromAppDirectory(string assemblyName)
    {
        foreach (var directory in GetProbeDirectories())
        {
            var candidate = Path.Combine(directory, assemblyName + ".dll");
            if (!File.Exists(candidate))
            {
                continue;
            }

            Assembly.LoadFrom(candidate);
            return;
        }
    }

    private static IEnumerable<string> GetProbeDirectories()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in GetProbeDirectoryCandidates())
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var normalized = Path.GetFullPath(path.TrimEnd('\\', '/'));
            if (seen.Add(normalized))
            {
                yield return normalized;
            }
        }
    }

    private static IEnumerable<string> GetProbeDirectoryCandidates()
    {
        yield return AppContext.BaseDirectory;

        var hookDir = Path.GetDirectoryName(typeof(StartupHook).Assembly.Location);
        if (!string.IsNullOrEmpty(hookDir))
        {
            yield return hookDir;
        }

        var configPath = Environment.GetEnvironmentVariable("KX_LANG_CONFIG");
        if (!string.IsNullOrWhiteSpace(configPath))
        {
            var configDir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(configDir))
            {
                yield return configDir;
            }
        }
    }
}
