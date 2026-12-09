using System.Collections.Generic;
using HandsomeJack.Runtime;
using UnityEngine;

namespace HandsomeJack.Modules
{
    /// <summary>
    /// Body portrait icons (character select, ally health bars, kill feed), loaded from icon_*.png in the plugin folder.
    /// The set is original emblem art: one badge style, a colour and symbol per robot type, and a gold monogram for Jack.
    /// </summary>
    internal static class JackIcons
    {
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string name)
        {
            if (cache.TryGetValue(name, out var t)) return t;
            var path = PluginFiles.Find("icon_" + name + ".png");
            t = null;
            if (path != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "icon_" + name, wrapMode = TextureWrapMode.Clamp };
                if (!ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(path), true)) t = null;
            }
            if (!t) HandsomeJackPlugin.Log.LogWarning("Icon icon_" + name + ".png isn't installed; keeping the default portrait.");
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
