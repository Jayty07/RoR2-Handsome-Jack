using System.Collections.Generic;
using System.IO;
using HandsomeJack.Runtime;
using UnityEngine;

namespace HandsomeJack.UI
{
    /// <summary>
    /// Art and type for the R&amp;D screen and the loader wheel: the rd_*.png kit shipped next to the plugin (ink-outlined,
    /// cel-shaded frames and glyphs), drawn with Unity's immediate-mode GUI on a 1920x1080 virtual canvas.
    /// Headers use Impact (the condensed comic face Borderlands' menus are close to), body text Arial; both are
    /// Windows system fonts, with fallbacks.
    /// </summary>
    internal static class RDArt
    {
        public static readonly Color Yellow = new Color(1f, 0.78f, 0.17f);
        public static readonly Color Ink = new Color(0.047f, 0.047f, 0.055f);
        public static readonly Color Steel = new Color(0.086f, 0.106f, 0.13f);
        public static readonly Color Grey = new Color(0.55f, 0.58f, 0.62f);
        public static readonly Color Paper = new Color(0.93f, 0.93f, 0.9f);
        public static readonly Color Red = new Color(1f, 0.35f, 0.25f);

        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static Texture2D white;
        private static Font display, body;
        private static readonly Dictionary<string, GUIStyle> slices = new Dictionary<string, GUIStyle>();
        private static readonly Dictionary<int, GUIStyle> textStyles = new Dictionary<int, GUIStyle>();

        public static Texture2D White
        {
            get
            {
                if (!white)
                {
                    white = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    white.Apply();
                }
                return white;
            }
        }

        /// <summary>rd_&lt;name&gt;.png from the plugin folder (white if it's missing).</summary>
        public static Texture2D Tex(string name, bool repeat = false)
        {
            if (textures.TryGetValue(name, out var t)) return t ? t : White;
            var path = PluginFiles.Find("rd_" + name + ".png");
            if (path != null)
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (ImageConversion.LoadImage(t, File.ReadAllBytes(path), false))
                {
                    t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    t.filterMode = FilterMode.Trilinear;
                    t.anisoLevel = 2;
                }
                else t = null;
            }
            textures[name] = t;
            return t ? t : White;
        }

        public static Texture2D Icon(string name) => Tex("icon_" + name);

        public static Font Display
        {
            get
            {
                if (!display) display = Font.CreateDynamicFontFromOSFont(new[] { "Impact", "Haettenschweiler", "Arial Black", "Arial" }, 32);
                return display;
            }
        }

        public static Font Body
        {
            get
            {
                if (!body) body = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Helvetica", "Liberation Sans" }, 20);
                return body;
            }
        }

        public static GUIStyle Style(int size, bool header = true, TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false, bool bold = false)
        {
            int key = size * 1000 + (header ? 1 : 0) * 100 + (int)anchor * 4 + (wrap ? 2 : 0) + (bold ? 1 : 0);
            if (textStyles.TryGetValue(key, out var s) && s.font) return s;
            s = new GUIStyle
            {
                font = header ? Display : Body,
                fontSize = size,
                alignment = anchor,
                wordWrap = wrap,
                richText = true,
                clipping = TextClipping.Overflow,
                fontStyle = bold && !header ? FontStyle.Bold : FontStyle.Normal
            };
            s.normal.textColor = Color.white;
            textStyles[key] = s;
            return s;
        }

        /// <summary>A 9-sliced frame. Border is in texture pixels and drawn at the same size.</summary>
        public static void Frame(Rect r, string tex, int border, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var key = tex + border;
            if (!slices.TryGetValue(key, out var st) || !st.normal.background)
            {
                st = new GUIStyle { border = new RectOffset(border, border, border, border) };
                st.normal.background = Tex(tex);
                slices[key] = st;
            }
            var old = GUI.color;
            GUI.color = old * tint;
            st.Draw(r, false, false, false, false);
            GUI.color = old;
        }

        public static void Image(Rect r, Texture t, Color tint, ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (Event.current.type != EventType.Repaint || !t) return;
            var old = GUI.color;
            GUI.color = old * tint;
            GUI.DrawTexture(r, t, mode, true);
            GUI.color = old;
        }

        public static void Fill(Rect r, Color c) => Image(r, White, c);

