using System.Collections.Generic;
using HandsomeJack.Runtime;
using UnityEngine;

namespace HandsomeJack.Modules
{
    /// <summary>
    /// Optional custom body portraits (character select, ally health bars, kill feed). Drop a square PNG named
    /// portrait_&lt;Name&gt;.png into the plugin folder (portrait_HandsomeJack.png, portrait_GunLoader.png, portrait_Saturn.png ...)
    /// to use it; without one the body keeps its default portrait.
    /// </summary>
    internal static class JackIcons
    {
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string name)
        {
            if (cache.TryGetValue(name, out var t)) return t;
            var path = PluginFiles.Find("portrait_" + name + ".png");
            t = null;
            if (path != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "portrait_" + name, wrapMode = TextureWrapMode.Clamp };
                if (!ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(path), true)) t = null;
            }
            cache[name] = t;
            return t;
        }

        /// <summary>Sets a body's portrait if its icon is installed.</summary>
        public static void Apply(GameObject body, string name)
        {
            var cb = body ? body.GetComponent<RoR2.CharacterBody>() : null;
            var icon = Get(name);
            if (cb && icon) cb.portraitIcon = icon;
        }
    }
}
