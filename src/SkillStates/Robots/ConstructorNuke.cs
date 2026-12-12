using System.Collections;
using HandsomeJack.Army;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.CharacterAI;
using RoR2.Projectile;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// The nuke's flight (server): climbs straight up for 3 s, to roughly 70 m, then turns over and dives onto the
    /// Constructor's target (or the nearest enemy to it), homing all the way down.
    /// </summary>
    public class HJNukeFlight : MonoBehaviour
    {
        private const float RiseTime = 3f, TopSpeed = 36f, TurnRate = 100f;
        private Rigidbody rb;
        private float age;
        private CharacterBody target;
        private Vector3 fallbackPoint;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
            if (rb) rb.useGravity = false;
            var pc = GetComponent<ProjectileController>();
            var owner = pc ? pc.owner : null;
            var ownerBody = owner ? owner.GetComponent<CharacterBody>() : null;
            fallbackPoint = (ownerBody ? ownerBody.footPosition + ownerBody.transform.forward * 30f : transform.position);
            if (ownerBody && ownerBody.master)
            {
                var ai = ownerBody.master.GetComponent<BaseAI>();
                var go = ai && ai.currentEnemy != null ? ai.currentEnemy.gameObject : null;
                target = go ? go.GetComponent<CharacterBody>() : null;
            }
        }

        private CharacterBody FindTarget()
        {
            var pc = GetComponent<ProjectileController>();
            var team = pc && pc.teamFilter ? pc.teamFilter.teamIndex : TeamIndex.Player;
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(team),
                searchOrigin = fallbackPoint,
                maxDistanceFilter = 200f,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = false,
                filterByDistinctEntity = true
            };
            search.RefreshCandidates();
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults()))
                if (hb && hb.healthComponent && hb.healthComponent.alive) return hb.healthComponent.body;
            return null;
        }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !rb) return;
            age += Time.fixedDeltaTime;
            float speed = Mathf.Min(TopSpeed, 8f + age * 14f);
            Vector3 dir;
            if (age < RiseTime) dir = Vector3.up;
            else
            {
                if (!target || !target.healthComponent || !target.healthComponent.alive) target = FindTarget();
                var aimAt = target ? target.corePosition : fallbackPoint;
                var want = (aimAt - transform.position).normalized;
                dir = Vector3.RotateTowards(rb.velocity.sqrMagnitude > 0.1f ? rb.velocity.normalized : Vector3.up, want,
                    TurnRate * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);
            }
            rb.velocity = dir * speed;
            transform.rotation = Util.QuaternionSafeLookRotation(dir);
        }
    }

    /// <summary>The nuke's look: Borderlands 2's own ConstructorBotMissile model at five times its size (about 7 m),
    /// with a long fiery exhaust trail and an orange glow.</summary>
    public class HJNukeGhost : MonoBehaviour
    {
        public const float Scale = 5f;
        private static Material trailMaterial;

        public static GameObject MakePrefab()
        {
            var temp = new GameObject("HJConstructorNukeGhost");
            temp.AddComponent<ProjectileGhostController>();
            temp.AddComponent<HJNukeGhost>();
            var prefab = R2API.PrefabAPI.InstantiateClone(temp, "HJConstructorNukeGhost", false);
            Object.Destroy(temp);
            return prefab;
        }

        private void Start()
        {
            var model = RuntimeModels.Instantiate("mdlHJConstructorNuke", transform);
            if (model)
            {
                model.transform.localPosition = Vector3.back * 0.7f * Scale;   // centred on the projectile
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // the model's nose is +Y
                model.transform.localScale = Vector3.one * Scale;
            }
            else HandsomeJackPlugin.Log.LogWarning("mdlHJConstructorNuke isn't installed; the nuke has only its trail.");

            // Exhaust trail from the tail.
            var tail = new GameObject("Exhaust");
            tail.transform.SetParent(transform, false);
            tail.transform.localPosition = Vector3.back * 0.75f * Scale;
            var trail = tail.AddComponent<TrailRenderer>();
            trail.time = 1.6f;
            trail.minVertexDistance = 0.3f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1.8f), new Keyframe(0.3f, 2.6f), new Keyframe(1f, 0f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.25f), new GradientColorKey(new Color(0.25f, 0.22f, 0.2f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) }
            };
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.sharedMaterial = TrailMaterial();

            var glow = tail.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 18f; glow.intensity = 6f; glow.color = new Color(1f, 0.55f, 0.2f);
        }

        private static Material TrailMaterial()
        {
            if (trailMaterial) return trailMaterial;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader) trailMaterial = new Material(shader);
            return trailMaterial;
        }
    }

    /// <summary>
    /// The nuke going off, on every client. Borderlands 2's nuke uses Cascade particle systems that can't run in Unity,
    /// so this is built from the game's big explosion effects, with Borderlands 2's Nuke_Explode sound:
    /// a white flash, a meteor-sized impact, a ring of blasts racing outward, a column rising into a mushroom cap,
    /// a dust shockwave and heavy camera shake.
    /// </summary>
    public class HJNukeBlast : MonoBehaviour
    {
        private static GameObject omni, meteor, dust;
        private static bool loaded;

        private void OnDestroy()
        {
            if (!gameObject.scene.isLoaded) return;   // stage unloading, not an explosion
            Load();
            var host = new GameObject("HJNukeBlast");
            host.transform.position = transform.position;
            host.AddComponent<Runner>();
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            omni = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFX");
            meteor = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/ImpactEffects/MeteorStrikeImpact");
            dust = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/ImpactEffects/PodGroundImpact");
        }

        private static void Fx(GameObject prefab, Vector3 at, float scale)
        {
            if (!prefab) return;
            EffectManager.SpawnEffect(prefab, new EffectData { origin = at, scale = scale, rotation = Quaternion.identity }, false);
        }

        private class Runner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                var o = transform.position;
                // Flash
                var light = gameObject.AddComponent<Light>();
                light.type = LightType.Point; light.range = 140f; light.intensity = 40f; light.color = new Color(1f, 0.85f, 0.6f);
                // Shake
                var shake = gameObject.AddComponent<ShakeEmitter>();
                shake.shakeOnStart = true; shake.duration = 2f; shake.radius = 150f; shake.amplitudeTimeDecay = true;
                shake.wave = new Wave { amplitude = 3f, frequency = 22f, cycleOffset = 0f };
                HJSounds.Play("Mon_Constructor_Nuke_Explode", o, 1f);
                HJSounds.Play("Wep_Missile_Explode", o, 1f);

                Fx(meteor, o, 20f);
                Fx(omni, o, 45f);
                Fx(dust, o, 10f);

                float t = 0f;
                int ring = 0, column = 0, cap = 0;
                while (t < 3.2f)
                {
                    t += Time.deltaTime;
                    light.intensity = Mathf.Lerp(40f, 0f, t / 2.2f);
                    // Ring of blasts racing outward
                    while (ring < 12 && t >= ring * 0.06f)
                    {
                        float a = ring * 30f + Random.Range(-10f, 10f), r = Mathf.Lerp(6f, 16f, ring / 11f);
                        Fx(omni, o + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r + Vector3.up, Random.Range(10f, 16f));
                        ring++;
                    }
                    // Rising column
                    while (column < 7 && t >= 0.25f + column * 0.18f)
                    {
                        Fx(omni, o + Vector3.up * (4f + column * 4.5f) + Random.insideUnitSphere * 2f, 18f - column);
                        column++;
                    }
                    // Mushroom cap
                    while (column >= 7 && cap < 10 && t >= 1.6f + cap * 0.08f)
                    {
                        float a = cap * 36f;
                        Fx(omni, o + Vector3.up * 34f + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Random.Range(6f, 11f), Random.Range(14f, 20f));
                        cap++;
                    }
                    yield return null;
                }
                Destroy(gameObject, 0.5f);
            }
        }
    }
}
