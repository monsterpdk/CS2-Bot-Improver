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
        ("csgo/bin/win64/server.dll", "C30C577958C46DACB8558A0187494E40AD1E1131B0B77EA561DE143E12A98026"),
        ("bin/win64/engine2.dll", "59DE55B55AB138F7A24E0338FDA0747626AC74ED43DD9C06EBC5893AE782BAC2"),
        ("bin/win64/networksystem.dll", "28ADF14BB098A31BC4B1810959BCB712CA9E68DFC3BA365E4C0FE68AFF0318A9"),
        ("bin/win64/tier0.dll", "5739DE6115CBE50C8D275EF2C83811A0F84339D3F7D0C019E0670A30D66B20D4"),
        ("bin/win64/schemasystem.dll", "0DBAE4D8936B3FB221E1738BA4B5D925205BA6DE076241730EF856A26AE8CC8C"),
    ];
}
