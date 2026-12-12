using System.Collections.Generic;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Army
{
    /// <summary>
    /// Effects for the ION and EXP Loaders, rebuilt for Unity from what Borderlands 2's data asks for (its Cascade particle
    /// systems can't run here):
    ///   ExpExplosion: Explosion_LoaderEXP_512 (Explosion_StraightUp_Part, Ak_Play_Mon_EXP_Loader_Suicide_Explode): a white
    ///                 flash, a fire column thrown straight up, a ground ring of fire and a shake.
    ///   ShieldHit:    a shot glancing off the ION Loader's bubble (Mat_Scorpio_Shield_Impact, Ak_Play_Wep_Soldier_Turret_Shield_Touch).
    ///   ShieldBreak:  the bubble collapsing (Part_Scorpio_Shield_Death).
    /// All three are networked effects, so every player sees them.
    /// </summary>
    public static class HJLoaderFx
    {
        public static GameObject ExpExplosion, ShieldHit, ShieldBreak, SurveyorFx;
        private static Material line;
        private static Mesh sphere;

        public static void Init()
        {
            ExpExplosion = MakeEffect<HJExpExplosionFx>("HJExpExplosion");
            ShieldHit = MakeEffect<HJIonShieldHitFx>("HJIonShieldHit");
            ShieldBreak = MakeEffect<HJIonShieldBreakFx>("HJIonShieldBreak");
            SurveyorFx = MakeEffect<Components.HJSurveyorFx>("HJSurveyorFx");
        }

        private static GameObject MakeEffect<T>(string name) where T : Component
        {
            var temp = new GameObject(name);
            temp.AddComponent<EffectComponent>();
            var vfx = temp.AddComponent<VFXAttributes>();
            vfx.vfxPriority = VFXAttributes.VFXPriority.Always;
            vfx.vfxIntensity = VFXAttributes.VFXIntensity.Medium;
            temp.AddComponent<T>();
            var prefab = R2API.PrefabAPI.InstantiateClone(temp, name, false);
            Object.Destroy(temp);
            R2API.ContentAddition.AddEffect(prefab);
            return prefab;
        }

        /// <summary>A plain additive material for electric arcs and rings.</summary>
        public static Material LineMat
        {
            get
            {
                if (line) return line;
                var shader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
                line = shader ? new Material(shader) { mainTexture = Texture2D.whiteTexture } : null;
                return line;
            }
        }

        private static Material hex;

        /// <summary>
        /// The bubble's hexagon pattern (FX_Shared_Tech Tex_Shield_Hex_Pattern_Diff, as Mat_Scorpio_Shield uses), tiling.
        /// Drawn translucent: the pattern's brightness becomes its opacity (bright hex edges, a faint film in the cells),
        /// tinted with <see cref="Tint"/>. Uses Sprites/Default, which every build ships and which honours vertex colour
        /// (the bubble fades its middle out with it for a rim glow).
        /// </summary>
        public static Material HexMat
        {
            get
            {
                if (hex) return hex;
                var shader = Shader.Find("Sprites/Default");
                if (!shader) return null;
                Texture2D tex = null;
                var path = PluginFiles.Find("IonShield_Hex.png");
                if (path != null)
                {
                    var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(src, System.IO.File.ReadAllBytes(path), false))
                    {
                        var px = src.GetPixels32();
                        for (int i = 0; i < px.Length; i++)
                        {
                            float l = (px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f) / 255f;
                            float a = Mathf.Clamp01(0.1f + Mathf.Pow(l, 1.4f) * 1.6f);
                            px[i] = new Color32(255, 255, 255, (byte)(a * 255f));
                        }
                        tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = "IonShield_Hex", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                        tex.SetPixels32(px); tex.Apply(true, true);
                    }
                    Object.Destroy(src);
                }
                hex = new Material(shader) { name = "matHJIonShield", mainTexture = tex ? tex : Texture2D.whiteTexture, renderQueue = 3100 };
                Tint(hex, new Color(0.3f, 0.75f, 1f, 0.6f));
                return hex;
            }
        }

        /// <summary>Sets a shield material's colour (Sprites/Default reads _Color; particle shaders _TintColor).</summary>
        public static void Tint(Material m, Color c)
        {
            if (!m) return;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        /// <summary>Unity's built-in sphere (radius 0.5).</summary>
        public static Mesh Sphere
        {
            get
            {
                if (sphere) return sphere;
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere = go.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(go);
                return sphere;
            }
        }

        public static LineRenderer Line(Transform parent, string name, Color color, float width, int points, bool world = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = world;
            lr.positionCount = points;
            lr.widthMultiplier = width;
            lr.startColor = lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 2;
            if (LineMat) lr.sharedMaterial = LineMat;
            return lr;
        }

        /// <summary>Server: the EXP Loader's explosion at <paramref name="at"/>.</summary>
        public static void SpawnExpExplosion(Vector3 at, float radius)
        {
            if (ExpExplosion) EffectManager.SpawnEffect(ExpExplosion, new EffectData { origin = at, scale = radius }, true);
        }
    }

    /// <summary>
    /// Flickering electric arcs between points on a robot (Borderlands 2's Switch_Arcs particle switches: the ION Loader's
    /// tesla coils while its shield is up, the EXP Loader's Arcs1/Arcs2 as it's about to blow). Purely visual.
    /// </summary>
    public class HJArcs : MonoBehaviour
    {
        public Transform[] anchors;
        public Color color = new Color(0.55f, 0.85f, 1f);
        public float reach = 0.6f, width = 0.035f;
        public int count = 3;
        public bool active;
        public float burstUntil;
        private LineRenderer[] lines;
        private float next;

        private void Start()
        {
            lines = new LineRenderer[count];
            for (int i = 0; i < count; i++)
            {
                lines[i] = HJLoaderFx.Line(transform, "Arc" + i, color, width, 7);
                lines[i].enabled = false;
            }
        }

        private void Update()
        {
            if (lines == null) return;
            bool on = active || Time.time < burstUntil;
            if (!on || anchors == null || anchors.Length == 0)
            {
                foreach (var l in lines) if (l) l.enabled = false;
                return;
            }
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.035f, 0.07f);
            float scale = Mathf.Max(0.3f, transform.lossyScale.x);
            foreach (var l in lines)
            {
                if (!l) continue;
                if (Random.value < 0.25f) { l.enabled = false; continue; }   // arcs crackle on and off
                var a = anchors[Random.Range(0, anchors.Length)];
                var b = anchors[Random.Range(0, anchors.Length)];
                if (!a || !b) { l.enabled = false; continue; }
                var p0 = a.position + Random.insideUnitSphere * 0.1f * scale;
                var p1 = (a == b ? a.position + Random.onUnitSphere * reach * scale : b.position) + Random.insideUnitSphere * 0.1f * scale;
                float jitter = Vector3.Distance(p0, p1) * 0.22f + 0.05f * scale;
                int n = l.positionCount;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1);
                    var p = Vector3.Lerp(p0, p1, t);
                    if (i > 0 && i < n - 1) p += Random.insideUnitSphere * jitter;
                    l.SetPosition(i, p);
                }
                l.widthMultiplier = width * scale * Random.Range(0.6f, 1.4f);
                var c = color; c.a = Random.Range(0.6f, 1f);
                l.startColor = l.endColor = c;
                l.enabled = true;
            }
        }

        private void OnDisable()
        {
            if (lines != null) foreach (var l in lines) if (l) l.enabled = false;
        }
    }

    /// <summary>The EXP Loader's explosion: Explosion_StraightUp_Part, a column of fire thrown straight up.</summary>
    public class HJExpExplosionFx : MonoBehaviour
    {
        private float radius, age;
        private SpriteRenderer flash, ring;
        private readonly List<(SpriteRenderer sr, Vector3 vel, float size)> column = new List<(SpriteRenderer, Vector3, float)>();
        private readonly List<(SpriteRenderer sr, Vector3 dir)> burst = new List<(SpriteRenderer, Vector3)>();
        private LineRenderer shock;
        private Light glow;

        private void Start()
        {
            var ec = GetComponent<EffectComponent>();
            radius = ec && ec.effectData != null && ec.effectData.scale > 0f ? ec.effectData.scale : 5.12f;
            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.identity;

            flash = HJMoonshotFx.Glow(transform, "Moonshot_Huge", new Color(1f, 0.95f, 0.85f), 2f);
            ring = HJMoonshotFx.Glow(transform, "Moonshot_Huge", new Color(1f, 0.55f, 0.2f), 1f, flat: true);
            ring.transform.localPosition = Vector3.down * 0.6f;
            // The column: fire puffs launched upward, fastest in the middle, spreading as they rise.
            for (int i = 0; i < 14; i++)
            {
                var sr = HJMoonshotFx.Glow(transform, "Moonshot_Fire", new Color(1f, 0.6f, 0.2f), 1f);
                var vel = Vector3.up * Random.Range(7f, 16f) + Random.insideUnitSphere * 2.2f;
                column.Add((sr, vel, Random.Range(1.6f, 3f)));
            }
            for (int i = 0; i < 8; i++)
            {
                var dir = Quaternion.Euler(0f, i * 45f + Random.Range(-15f, 15f), 0f) * Vector3.forward;
                var sr = HJMoonshotFx.Glow(transform, "Moonshot_Fire", new Color(1f, 0.5f, 0.15f), 1.8f);
                burst.Add((sr, (dir + Vector3.up * Random.Range(0.05f, 0.35f)).normalized));
            }
            shock = HJLoaderFx.Line(transform, "ShockRing", new Color(1f, 0.85f, 0.6f), 0.25f, 33);
            glow = gameObject.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = radius * 5f; glow.intensity = 10f; glow.color = new Color(1f, 0.65f, 0.3f);

            var omni = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFX");
            if (omni) Instantiate(omni, transform.position, Quaternion.identity).transform.localScale = Vector3.one * radius;
            HJSounds.Play("Mon_EXP_Loader_Suicide_Explode", transform.position, 1f);
            HJSounds.Play("Mon_Loader_Explosion", transform.position, 0.6f);
            var shake = gameObject.AddComponent<ShakeEmitter>();
            shake.duration = 0.45f; shake.radius = radius * 6f; shake.amplitudeTimeDecay = true;
            shake.wave = new Wave { amplitude = 0.6f, frequency = 25f };
            shake.shakeOnStart = true;
            Destroy(gameObject, 2.2f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float tf = Mathf.Clamp01(age / 0.35f);
            if (flash)
            {
                flash.transform.localScale = Vector3.one * Mathf.Lerp(2f, radius * 2.4f, Mathf.Sqrt(tf));
                flash.color = new Color(1f, 0.95f, 0.85f, 1f - tf);
            }
            float tr = Mathf.Clamp01(age / 0.7f);
            if (ring)
            {
                ring.transform.localScale = Vector3.one * Mathf.Lerp(1f, radius * 3f, Mathf.Sqrt(tr));
                ring.color = new Color(1f, 0.55f, 0.2f, 1f - tr);
            }
            if (shock)
            {
                float r = Mathf.Lerp(0.5f, radius * 1.3f, Mathf.Sqrt(Mathf.Clamp01(age / 0.4f)));
                for (int i = 0; i < shock.positionCount; i++)
                {
                    float a = i / (float)(shock.positionCount - 1) * Mathf.PI * 2f;
                    shock.SetPosition(i, transform.position + new Vector3(Mathf.Cos(a) * r, -0.5f, Mathf.Sin(a) * r));
                }
                var c = new Color(1f, 0.85f, 0.6f, Mathf.Clamp01(1f - age / 0.4f));
                shock.startColor = shock.endColor = c;
                if (age > 0.45f) shock.enabled = false;
            }
            float tc = Mathf.Clamp01(age / 1.6f);
            for (int i = 0; i < column.Count; i++)
            {
                var (sr, vel, size) = column[i];
                if (!sr) continue;
                var drag = Mathf.Exp(-age * 1.8f);
                sr.transform.localPosition = vel * (1f - drag) / 1.8f;
                sr.transform.localScale = Vector3.one * size * (0.6f + age * 1.6f);
                sr.color = new Color(1f, Mathf.Lerp(0.65f, 0.2f, tc), 0.2f * (1f - tc), 1f - tc);
            }
            float tb = Mathf.Clamp01(age / 0.8f);
            foreach (var (sr, dir) in burst)
            {
                if (!sr) continue;
                sr.transform.localPosition = dir * radius * Mathf.Sqrt(tb);
                sr.color = new Color(1f, Mathf.Lerp(0.55f, 0.2f, tb), 0.1f, 1f - tb);
            }
            if (glow) glow.intensity = Mathf.Lerp(10f, 0f, Mathf.Clamp01(age / 0.8f));
        }
    }

    /// <summary>A shot glancing off the ION Loader's bubble: a hexagon flash on its surface.</summary>
    public class HJIonShieldHitFx : MonoBehaviour
    {
        private float age;
        private MeshRenderer patch;
        private Material mat;

        private void Start()
        {
            var ec = GetComponent<EffectComponent>();
            float size = ec && ec.effectData != null && ec.effectData.scale > 0f ? ec.effectData.scale : 1.5f;
            var go = new GameObject("Patch");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = HJLoaderFx.Sphere;
            patch = go.AddComponent<MeshRenderer>();
            var src = HJLoaderFx.HexMat;
            if (src)
            {
                mat = new Material(src);
                mat.mainTextureScale = new Vector2(2f, 1f);
                patch.sharedMaterial = mat;
            }
            patch.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var flare = HJMoonshotFx.Glow(transform, "Moonshot_Huge", new Color(0.4f, 0.8f, 1f, 0.8f), size * 0.8f);
            Destroy(flare.gameObject, 0.15f);
            HJSounds.Play("Wep_Soldier_Turret_Shield_Touch", transform.position, 0.7f);
            Destroy(gameObject, 0.4f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (mat) HJLoaderFx.Tint(mat, new Color(0.3f, 0.75f, 1f, 0.7f * (1f - age / 0.4f)));
            if (patch) patch.transform.localScale *= 1f + Time.deltaTime * 0.8f;
        }

        private void OnDestroy() { if (mat) Destroy(mat); }
    }

    /// <summary>The ION Loader's bubble collapsing: it flares and bursts outward.</summary>
    public class HJIonShieldBreakFx : MonoBehaviour
    {
        private float age, radius;
        private MeshRenderer shell;
        private Material mat;
        private Light glow;

        private void Start()
        {
            var ec = GetComponent<EffectComponent>();
            radius = ec && ec.effectData != null && ec.effectData.scale > 0f ? ec.effectData.scale : 5.5f;
            transform.localScale = Vector3.one;
            var go = new GameObject("Shell");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = HJLoaderFx.Sphere;
            shell = go.AddComponent<MeshRenderer>();
            var src = HJLoaderFx.HexMat;
            if (src)
            {
                mat = new Material(src);
                mat.mainTextureScale = new Vector2(8f, 4f);
                shell.sharedMaterial = mat;
            }
            shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow = gameObject.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = radius * 3f; glow.intensity = 6f; glow.color = new Color(0.4f, 0.8f, 1f);
            HJSounds.Play("Wep_Soldier_Turret_Shield_Touch", transform.position, 1f);
            HJSounds.Play("Mon_Loader_Damage_Critical", transform.position, 0.8f);
            Destroy(gameObject, 0.6f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / 0.5f);
            if (shell) shell.transform.localScale = Vector3.one * radius * 2f * (1f + 0.35f * t);
            if (mat) HJLoaderFx.Tint(mat, new Color(0.5f, 0.85f, 1f, 0.8f * (1f - t)));
            if (glow) glow.intensity = 6f * (1f - t);
        }

        private void OnDestroy() { if (mat) Destroy(mat); }
    }
}
