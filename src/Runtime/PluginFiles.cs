using System;
using System.Collections.Generic;
using System.IO;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Finds the mod's model and sound files anywhere under its plugin folder. r2modman can flatten a package's
    /// subfolders on install, so files are looked up by name rather than by their path inside the zip.
    /// </summary>
    internal static class PluginFiles
    {
        private static Dictionary<string, string> byName;
        public static string Root { get; private set; }

        public static void Init(string pluginDllPath)
        {
            if (byName != null) return;
            Root = Path.GetDirectoryName(pluginDllPath) ?? "";
            byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var f in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
                {
                    var name = Path.GetFileName(f);
                    if (!byName.ContainsKey(name)) byName[name] = f;
                }
            }
            catch (Exception e) { HandsomeJackPlugin.Log.LogWarning("Couldn't list the plugin folder: " + e.Message); }
        }

        /// <summary>Full path of a file by name (or by a relative path like "robots/x.ogg"), or null.</summary>
        public static string Find(string nameOrRelative)
        {
            if (string.IsNullOrEmpty(nameOrRelative) || byName == null) return null;
            var direct = Path.Combine(Root, nameOrRelative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(direct)) return direct;
            return byName.TryGetValue(Path.GetFileName(nameOrRelative), out var p) ? p : null;
        }

        public static IEnumerable<string> WithExtension(string ext)
        {
            if (byName == null) yield break;
            foreach (var p in byName.Values)
                if (p.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) yield return p;
        }
    }
}
