using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using HarmonyLib;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal static class TranslationCore
{
    private static int _installed;
    private const int MinStringMethodsPerType = 1;
    private const int MaxObfuscatedTypesToPatch = 25;
    private static readonly ConcurrentDictionary<string, string> Lookup = new(StringComparer.Ordinal);
    private static readonly HashSet<string> PatchedAssemblies = new(StringComparer.Ordinal);

    public static void Install()
    {
        if (Interlocked.Exchange(ref _installed, 1) != 0)
        {
            return;
        }

        if (LangExpiry.IsExpired())
        {
            WriteBootstrapLog("Lang pack expired.");
            return;
        }

        if (!LangAuth.ValidateLaunchToken(Environment.GetEnvironmentVariable(LangAuth.EnvVarName)))
        {
            WriteBootstrapLog("Invalid launch auth.");
            return;
        }

        LoadLookup();
        AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
        TryPatchTrainerAssemblies();
        if (IsWinFormsLoaded())
        {
            InvokeWinFormsHooks();
        }
    }

    internal static void WriteBootstrapLog(string message)
    {
    }

    private static bool IsWinFormsLoaded() =>
        AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "System.Windows.Forms");

    private static void InvokeWinFormsHooks()
    {
        try
        {
            var uiType = Type.GetType("UiTranslator, KXTrainerV2.LangStartupHook");
            uiType?.GetMethod("ApplyWinFormsHooks", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
        }
        catch (Exception ex)
        {
            WriteBootstrapLog("WinForms hook failed: " + ex.Message);
        }
    }

    private static void OnAssemblyLoad(object? sender, AssemblyLoadEventArgs args)
    {
        var name = args.LoadedAssembly.GetName().Name;
        if (name == "System.Windows.Forms")
        {
            InvokeWinFormsHooks();
        }
        else if (name is "KXTrainerV2" or "KXTrainerV2.WebUi")
        {
            TryPatchAssemblyStrings(args.LoadedAssembly);
        }
    }

    private static void TryPatchTrainerAssemblies()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var name = assembly.GetName().Name;
            if (name is "KXTrainerV2" or "KXTrainerV2.WebUi")
            {
                TryPatchAssemblyStrings(assembly);
            }
        }
    }

    private static bool ShouldPatchType(Assembly assembly, Type type, out int stringMethodCount)
    {
        stringMethodCount = 0;
        var assemblyName = assembly.GetName().Name;

        if (assemblyName == "KXTrainerV2.WebUi")
        {
            // WebUi interop types break when Harmony patches instance methods at startup.
            // Dialog strings are handled by WinForms MessageBox hooks; web UI via wwwroot.
            return false;
        }

        if (assemblyName != "KXTrainerV2" || !IsObfuscatedTypeName(type.Name))
        {
            return false;
        }

        stringMethodCount = type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Count(m => !m.IsAbstract && !m.ContainsGenericParameters && !m.Name.Equals("ToString", StringComparison.Ordinal) &&
                        (m.ReturnType == typeof(string) ||
                         m.GetParameters().Any(p => p.ParameterType == typeof(string))));

        return stringMethodCount >= MinStringMethodsPerType;
    }

    private static bool IsObfuscatedTypeName(string name)
    {
        if (name.Length != 8)
        {
            return false;
        }

        foreach (var ch in name)
        {
            var isHex = (ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'F');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    private static void TryPatchAssemblyStrings(Assembly assembly)
    {
        var assemblyName = assembly.GetName().Name;
        if (string.IsNullOrEmpty(assemblyName) || !PatchedAssemblies.Add(assemblyName))
        {
            return;
        }

        try
        {
            var harmony = new Harmony($"kxtrainer.lang.{assemblyName}");
            var prefix = new HarmonyMethod(typeof(TranslationCore), nameof(TranslateAllStringArgsPrefix));
            var postfix = new HarmonyMethod(typeof(TranslationCore), nameof(TranslateStringReturnPostfix));
            var patchedMethods = 0;

            var candidateTypes = GetTypesSafe(assembly)
                .Select(t =>
                {
                    var ok = ShouldPatchType(assembly, t, out var count);
                    return new { Type = t, Count = count, Ok = ok };
                })
                .Where(x => x.Ok)
                .OrderByDescending(x => x.Count)
                .Take(MaxObfuscatedTypesToPatch)
                .ToList();

            foreach (var entry in candidateTypes)
            {
                foreach (var method in entry.Type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (method.IsAbstract || method.ContainsGenericParameters || method.IsGenericMethodDefinition)
                    {
                        continue;
                    }

                    if (method.Name.Equals("ToString", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var hasStringParam = method.GetParameters().Any(p => p.ParameterType == typeof(string));
                    var returnsString = method.ReturnType == typeof(string);
                    if (!hasStringParam && !returnsString)
                    {
                        continue;
                    }

                    try
                    {
                        if (returnsString && !hasStringParam)
                        {
                            harmony.Patch(method, postfix: postfix);
                        }
                        else if (hasStringParam && !returnsString)
                        {
                            harmony.Patch(method, prefix: prefix);
                        }
                        else if (returnsString)
                        {
                            // Prefer translating decrypted output over mutating string keys.
                            harmony.Patch(method, postfix: postfix);
                        }

                        patchedMethods++;
                    }
                    catch
                    {
                        // Skip methods Harmony cannot patch.
                    }
                }
            }

            WriteBootstrapLog($"Patched {assemblyName}: {patchedMethods} string methods across {candidateTypes.Count} types.");
        }
        catch (Exception ex)
        {
            PatchedAssemblies.Remove(assemblyName);
            WriteBootstrapLog($"Patch failed for {assemblyName}: {ex.Message}");
        }
    }

    private static Type[] GetTypesSafe(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null).Cast<Type>().ToArray();
        }
    }

    private static readonly HashSet<string> BridgeProtocolStrings = new(StringComparer.Ordinal)
    {
        "Ready",
        "Connected",
        "Disconnected",
        "Connecting",
        "Loading",
        "Error",
        "Idle",
        "ScanningMemory",
        "ScanRetry",
        "WaitingForProcess",
        "SelectingProcess",
        "shellConfig",
        "gameConnection",
        "statusText",
        "mapSyncStatus",
        "toggleMiniMode",
        "main",
        "sprint",
        "misc",
        "teleports",
        "mapMaking",
        "hotkeys",
        "WaitingForInGame",
        "about",
        "debug",
        "config",
        "mapsMisc",
        "starting",
        "ending",
    };

    public static void TranslateAllStringArgsPrefix(object[] __args)
    {
        if (__args == null)
        {
            return;
        }

        for (var i = 0; i < __args.Length; i++)
        {
            if (__args[i] is string text)
            {
                var translated = TranslateHook(text);
                if (translated != null)
                {
                    __args[i] = translated;
                }
            }
        }
    }

    public static void TranslateStringReturnPostfix(ref string __result)
    {
        var translated = TranslateHook(__result);
        if (translated != null)
        {
            __result = translated;
        }
    }

    internal static string? Translate(string? text) => TranslateInternal(text, skipBridgeProtocol: false);

    internal static string? TranslateHook(string? text) => TranslateInternal(text, skipBridgeProtocol: true);

    private static string? TranslateInternal(string? text, bool skipBridgeProtocol)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (skipBridgeProtocol && IsBridgeProtocolString(text))
        {
            return null;
        }

        return LookupTranslation(text);
    }

    private static bool IsBridgeProtocolString(string text) => BridgeProtocolStrings.Contains(text);

    private static string? LookupTranslation(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (Lookup.TryGetValue(text, out var zh))
        {
            return RestoreMnemonic(text, zh);
        }

        var trimmed = text.Trim();
        if (Lookup.TryGetValue(trimmed, out zh))
        {
            return RestoreMnemonic(text, zh);
        }

        var stripped = StripMnemonics(text);
        if (Lookup.TryGetValue(stripped, out zh))
        {
            return RestoreMnemonic(text, zh);
        }

        if (Lookup.TryGetValue(stripped.Trim(), out zh))
        {
            return RestoreMnemonic(text, zh);
        }

        return null;
    }

    private static void LoadLookup()
    {
        Lookup.Clear();
        var configPath = ResolveTranslationPackPath();
        if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
        {
            WriteBootstrapLog("Missing translation pack.");
            return;
        }

        string jsonText;
        if (configPath.EndsWith(".kxl", StringComparison.OrdinalIgnoreCase))
        {
            var decrypted = LangCrypto.Decrypt(File.ReadAllBytes(configPath));
            if (decrypted == null)
            {
                WriteBootstrapLog("Failed to decrypt translation pack.");
                return;
            }

            jsonText = System.Text.Encoding.UTF8.GetString(decrypted);
        }
        else if (AllowPlaintextTranslations())
        {
            jsonText = File.ReadAllText(configPath);
        }
        else
        {
            WriteBootstrapLog("Plaintext translation pack rejected.");
            return;
        }

        var raw = JsonSerializer.Deserialize<Dictionary<string, string>>(jsonText);
        if (raw == null)
        {
            return;
        }

        foreach (var (en, zh) in raw)
        {
            if (en == zh)
            {
                continue;
            }

            var clean = zh.TrimEnd(' ', '\u3000');
            Register(en);
            Register(en.Trim());
            Register(StripMnemonics(en));
            Register(StripMnemonics(en).Trim());

            void Register(string key)
            {
                if (!string.IsNullOrEmpty(key))
                {
                    Lookup[key] = clean;
                }
            }
        }

        WriteBootstrapLog($"Loaded {Lookup.Count} translation keys.");
    }

    private static string? ResolveTranslationPackPath()
    {
        var configPath = Environment.GetEnvironmentVariable("KX_LANG_CONFIG");
        if (!string.IsNullOrWhiteSpace(configPath) && File.Exists(configPath))
        {
            return configPath;
        }

        var baseDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory;
        var encryptedPath = Path.Combine(baseDir, LangCrypto.PackFileName);
        if (File.Exists(encryptedPath))
        {
            return encryptedPath;
        }

        if (AllowPlaintextTranslations())
        {
            var plainPath = Path.Combine(baseDir, "ui_translations.json");
            if (File.Exists(plainPath))
            {
                return plainPath;
            }
        }

        return configPath;
    }

    private static bool AllowPlaintextTranslations() =>
        string.Equals(Environment.GetEnvironmentVariable("KX_LANG_DEV"), "1", StringComparison.Ordinal);

    private static string StripMnemonics(string text) => text.Replace("&", string.Empty);

    private static string RestoreMnemonic(string original, string translated)
    {
        var amp = original.IndexOf('&');
        if (amp < 0 || amp >= original.Length - 1 || translated.Contains('&'))
        {
            return translated;
        }

        var keyChar = char.ToLowerInvariant(original[amp + 1]);
        for (var i = 0; i < translated.Length; i++)
        {
            if (char.ToLowerInvariant(translated[i]) == keyChar)
            {
                return translated.Insert(i, "&");
            }
        }

        return translated.Length > 0 ? "&" + translated : translated;
    }
}
