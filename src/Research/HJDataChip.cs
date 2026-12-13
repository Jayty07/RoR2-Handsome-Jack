using HandsomeJack.Components;
using HandsomeJack.UI;
using R2API;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Research
{
    /// <summary>
    /// A Hyperion data chip: dropped by enemies that Jack or his robots kill. It pops out of the body, settles above the
    /// ground, and flies to the nearest player (any survivor) who comes within 10 m. Whoever picks it up, every Jack in the
    /// lobby gets 1 Research Point. Gone after 90 s.
    /// The motion runs on every machine (seeded by the object's network id so they agree); only the server collects.
    /// </summary>
    public class HJDataChip : MonoBehaviour
    {
        public static GameObject Prefab;
        public const float Reach = 10f, Lifetime = 90f;

        private Vector3 velocity;
        private float age, speed, groundY = float.NaN, seed;
        private Transform sprite;
        private Light glow;
        private CharacterBody target;
        private bool collected;

        public static void Init()
        {
            var tmp = new GameObject("HJDataChip");
            tmp.AddComponent<NetworkIdentity>();
            tmp.AddComponent<HJDataChip>();
            Prefab = PrefabAPI.InstantiateClone(tmp, "HJDataChip", true);
            Object.DestroyImmediate(tmp);
            ContentAddition.AddNetworkedObject(Prefab);
        }

        /// <summary>Server: drop some chips at a spot.</summary>
        public static void Drop(Vector3 at, int count)
        {
            if (!NetworkServer.active || !Prefab) return;
            for (int i = 0; i < count; i++)
                NetworkServer.Spawn(Object.Instantiate(Prefab, at + Vector3.up * 0.5f, Quaternion.identity));
        }

        private void Start()
        {
            var id = GetComponent<NetworkIdentity>();
            var rng = new System.Random(id ? (int)id.netId.Value : 1);
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            velocity = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (2f + (float)rng.NextDouble() * 3f) + Vector3.up * (6f + (float)rng.NextDouble() * 3f);
            seed = (float)rng.NextDouble() * 10f;

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "Chip";
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 0.55f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = ChipMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sprite = go.transform;

            var l = new GameObject("Glow");
            l.transform.SetParent(transform, false);
            glow = l.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.8f, 0.25f);
            glow.range = 2.5f;
            glow.intensity = 2f;
            glow.shadows = LightShadows.None;
        }

        private static Material chipMaterial;
        private static Material ChipMaterial
        {
            get
            {
                if (!chipMaterial) chipMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = RDArt.Tex("chip") };
                return chipMaterial;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            var p = transform.position;

            if (!target || !target.healthComponent || !target.healthComponent.alive) target = age > 0.6f ? NearestPlayer(p, Reach) : null;
            if (target)
            {
                speed = Mathf.Min(speed + 40f * dt, 30f);
                var to = target.corePosition - p;
                float d = to.magnitude;
                p += to / Mathf.Max(d, 0.001f) * Mathf.Min(speed * dt, d);
                if (d < 1.2f && NetworkServer.active && !collected) Collect(target);
            }
            else
            {
                speed = 0f;
                if (float.IsNaN(groundY) || velocity.sqrMagnitude > 0.01f)
                {
                    velocity += Physics.gravity * dt;
                    var next = p + velocity * dt;
                    if (velocity.y < 0f && Physics.Raycast(p, Vector3.down, out var hit, Mathf.Max(0.7f, -velocity.y * dt + 0.7f), LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                    {
                        groundY = hit.point.y;
                        velocity = Vector3.zero;
                        next.y = groundY + 0.6f;
                    }
                    p = next;
                    if (age > 4f && float.IsNaN(groundY)) { groundY = p.y - 0.6f; velocity = Vector3.zero; }   // fell off the world: just float
                }
                else p.y = groundY + 0.6f + Mathf.Sin((age + seed) * 3f) * 0.12f;
            }
            transform.position = p;

            if (sprite)
            {
                var cam = Camera.main;
                if (cam) sprite.rotation = Quaternion.LookRotation(sprite.position - cam.transform.position) * Quaternion.Euler(0f, 0f, Mathf.Sin((age + seed) * 2f) * 12f);
                float fade = Mathf.Clamp01((Lifetime - age) / 3f);
                sprite.localScale = Vector3.one * 0.55f * (0.6f + 0.4f * fade) * (1f + 0.08f * Mathf.Sin((age + seed) * 6f));
            }
            if (glow) glow.intensity = 1.6f + Mathf.Sin((age + seed) * 5f) * 0.5f;

            if (NetworkServer.active && age > Lifetime && !collected) NetworkServer.Destroy(gameObject);
        }

        /// <summary>Server: picked up (by anyone): every Jack in the lobby gets a point.</summary>
        private void Collect(CharacterBody by)
        {
            collected = true;
            foreach (var jack in HJResearch.Jacks()) HJResearch.ServerAddRP(jack, 1);
            NetworkServer.Destroy(gameObject);
        }

        private void OnDestroy()
        {
            // Picked up (not timed out): the digistruct zip, on every machine.
            if (age < Lifetime && target && (target.corePosition - transform.position).sqrMagnitude < 9f)
                Runtime.HJSounds.Play("FX_Digistruct_Shot", transform.position, 0.45f, 1.6f);
        }

        private static CharacterBody NearestPlayer(Vector3 p, float range)
        {
            CharacterBody best = null;
            float bestD = range * range;
            foreach (var pc in PlayerCharacterMasterController.instances)
            {
                var b = pc && pc.master ? pc.master.GetBody() : null;
                if (!b || !b.healthComponent || !b.healthComponent.alive) continue;
                float d = (b.corePosition - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }
    }
}
