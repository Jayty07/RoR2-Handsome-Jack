using System.Collections.Generic;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace HandsomeJack.UI
{
    /// <summary>
    /// Stills of the loaders for the R&amp;D screen and the loader wheel, rendered in game from the models installed with
    /// the mod. Each still is posed from the model's own idle animation, rendered twice (over black and over white) to
    /// recover a clean alpha, then inked comic-style: a thick black outline around the silhouette, ink lines on hard
    /// edges inside it, flat cel bands for the shading, and halftone dots in the shadows.
    /// Rendered on demand, one per frame, and kept for the session.
    /// </summary>
    internal static class RDSnapshot
    {
        private class Job { public string key; public RobotType[] types; public int height; public float yaw; }

        private static readonly Dictionary<string, Texture2D> done = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Job> queued = new Dictionary<string, Job>();
        private static readonly Queue<Job> queue = new Queue<Job>();
        private static readonly Vector3 Stage = new Vector3(0f, 9000f, 0f);

        /// <summary>The still for this key, or null while it waits its turn (or if the models aren't installed).</summary>
        public static Texture2D Get(string key, RobotType[] types, int height, float yaw = 28f)
        {
            if (done.TryGetValue(key, out var t)) return t;
            if (!queued.ContainsKey(key))
            {
                var job = new Job { key = key, types = types, height = height, yaw = yaw };
                queued[key] = job;
                queue.Enqueue(job);
            }
            return null;
        }

        public static bool Busy => queue.Count > 0;

        /// <summary>Render the next waiting still. Call once a frame while a screen that wants them is open.</summary>
        public static void Pump()
        {
            if (queue.Count == 0) return;
            var job = queue.Dequeue();
            Texture2D tex = null;
            try { tex = Render(job.types, job.height, job.yaw); }
            catch (System.Exception e) { HandsomeJackPlugin.Log.LogWarning("R&D: couldn't render " + job.key + ": " + e.Message); }
            done[job.key] = tex;
        }

        public static string ModelName(RobotType t) => "mdlHJ" + t;

        private static Texture2D Render(RobotType[] types, int height, float yaw)
        {
            var root = new GameObject("HJSnapshotRig");
            root.SetActive(false);
            root.transform.position = Stage;
            var models = new List<GameObject>();
            float x = 0f;
            foreach (var type in types)
            {
                var name = ModelName(type);
                if (!RuntimeModels.Has(name)) continue;
                // a pivot to turn and place it by, so the model's own root transform (scale, axes) is left alone
                var pivot = new GameObject("Pivot");
                pivot.transform.SetParent(root.transform, false);
                var go = RuntimeModels.Instantiate(name, pivot.transform);
                if (!go) { Object.Destroy(pivot); continue; }
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                foreach (var b in go.GetComponentsInChildren<Behaviour>(true)) b.enabled = false;
                Pose(go, RuntimeModels.Get(name));
                pivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                models.Add(pivot);
            }
            if (models.Count == 0) { Object.Destroy(root); return null; }
            root.SetActive(true);

            // Line several models up side by side; the middle one (the biggest, by convention) steps forward.
            x = 0f;
            for (int i = 0; i < models.Count; i++)
            {
                var go = models[i];
                var b = Measure(go);
                float span = Mathf.Max(b.size.x, b.size.z) * 0.85f;
                var p = go.transform.position;
                bool middle = models.Count == 3 && i == 1;
                go.transform.position = new Vector3(Stage.x + x + span * 0.5f - (b.center.x - p.x), Stage.y, Stage.z + (middle ? 0.35f * span : 0f));
                x += span;
            }
            var all = new Bounds();
            bool first = true;
            foreach (var m in models)
            {
                var b = Measure(m);
                if (first) { all = b; first = false; } else all.Encapsulate(b);
            }

            float aspect = Mathf.Clamp(all.size.x / Mathf.Max(0.1f, all.size.y), 0.6f, 2.4f) * 1.08f;
            int h = height, w = Mathf.RoundToInt(height * aspect);
            const float fov = 24f;
            float halfH = all.extents.y * 1.12f, halfW = all.extents.x * 1.12f;
            float dist = Mathf.Max(halfH / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), halfW / (Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect)) + all.extents.z;

            var camGo = new GameObject("HJSnapshotCamera");
            camGo.transform.position = all.center + new Vector3(0f, all.extents.y * 0.08f, dist);
            camGo.transform.rotation = Quaternion.LookRotation(all.center - camGo.transform.position);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = fov;
            cam.nearClipPlane = Mathf.Max(0.05f, dist - all.extents.z * 3f - 1f);
            cam.farClipPlane = dist + all.extents.z * 3f + 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.renderingPath = RenderingPath.Forward;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.useOcclusionCulling = false;

            var key = MakeLight("Key", Quaternion.Euler(38f, 150f, 0f), new Color(1f, 0.96f, 0.9f), 1.35f);
            var rim = MakeLight("Rim", Quaternion.Euler(18f, -35f, 0f), new Color(1f, 0.8f, 0.3f), 1.8f);
            var fill = MakeLight("Fill", Quaternion.Euler(10f, 230f, 0f), new Color(0.55f, 0.7f, 1f), 0.45f);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            var msaa = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var flat = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = msaa;

            // Only our lights, flat ambient, no fog, for the length of the two renders.
            var sceneLights = new List<Light>();
            foreach (var l in Object.FindObjectsOfType<Light>())
                if (l && l.enabled && l != key && l != rim && l != fill) { l.enabled = false; sceneLights.Add(l); }
            var ambientMode = RenderSettings.ambientMode; var ambient = RenderSettings.ambientLight; var fog = RenderSettings.fog;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f);
            RenderSettings.fog = false;
            Color[] black, white;
            try
            {
                black = Shoot(cam, msaa, flat, new Color(0f, 0f, 0f, 0f));
                white = Shoot(cam, msaa, flat, new Color(1f, 1f, 1f, 0f));
            }
            finally
            {
                RenderSettings.ambientMode = ambientMode; RenderSettings.ambientLight = ambient; RenderSettings.fog = fog;
                foreach (var l in sceneLights) if (l) l.enabled = true;
                cam.targetTexture = null;
                msaa.Release(); flat.Release();
                Object.Destroy(msaa); Object.Destroy(flat);
                Object.Destroy(camGo); Object.Destroy(key.gameObject); Object.Destroy(rim.gameObject); Object.Destroy(fill.gameObject);
                Object.Destroy(root);
            }
            return Ink(black, white, w, h);
        }

        private static Light MakeLight(string name, Quaternion rot, Color c, float intensity)
        {
            var go = new GameObject("HJSnapshot" + name);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = c;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Color[] Shoot(Camera cam, RenderTexture msaa, RenderTexture flat, Color bg)
        {
            cam.backgroundColor = bg;
            cam.Render();
            Graphics.Blit(msaa, flat);
            var prev = RenderTexture.active;
            RenderTexture.active = flat;
            var t = new Texture2D(flat.width, flat.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, flat.width, flat.height), 0, 0, false);
            RenderTexture.active = prev;
            var px = t.GetPixels();
            Object.Destroy(t);
            return px;
        }

        /// <summary>The idle pose (a third of the way into the loop), straight from the model's own clip.</summary>
        private static void Pose(GameObject go, ModelLib lib)
        {
            if (lib == null) return;
            HJClip clip = null;
            foreach (var n in new[] { "Idle", "CombatIdle", "Hover", "IdleLoop" })
                if (lib.clips.TryGetValue(n, out clip)) break;
            if (clip == null || clip.bones == null || clip.frames <= 0) return;
            int f = Mathf.Clamp(clip.frames / 3, 0, clip.frames - 1);
            var tracks = new Dictionary<string, int>();
            for (int i = 0; i < clip.bones.Length; i++) if (clip.bones[i] != null) tracks[clip.bones[i]] = i;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t == go.transform || !tracks.TryGetValue(t.name, out int k)) continue;
                if (clip.rot != null && clip.rot[k] != null && f < clip.rot[k].Length) t.localRotation = clip.rot[k][f];
                if (clip.pos != null && clip.pos[k] != null && f < clip.pos[k].Length) t.localPosition = clip.pos[k][f];
            }
        }

        /// <summary>World bounds of a model as posed (skinned meshes baked, so the pose counts).</summary>
        private static Bounds Measure(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            var baked = new Mesh();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh) { smr.BakeMesh(baked); mesh = baked; }
                else if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); mesh = mf ? mf.sharedMesh : null; }
                if (!mesh) continue;
                var lb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var wp = r.transform.TransformPoint(corner);
                    if (!any) { b = new Bounds(wp, Vector3.zero); any = true; } else b.Encapsulate(wp);
                }
            }
            Object.Destroy(baked);
            return b;
        }

        /// <summary>Alpha from the black/white pair, then the comic treatment.</summary>
        private static Texture2D Ink(Color[] black, Color[] white, int w, int h)
        {
            int n = w * h;
            var col = new Color[n];
            var a = new float[n];
            var lum = new float[n];
            for (int i = 0; i < n; i++)
            {
                var b = black[i]; var wt = white[i];
                float alpha = 1f - ((wt.r - b.r) + (wt.g - b.g) + (wt.b - b.b)) / 3f;
                alpha = Mathf.Clamp01(alpha);
                a[i] = alpha;
                var c = alpha > 0.02f ? new Color(Mathf.Clamp01(b.r / alpha), Mathf.Clamp01(b.g / alpha), Mathf.Clamp01(b.b / alpha), 1f) : Color.clear;
                col[i] = c;
                lum[i] = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            }

            int radius = Mathf.Max(2, Mathf.RoundToInt(h / 150f));
            float[] grown = Grow(a, w, h, radius);
            int dot = Mathf.Max(4, h / 120);
            var outPx = new Color[n];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float alpha = a[i];
                    var c = col[i];
                    if (alpha > 0.02f)
                    {
                        // cel bands: pull each pixel's brightness toward one of four flat steps, keeping its hue
                        float l = Mathf.Max(lum[i], 0.001f);
                        float band = l < 0.14f ? 0.07f : l < 0.34f ? 0.24f : l < 0.62f ? 0.5f : 0.8f;
                        float k = Mathf.Lerp(1f, band / l, 0.55f);
                        c = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
                        // halftone in the shadows
                        if (l < 0.3f)
                        {
                            int cx = x % (dot * 2) - dot, cy = y % (dot * 2) - dot;
                            float rr = dot * 0.55f * (1f - l / 0.3f);
                            if (cx * cx + cy * cy < rr * rr) c *= 0.45f;
                        }
                        // ink on hard edges inside the silhouette
                        if (x > 0 && y > 0 && x < w - 1 && y < h - 1)
                        {
                            float gx = lum[i + 1] - lum[i - 1], gy = lum[i + w] - lum[i - w];
                            float da = Mathf.Abs(a[i + 1] - a[i - 1]) + Mathf.Abs(a[i + w] - a[i - w]);
                            float edge = Mathf.Sqrt(gx * gx + gy * gy);
                            if (edge > 0.22f && da < 0.5f) c = Color.Lerp(c, RDArt.Ink, Mathf.Clamp01((edge - 0.22f) * 4f));
                        }
                        c.a = 1f;
                    }
                    // the silhouette sits on its ink outline
                    float inkA = grown[i];
                    var ink = new Color(RDArt.Ink.r, RDArt.Ink.g, RDArt.Ink.b, inkA);
                    var o = new Color(
                        c.r * alpha + ink.r * (1f - alpha),
                        c.g * alpha + ink.g * (1f - alpha),
                        c.b * alpha + ink.b * (1f - alpha),
                        alpha + inkA * (1f - alpha));
                    outPx[i] = o;
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixels(outPx);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Alpha grown outward by r pixels (separable max, with a soft edge).</summary>
        private static float[] Grow(float[] a, int w, int h, int r)
        {
            var tmp = new float[a.Length];
            var outA = new float[a.Length];
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float m = 0f;
                    int x0 = Mathf.Max(0, x - r), x1 = Mathf.Min(w - 1, x + r);
                    for (int k = x0; k <= x1; k++) { float v = a[row + k]; if (v > m) m = v; }
                    tmp[row + x] = m;
                }
            }
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    float m = 0f;
                    int y0 = Mathf.Max(0, y - r), y1 = Mathf.Min(h - 1, y + r);
                    for (int k = y0; k <= y1; k++) { float v = tmp[k * w + x]; if (v > m) m = v; }
                    outA[y * w + x] = m;
                }
            }
            return outA;
        }
    }
}
