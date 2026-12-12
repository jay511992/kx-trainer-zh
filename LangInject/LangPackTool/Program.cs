if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: LangPackTool <input> <output>");
    return 1;
}

var inputPath = Path.GetFullPath(args[0]);
var outputPath = Path.GetFullPath(args[1]);

if (!File.Exists(inputPath))
{
    Console.Error.WriteLine($"Missing input file: {inputPath}");
    return 1;
}

var inputBytes = File.ReadAllBytes(inputPath);
if (inputPath.EndsWith(".kxl", StringComparison.OrdinalIgnoreCase) ||
    inputPath.EndsWith(".kxj", StringComparison.OrdinalIgnoreCase))
{
    var decrypted = LangCrypto.Decrypt(inputBytes);
    if (decrypted == null || decrypted.Length == 0)
    {
        Console.Error.WriteLine($"Failed to decrypt: {inputPath}");
        return 1;
    }

    if (string.Equals(outputPath, "NUL", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(outputPath, "/dev/null", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine($"Decrypted {inputPath} ({decrypted.Length} bytes)");
        return 0;
    }

    File.WriteAllBytes(outputPath, decrypted);
    Console.WriteLine($"Decrypted {inputPath} -> {outputPath} ({decrypted.Length} bytes)");
    return 0;
}

var encrypted = LangCrypto.Encrypt(inputBytes);
File.WriteAllBytes(outputPath, encrypted);
Console.WriteLine($"Encrypted {inputPath} -> {outputPath} ({encrypted.Length} bytes)");
return 0;
