using System.Security.Cryptography;

internal static class LangCrypto
{
    internal const string PackFileName = "ui_translations.kxl";
    internal const string WebJsFileName = "main-shell-aleAq-qb.js";
    internal const string WebKxjFileName = "main-shell-aleAq-qb.kxj";
    private static ReadOnlySpan<byte> Magic => "KXL1"u8;

    internal static byte[] Encrypt(byte[] plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = LangSecrets.MasterKey;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor();
        var cipher = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);

        var output = new byte[Magic.Length + aes.IV.Length + cipher.Length];
        Magic.CopyTo(output);
        aes.IV.CopyTo(output.AsSpan(Magic.Length));
        cipher.CopyTo(output.AsSpan(Magic.Length + aes.IV.Length));
        return output;
    }

    internal static byte[]? Decrypt(byte[] payload)
    {
        if (payload.Length <= Magic.Length + 16)
        {
            return null;
        }

        if (!payload.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            return null;
        }

        try
        {
            using var aes = Aes.Create();
            aes.Key = LangSecrets.MasterKey;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.IV = payload.AsSpan(Magic.Length, 16).ToArray();

            var cipherOffset = Magic.Length + aes.IV.Length;
            var cipherLength = payload.Length - cipherOffset;
            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(payload, cipherOffset, cipherLength);
        }
        catch
        {
            return null;
        }
    }
}
