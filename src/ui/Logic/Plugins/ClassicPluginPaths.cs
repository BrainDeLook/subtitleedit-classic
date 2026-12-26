using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Nikse.SubtitleEdit.Logic.Plugins;

internal static class ClassicPluginPaths
{
    public static string SafeFolderName(string name, string fallback)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string((name ?? string.Empty).Select(c => invalid.Contains(c) || c == '/' || c == '\\' ? '_' : c).ToArray()).Trim(' ', '.');
        return safe.Length > 0 ? safe : fallback;
    }

    public static string ResolveInside(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
        {
            return null;
        }

        try
        {
            var path = Path.GetFullPath(Path.Combine(root, relative));
            return IsInside(root, path) ? path : null;
        }
        catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is NotSupportedException || ex is UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static bool IsInside(string root, string path)
    {
        var boundary = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!full.StartsWith(boundary + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (var item = full; !item.Equals(boundary, StringComparison.OrdinalIgnoreCase); item = Path.GetDirectoryName(item))
        {
            if (IsLink(item))
            {
                return false;
            }
        }

        return true;
    }

    public static IEnumerable<string> EnumerateManifests(string root)
    {
        if (!Directory.Exists(root)) yield break;
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            var manifest = Path.Combine(folder, PluginConstants.ManifestFileName);
            if (File.Exists(manifest) && !IsLink(manifest)) yield return manifest;
            foreach (var child in Directory.EnumerateDirectories(folder))
            {
                if (!Path.GetFileName(child).StartsWith(ClassicPluginCatalog.TemporaryFolderPrefix, StringComparison.OrdinalIgnoreCase) && !IsLink(child))
                    pending.Push(child);
            }
        }
    }

    private static bool IsLink(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }
}