        /// <summary>A repeating texture across a rect, at its own pixel size times scale.</summary>
        public static void Tile(Rect r, Texture t, float scale, Color tint, Vector2 scroll = default)
        {
            if (Event.current.type != EventType.Repaint || !t) return;
            var old = GUI.color;
            GUI.color = old * tint;
            var uv = new Rect(scroll.x, scroll.y, r.width / (t.width * scale), r.height / (t.height * scale));
            GUI.DrawTextureWithTexCoords(r, t, uv, true);
            GUI.color = old;
        }

        /// <summary>Comic lettering: the text with a thick ink outline (and a drop shadow) under it.</summary>
        public static void Text(Rect r, string s, GUIStyle st, Color c, float outline = 2f, float shadow = 3f)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            var old = st.normal.textColor;
            var plain = StripTags(s);
            if (shadow > 0f)
            {
                st.normal.textColor = new Color(0f, 0f, 0f, 0.55f * c.a);
                Label(new Rect(r.x + shadow, r.y + shadow, r.width, r.height), plain, st);
            }
            if (outline > 0f)
            {
                st.normal.textColor = new Color(Ink.r, Ink.g, Ink.b, c.a);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    Label(new Rect(r.x + Mathf.Cos(a) * outline, r.y + Mathf.Sin(a) * outline, r.width, r.height), plain, st);
                }
            }
            st.normal.textColor = c;
            Label(r, s, st);
            st.normal.textColor = old;
        }

        /// <summary>Plain text, no outline (body copy).</summary>
        public static void Plain(Rect r, string s, GUIStyle st, Color c)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            var old = st.normal.textColor;
            st.normal.textColor = c;
            Label(r, s, st);
            st.normal.textColor = old;
        }

        /// <summary>
        /// GUI.Label, but sharp at any resolution: with the canvas matrix (a plain scale) in effect, text would be
        /// rasterised at the virtual size and then stretched, so draw it unscaled at the real pixel size instead.
        /// </summary>
        private static void Label(Rect r, string s, GUIStyle st)
        {
            var m = GUI.matrix;
            float sc = m.m00;
            if (Mathf.Abs(sc - 1f) < 0.01f || Mathf.Abs(m.m01) > 1e-4f || Mathf.Abs(m.m10) > 1e-4f)
            {
                GUI.Label(r, s, st);
                return;
            }
            int size = st.fontSize;
            GUI.matrix = Matrix4x4.TRS(new Vector3(m.m03, m.m13, 0f), Quaternion.identity, Vector3.one);
            st.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * sc));
            GUI.Label(new Rect(r.x * sc, r.y * sc, r.width * sc, r.height * sc), s, st);
            st.fontSize = size;
            GUI.matrix = m;
        }

        private static string StripTags(string s)
        {
            if (s.IndexOf('<') < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            bool tag = false;
            foreach (var ch in s)
            {
                if (ch == '<') tag = true;
                else if (ch == '>') tag = false;
                else if (!tag) sb.Append(ch);
            }
            return sb.ToString();
        }

        public static float Width(string s, GUIStyle st) => st.CalcSize(new GUIContent(s)).x;

        /// <summary>A thick ink line with a coloured core, axis-aligned (the tree's connectors).</summary>
        public static void Wire(Vector2 a, Vector2 b, Color core, float width = 6f, float ink = 4f)
        {
            Seg(a, b, width + ink * 2f, Ink);
            Seg(a, b, width, core);
        }

        private static void Seg(Vector2 a, Vector2 b, float w, Color c)
        {
            float h = w * 0.5f;
            var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - h, Mathf.Min(a.y, b.y) - h, Mathf.Max(a.x, b.x) + h, Mathf.Max(a.y, b.y) + h);
            Fill(r, c);
        }

        /// <summary>The GUI matrix that maps a 1920x1080 canvas onto the screen (letterboxed), and its inverse scale.</summary>
        public static Matrix4x4 Canvas(out float scale, out Vector2 offset)
        {
            scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            offset = new Vector2((Screen.width - 1920f * scale) * 0.5f, (Screen.height - 1080f * scale) * 0.5f);
            return Matrix4x4.TRS(new Vector3(offset.x, offset.y, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));
        }
    }
}
