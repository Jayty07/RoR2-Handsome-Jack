using System.Collections.Generic;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Army
{
    /// <summary>
    /// Borderlands 2's moonshot, rebuilt for Unity. Borderlands 2 draws it with Unreal Cascade particle systems
    /// (FX_Fast_Travel: Fast_Travel_Super_Impact_Part), which can't run here, so the effects are built from the same
    /// FX_Fast_Travel textures (Moonshot_Fire, Moonshot_Huge, Moonshot_Trail_Dif) and the same Map_DamTop_MoonShot sounds:
    ///   launch: MoonShot_Start, with MoonShot_Dist far overhead;
    ///   fall:   a white-hot head and fire streak dropping steeply out of the sky, accelerating, MoonShot_Whoosh as it
    ///           passes, MoonShot_AirBreak just before it hits;
    ///   impact: a white flash, a fire burst and a ground shockwave (the landing robot plays MoonShot_Imp_Ground);
    ///   after:  the robot glows red-hot and cools over 10 s (GD_CoordinatedEffects.MoonShot_Standard, p_EmissiveScale).
    /// The fall and impact are networked effects, so everyone sees them.
    /// </summary>
    public static class HJMoonshotFx
    {
        public static GameObject Fall, Impact;
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static void Init()
        {
            Fall = MakeEffect<HJMoonshotFall>("HJMoonshotFall");
            Impact = MakeEffect<HJMoonshotImpact>("HJMoonshotImpact");
        }

        private static GameObject MakeEffect<T>(string name) where T : Component
        {
            var temp = new GameObject(name);
            temp.AddComponent<EffectComponent>();
            var vfx = temp.AddComponent<VFXAttributes>();
            vfx.vfxPriority = VFXAttributes.VFXPriority.Always;
            vfx.vfxIntensity = VFXAttributes.VFXIntensity.High;
            temp.AddComponent<T>();
            var prefab = R2API.PrefabAPI.InstantiateClone(temp, name, false);
            Object.Destroy(temp);
            R2API.ContentAddition.AddEffect(prefab);
            return prefab;
        }

        /// <summary>Server: the falling streak from <paramref name="sky"/> to <paramref name="ground"/> over <paramref name="duration"/> s.</summary>
        public static void SpawnFall(Vector3 ground, Vector3 sky, float duration)
        {
            if (Fall) EffectManager.SpawnEffect(Fall, new EffectData { origin = ground, start = sky, genericFloat = duration }, true);
        }

        /// <summary>Server: the landing flash, fire burst and shockwave.</summary>
        public static void SpawnImpact(Vector3 ground, float radius)
        {
            if (Impact) EffectManager.SpawnEffect(Impact, new EffectData { origin = ground, scale = radius }, true);
        }

        private static Texture2D Tex(string name)
        {
            var path = PluginFiles.Find(name + ".png");
            if (path == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            return ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(path), false) ? t : null;
        }

        public static Material Mat(string name)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            var tex = Tex(name);
            var shader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            m = shader ? new Material(shader) { mainTexture = tex } : null;
            mats[name] = m;
            return m;
        }

        public static Sprite Sprite(string name)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            var m = Mat(name);
            var tex = m ? m.mainTexture as Texture2D : null;
            s = tex ? UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width) : null;
            sprites[name] = s;
            return s;
        }

        /// <summary>A camera-facing (or flat, if <paramref name="flat"/>) glow sprite one metre across before scaling.</summary>
        public static SpriteRenderer Glow(Transform parent, string tex, Color color, float size, bool flat = false)
        {
            var go = new GameObject(tex);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite(tex);
            var m = Mat(tex);
            if (m) sr.sharedMaterial = m;
            sr.color = color;
            go.transform.localScale = Vector3.one * size;
            if (flat) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            else go.AddComponent<HJBillboard>();
            return sr;
        }
    }

    /// <summary>Turns a sprite to face the camera every frame.</summary>
    public class HJBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, cam.transform.up);
        }
    }

    /// <summary>The fall: a white-hot head with a fire halo and a long burning trail, dropping steeply and speeding up.</summary>
    public class HJMoonshotFall : MonoBehaviour
    {
        private Vector3 sky, ground;
        private float duration, age;
        private bool whoosh, airBreak, landed;
        private Transform head;
        private SpriteRenderer core, fire;
        private Light glow;

        private void Start()
        {
            var ec = GetComponent<EffectComponent>();
            var data = ec ? ec.effectData : null;
            ground = data != null ? data.origin : transform.position;
            sky = data != null && data.start != Vector3.zero ? data.start : ground + Vector3.up * 150f;
            duration = data != null && data.genericFloat > 0.1f ? data.genericFloat : 1.8f;

            head = new GameObject("Head").transform;
            head.SetParent(transform, false);
            head.position = sky;
            core = HJMoonshotFx.Glow(head, "Moonshot_Huge", new Color(1f, 0.95f, 0.85f), 4.5f);
            fire = HJMoonshotFx.Glow(head, "Moonshot_Fire", new Color(1f, 0.5f, 0.15f), 9f);

            var trail = head.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.7f;
            trail.minVertexDistance = 0.5f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 3.5f), new Keyframe(1f, 0f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.9f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 0.35f), new GradientColorKey(new Color(0.5f, 0.12f, 0.05f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) }
            };
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tm = HJMoonshotFx.Mat("Moonshot_Trail_Dif");
            if (tm) trail.sharedMaterial = tm;

            glow = head.gameObject.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 35f; glow.intensity = 5f; glow.color = new Color(1f, 0.55f, 0.2f);

            HJSounds.Play("Map_DamTop_MoonShot_Start", ground, 0.9f);
            HJSounds.Play("Map_DamTop_MoonShot_Dist", Vector3.Lerp(ground, sky, 0.5f), 0.8f);
        }

        private void Update()
        {
            if (head == null) return;
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            head.position = Vector3.Lerp(sky, ground, t * t * (1.6f - 0.6f * t));   // accelerating fall
            if (!whoosh && age >= duration - 0.9f) { whoosh = true; HJSounds.Play("Map_DamTop_MoonShot_Whoosh", head, 1f); }
            if (!airBreak && age >= duration - 0.35f) { airBreak = true; HJSounds.Play("Map_DamTop_MoonShot_AirBreak", ground, 1f); }
            float flicker = 0.9f + 0.1f * Mathf.Sin(Time.time * 50f);
            if (fire) fire.transform.localScale = Vector3.one * 9f * flicker;
            if (!landed && t >= 1f)
            {
                landed = true;
                if (core) core.enabled = false;
                if (fire) fire.enabled = false;
                if (glow) glow.enabled = false;
                Destroy(gameObject, 1f);   // let the trail burn out
            }
        }
    }

    /// <summary>The landing: a white flash, a fire burst thrown outward, a ground shockwave and a light flash.</summary>
    public class HJMoonshotImpact : MonoBehaviour
    {
        private float radius, age;
        private SpriteRenderer flash, ring;
        private readonly List<(SpriteRenderer sr, Vector3 dir)> burst = new List<(SpriteRenderer, Vector3)>();
        private Light light;

        private void Start()
        {
            var ec = GetComponent<EffectComponent>();
            radius = ec && ec.effectData != null && ec.effectData.scale > 0f ? ec.effectData.scale : 6f;
            transform.localScale = Vector3.one;
            flash = HJMoonshotFx.Glow(transform, "Moonshot_Huge", new Color(1f, 0.97f, 0.9f), 3f);
            flash.transform.localPosition = Vector3.up * 1.5f;
            ring = HJMoonshotFx.Glow(transform, "Moonshot_Huge", new Color(1f, 0.6f, 0.25f), 2f, flat: true);
            ring.transform.localPosition = Vector3.up * 0.15f;
            for (int i = 0; i < 10; i++)
            {
                var dir = Quaternion.Euler(0f, i * 36f + Random.Range(-12f, 12f), 0f) * Vector3.forward;
                dir = (dir + Vector3.up * Random.Range(0.3f, 1.1f)).normalized;
                var sr = HJMoonshotFx.Glow(transform, "Moonshot_Fire", new Color(1f, 0.55f, 0.2f), Random.Range(2.5f, 4f));
                sr.transform.localPosition = Vector3.up;
                burst.Add((sr, dir));
            }
            light = gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.range = radius * 6f; light.intensity = 12f; light.color = new Color(1f, 0.8f, 0.55f);
            Destroy(gameObject, 1.4f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / 0.6f);
            if (flash)
            {
                flash.transform.localScale = Vector3.one * Mathf.Lerp(3f, radius * 2.6f, Mathf.Sqrt(t));
                flash.color = new Color(1f, 0.97f, 0.9f, 1f - t);
            }
            float tr = Mathf.Clamp01(age / 0.8f);
            if (ring)
            {
                ring.transform.localScale = Vector3.one * Mathf.Lerp(2f, radius * 4f, Mathf.Sqrt(tr));
                ring.color = new Color(1f, 0.6f, 0.25f, 1f - tr);
            }
            float tb = Mathf.Clamp01(age / 1.1f);
            foreach (var (sr, dir) in burst)
            {
                if (!sr) continue;
                sr.transform.localPosition = Vector3.up + dir * radius * 1.6f * Mathf.Sqrt(tb) + Vector3.down * 2f * tb * tb;
                sr.color = new Color(1f, Mathf.Lerp(0.6f, 0.25f, tb), 0.2f * (1f - tb), 1f - tb);
            }
            if (light) light.intensity = Mathf.Lerp(12f, 0f, Mathf.Clamp01(age / 0.9f));
        }
    }

    /// <summary>
    /// Borderlands 2's MoonShot_Standard coordinated effect: a robot that's just been moonshot glows red-hot
    /// (p_EmissiveScale red) and cools to nothing over 10 s. Runs on every client.
    /// </summary>
    public class HJMoonshotGlow : MonoBehaviour
    {
        private const float Duration = 10f;
        private CharacterModel model;
        private Material[] originals, hot;
        private float age;

        private void Start()
        {
            var ml = GetComponent<ModelLocator>();
            model = ml && ml.modelTransform ? ml.modelTransform.GetComponent<CharacterModel>() : null;
            if (!model || model.baseRendererInfos == null) { Destroy(this); return; }
            var infos = model.baseRendererInfos;
            originals = new Material[infos.Length]; hot = new Material[infos.Length];
            for (int i = 0; i < infos.Length; i++)
            {
                originals[i] = infos[i].defaultMaterial;
                if (!originals[i]) continue;
                hot[i] = new Material(originals[i]);
                infos[i].defaultMaterial = hot[i];
            }
            Apply(1f);
        }

        private void Apply(float heat)
        {
            foreach (var m in hot)
            {
                if (!m) continue;
                if (m.HasProperty("_EmColor")) m.SetColor("_EmColor", new Color(1f, 0.12f, 0.02f) * heat);
                if (m.HasProperty("_EmPower")) m.SetFloat("_EmPower", 4f * heat);
                if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.12f, 0.02f) * 3f * heat); }
            }
        }

        private void Update()
        {
            if (hot == null) return;
            age += Time.deltaTime;
            Apply(Mathf.Clamp01(1f - age / Duration));
            if (age >= Duration) Restore();
        }

        private void Restore()
        {
            if (model && model.baseRendererInfos != null && originals != null)
                for (int i = 0; i < model.baseRendererInfos.Length && i < originals.Length; i++)
                    if (originals[i]) model.baseRendererInfos[i].defaultMaterial = originals[i];
            if (hot != null) foreach (var m in hot) if (m) Destroy(m);
            hot = null;
            Destroy(this);
        }

        private void OnDestroy()
        {
            if (hot != null) Restore();
        }
    }
}
