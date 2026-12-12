using HandsomeJack.Army;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// The EXP Loader's lights and particles, following Borderlands 2's instance-data switches on it:
    ///   Switch_EyeGlow    1 patrolling, 2 running, 3 primed (red, flickering);
    ///   Switch_PowerCore  the chest core lights and pulses once it primes (Anim_LoaderEXP_SelfDestructLegs: Signal_Suicide at
    ///                     0.75 speed, Ak_Play_Mon_EXP_Loader_Suicide_Start, then the Suicide_Loop beeping);
    ///   Switch_Arcs1/2, Switch_ShockRing   lightning all over it and shock rings off it in the last moment before it blows
    ///                     (Anim_LoaderEXP_Explode, Ak_Play_Mon_EXP_Loader_Suicide_PreCharge);
    ///   on death (DeathDef_LoaderEXP): Switch_BodyRemove takes the whole upper body away in the blast, Switch_TorsoFire and
    ///                     Switch_FlameTorch leave the hips burning, and the legs stagger and fold on their own
    ///                     (AnimRandom_DeathLegs: Death_Legs_var1/var2), with sparks spitting from the stump.
    /// Everything here is visual and runs on every client; the explosion's damage is server-side (GameHooks).
    /// </summary>
    public class HJExpLoaderFx : MonoBehaviour
    {
        private CharacterBody body;
        private Transform model, eye, torso, hips;
        private Light eyeLight, coreLight;
        private SpriteRenderer eyeGlow, coreGlow;
        private HJArcs arcs;
        private LineRenderer[] rings;
        private AudioSource loop;
        private bool primed, charging, dead, built;
        private float chargeAt, deathAt, sparkTimer;
        private ParticleSystem stumpFire;

        private void Awake() => body = GetComponent<CharacterBody>();

        private float Size() => Mathf.Max(0.3f, transform.localScale.x * (model ? model.localScale.x : 1f));

        private void Build()
        {
            if (built) return;
            var ml = GetComponent<ModelLocator>();
            if (!ml || !ml.modelTransform) return;
            built = true;
            model = ml.modelTransform;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Eye") eye = t;
                else if (t.name == "Torso") torso = t;
                else if (t.name == "Hips") hips = t;
            }
            if (eye)
            {
                eyeLight = eye.gameObject.AddComponent<Light>();
                eyeLight.type = LightType.Point; eyeLight.range = 3f; eyeLight.intensity = 1f; eyeLight.color = new Color(1f, 0.5f, 0.1f);
                eyeGlow = HJMoonshotFx.Glow(eye, "Moonshot_Huge", new Color(1f, 0.45f, 0.1f, 0.8f), 0.3f);
            }
            if (torso)
            {
                var core = new GameObject("PowerCore").transform;
                core.SetParent(torso, false);
                core.localPosition = Vector3.zero;
                coreLight = core.gameObject.AddComponent<Light>();
                coreLight.type = LightType.Point; coreLight.range = 4f; coreLight.color = new Color(1f, 0.15f, 0.05f); coreLight.enabled = false;
                coreGlow = HJMoonshotFx.Glow(core, "Moonshot_Huge", new Color(1f, 0.2f, 0.05f, 0.9f), 0.6f);
                coreGlow.enabled = false;
            }
            arcs = model.gameObject.AddComponent<HJArcs>();
            arcs.anchors = new[] { torso, eye, Find("L_Hand"), Find("R_Hand"), Find("L_Knee"), Find("R_Knee"), hips };
            arcs.count = 5; arcs.reach = 0.6f; arcs.width = 0.035f; arcs.color = new Color(0.6f, 0.85f, 1f);
        }

        private Transform Find(string n)
        {
            if (!model) return null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        /// <summary>Every client: Signal_Suicide. The eye goes red, the core lights up and the beeping starts.</summary>
        public void Prime()
        {
            Build();
            if (primed || dead) return;
            primed = true;
            if (coreLight) coreLight.enabled = true;
            if (coreGlow) coreGlow.enabled = true;
            HJSounds.PlayOr("Mon_EXP_Loader_Suicide_Start", gameObject, "Play_commando_M2_grenade_beep");
            HJSounds.Play("Mon_EXP_Loader_Suicide_Transform", transform, 0.7f);
            HJSounds.Stop(ref loop);
            loop = HJSounds.Loop("Mon_EXP_Loader_Suicide_Loop", transform, 0.7f);
            if (arcs) arcs.burstUntil = Time.time + 0.6f;
        }

        /// <summary>Every client: the last moment (Anim_LoaderEXP_Explode). Lightning all over it and shock rings.</summary>
        public void Charge()
        {
            Build();
            if (dead) return;
            if (!primed) Prime();
            charging = true;
            chargeAt = Time.time;
            HJSounds.Play("Mon_EXP_Loader_Suicide_PreCharge", transform, 1f);
            if (arcs) { arcs.count = 7; arcs.active = true; }
            if (rings == null)
            {
                rings = new LineRenderer[3];
                for (int i = 0; i < rings.Length; i++) rings[i] = HJLoaderFx.Line(transform, "ShockRing" + i, new Color(0.6f, 0.85f, 1f), 0.06f, 25);
            }
        }

        private void Update()
        {
            if (!body) return;
            Build();
            if (!built) return;
            var hc = body.healthComponent;
            if (!dead && hc && !hc.alive) OnDeath();
            if (dead) { DeathUpdate(); return; }

            // Eye: orange walking, brighter running, red and flickering once primed.
            if (eyeLight)
            {
                bool running = body.isSprinting;
                Color c = primed ? new Color(1f, 0.08f, 0.04f) : new Color(1f, 0.5f, 0.1f);
                float k = primed ? 2.2f + Mathf.PerlinNoise(Time.time * 18f, 0f) * 1.5f : (running ? 1.6f : 1f);
                eyeLight.color = c; eyeLight.intensity = k;
                if (eyeGlow) { var g = c; g.a = 0.85f; eyeGlow.color = g; eyeGlow.transform.localScale = Vector3.one * 0.3f * (primed ? 1.4f : 1f); }
            }
            if (primed)
            {
                // The core beats faster the closer it gets to going off.
                float rate = charging ? 14f : 5f;
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * rate);
                if (coreLight) coreLight.intensity = 1.5f + beat * 3.5f;
                if (coreGlow) coreGlow.transform.localScale = Vector3.one * (0.45f + beat * 0.35f) * (charging ? 1.6f : 1f);
                if ((sparkTimer -= Time.deltaTime) <= 0f && torso)
                {
                    sparkTimer = charging ? 0.06f : Random.Range(0.25f, 0.6f);
                    var fx = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
                    if (fx) EffectManager.SpawnEffect(fx, new EffectData { origin = torso.position + Random.insideUnitSphere * 0.4f * Size(), scale = 0.6f, rotation = Random.rotation }, false);
                }
            }
            if (charging && rings != null)
            {
                float since = Time.time - chargeAt;
                var center = body.footPosition + Vector3.up * 0.15f;
                for (int i = 0; i < rings.Length; i++)
                {
                    var lr = rings[i];
                    if (!lr) continue;
                    float t = Mathf.Repeat(since * 2.5f + i / (float)rings.Length, 1f);
                    float r = Mathf.Lerp(0.3f, 3.2f, t) * Size();
                    for (int p = 0; p < lr.positionCount; p++)
                    {
                        float a = p / (float)(lr.positionCount - 1) * Mathf.PI * 2f;
                        lr.SetPosition(p, center + new Vector3(Mathf.Cos(a) * r, Random.Range(-0.05f, 0.05f), Mathf.Sin(a) * r));
                    }
                    var col = new Color(0.6f, 0.85f, 1f, 1f - t);
                    lr.startColor = lr.endColor = col;
                }
            }
        }

        /// <summary>The blast takes the upper body; the legs stagger on alone with the hips on fire.</summary>
        private void OnDeath()
        {
            dead = true;
            deathAt = Time.time;
            HJSounds.Stop(ref loop);
            if (arcs) { arcs.active = false; arcs.count = 3; arcs.anchors = new[] { hips, Find("L_Thigh"), Find("R_Thigh") }; arcs.burstUntil = Time.time + 1.5f; }
            if (rings != null) foreach (var r in rings) if (r) r.enabled = false;
            if (eyeLight) eyeLight.enabled = false;
            if (eyeGlow) eyeGlow.enabled = false;
            if (coreLight) coreLight.enabled = false;
            if (coreGlow) coreGlow.enabled = false;
            if (torso) torso.localScale = Vector3.one * 0.0001f;   // Switch_BodyRemove: the torso, arms and eye are gone
            HJSounds.Play("Mon_EXP_Loader_Breakdown", transform, 0.6f);
            if (hips) stumpFire = MakeStumpFire(hips);
        }

        private void DeathUpdate()
        {
            float since = Time.time - deathAt;
            if (since < 3.5f && hips && (sparkTimer -= Time.deltaTime) <= 0f)
            {
                sparkTimer = Random.Range(0.08f, 0.3f) * (1f + since);
                var fx = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
                if (fx) EffectManager.SpawnEffect(fx, new EffectData { origin = hips.position + Vector3.up * 0.2f * Size(), scale = 0.8f, rotation = Random.rotation }, false);
                if (Random.value < 0.2f) HJSounds.Play("Mon_Loader_Damage_Spark", hips.position, 0.4f);
            }
            if (stumpFire && since > 4f)
            {
                var em = stumpFire.emission; em.enabled = false;
            }
        }

        /// <summary>Switch_TorsoFire / Switch_FlameTorch: flames licking up off the hips, from Borderlands 2's fire texture.</summary>
        private ParticleSystem MakeStumpFire(Transform at)
        {
            var go = new GameObject("StumpFire");
            go.transform.SetParent(at, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float s = Size();
            var main = ps.main;
            main.duration = 1f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f * s, 2.6f * s);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f * s, 0.8f * s);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.3f, 0.05f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.2f;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 28f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 18f; shape.radius = 0.2f * s;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 0.5f), new GradientColorKey(new Color(0.3f, 0.08f, 0.02f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) }
            };
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.3f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = HJMoonshotFx.Mat("Moonshot_Fire");
            if (m) r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.range = 3.5f * s; light.intensity = 2f; light.color = new Color(1f, 0.5f, 0.15f);
            ps.Play();
            return ps;
        }

        private void OnDestroy() => HJSounds.Stop(ref loop);
    }
}
