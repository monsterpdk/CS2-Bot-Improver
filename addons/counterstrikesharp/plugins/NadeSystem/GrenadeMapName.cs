using System;
using System.Linq;

namespace NadeSystem;

internal static class GrenadeMapName
{
    public static string? Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var key = name.Trim().Replace('\\', '/').ToLowerInvariant();
        if (key.StartsWith("maps/")) key = key[5..];
        if (key.EndsWith(".vpk") || key.EndsWith(".bsp")) key = key[..^4];
        return key.Length > 0 && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            ? key
            : null;
    }

    public static string? Resolve(string? mapStartName, string? serverMapName)
    {
        var eventName = mapStartName?.Trim();
        if (string.IsNullOrEmpty(eventName) || eventName == "<empty>")
            return Normalize(serverMapName);
        return Normalize(eventName);
    }

    public static string? LineupMap(string? map, bool hasDirectRecords) =>
        !hasDirectRecords && map == "de_ancient_night" ? "de_ancient" : map;
}
