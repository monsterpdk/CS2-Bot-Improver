using System;
using System.IO;
using System.Security.Cryptography;

namespace Common;

internal static class GameBinaryCompatibility
{
    internal static bool TryValidate(string moduleDirectory, out string reason)
    {
        if (!OperatingSystem.IsWindows())
        {
            reason = "The audited game binaries are for Windows.";
            return false;
        }

        string gameDirectory = Path.GetFullPath(Path.Combine(moduleDirectory, "..", "..", "..", "..", ".."));
        foreach (var (relativePath, expectedHash) in AuditedFiles)
        {
            try
            {
                using var stream = File.OpenRead(Path.Combine(gameDirectory, relativePath));
                if (Convert.ToHexString(SHA256.HashData(stream)) == expectedHash)
                    continue;

                reason = $"Game binary differs from the audited version: {relativePath}";
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                reason = $"Cannot verify {relativePath}: {ex.Message}";
                return false;
            }
        }

        reason = string.Empty;
        return true;
    }

    private static readonly (string Path, string Hash)[] AuditedFiles =
    [
        ("csgo/bin/win64/server.dll", "8BF90948F94FF516A5CA6566D3365BAACA9815A0D64D8A9194BBDFD9D5532CFD"),
        ("bin/win64/engine2.dll", "8DB14AB85E412FC481B9F43C9CBA503ABB991BCA006FEC69A677C82BA5D31CB1"),
        ("bin/win64/networksystem.dll", "1359574FF1EDCFC038DDFF423F8D21E5C2F58DD3B762BC16A7334334D2C84DC6"),
        ("bin/win64/tier0.dll", "0BCD160DFA72D9F97FBF85095D59BAAD18FCA61F20D840E83A5BD9F7635D5C32"),
        ("bin/win64/schemasystem.dll", "D7869C7E7A4214F14B199E5C4F154C8AC15E8AAEA57942A5E5EDA1A859409E21"),
    ];
}
