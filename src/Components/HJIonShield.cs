using System.Collections.Generic;
using System.Reflection;
using HandsomeJack.Army;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.Orbs;
using RoR2.Projectile;
using UnityEngine;
using UnityEngine.Networking;
using HandsomeJack.Research;

namespace HandsomeJack.Components
{
    /// <summary>
    /// The ION Loader's "system link" bubble, as Borderlands 2 builds it (GD_LoaderION.Shield.ShieldObjectDefinition):
    ///   * a sphere about 5.5 m across the loader (Smesh_Sphere_PerPoly at scale 2.5 x 4.426) drawn with Mat_Scorpio_Shield's
    ///     hexagon pattern, raised by Anim_LoaderION_Start and dropped by Anim_LoaderION_Stop;
    ///   * shots from outside glance off it (Ak_Play_Wep_Soldier_Turret_Shield_Touch) while friendly fire and anyone walking
    ///     pass through (DoNotBlockWeaponFireFromFriendlies, bDoNotBlockPawns). Enemy projectiles that reach it are stopped;
    ///     hits on anything inside from an attacker outside are turned away. Splash that goes off inside still lands;
    ///   * enemies who come inside get a stream of lightning from the loader's pack (the ION weapon's shock beam,
    ///     Part_ION_ShockBeam with Ak_Play_Mon_Loader_ION_Bolt_Start/Stop);
    ///   * it collapses early if it soaks too much (Borderlands 2: big hits or a knockback drop it).
    /// Visuals run on every client from the state that raises it; blocking, zapping and breaking are server-side.
    /// </summary>
    public class HJIonShield : MonoBehaviour
    {
        public const float BaseRadius = 5.5f, ZapInterval = 0.3f, ZapCoefficient = 0.5f, SoakFraction = 0.6f;

        // R&D: Wide Field (radius), Capacitors (soak), Arc Chain (bounces), Linked Network (healing inside).
        // Looked up twice a second, not on every use (the bubble asks for its radius many times a tick).
        private float radius = BaseRadius, soakFraction = SoakFraction, nextResearch;
        private float Radius { get { RefreshResearch(); return radius; } }
        private float Soak { get { RefreshResearch(); return soakFraction; } }
        private void RefreshResearch()
        {
            if (Time.time < nextResearch) return;
            nextResearch = Time.time + 0.5f;
            radius = HJResearch.Has(body, Node.IonWide) ? 7f : BaseRadius;
            soakFraction = HJResearch.Has(body, Node.IonCapacitors) ? 0.9f : SoakFraction;
        }
        private static readonly Collider[] overlap = new Collider[64];
        private float healTimer;
        public static readonly List<HJIonShield> Active = new List<HJIonShield>();

        private CharacterBody body;
        private HJArcs arcs;
        private Transform bubble;
        private Mesh rimMesh;
        private Vector3[] rimNormals;
        private Color32[] rimColors;
        private Material mat;
        private Light glow;
        private AudioSource hum;
        private float raisedAt, zapTimer, soak, hitFxTimer, visual;
        private readonly HashSet<int> insiders = new HashSet<int>();

        public bool Up { get; private set; }
        public bool Broken { get; private set; }
        public Vector3 Center { get; private set; }
        public TeamIndex Team => body && body.teamComponent ? body.teamComponent.teamIndex : TeamIndex.None;

        private void Awake() => body = GetComponent<CharacterBody>();

        private Transform Bone(string n)
        {
            var ml = GetComponent<ModelLocator>();
            if (!ml || !ml.modelTransform) return null;
            foreach (var t in ml.modelTransform.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        private void EnsureArcs()
        {
            if (arcs) return;
            var ml = GetComponent<ModelLocator>();
            if (!ml || !ml.modelTransform) return;
            arcs = ml.modelTransform.gameObject.AddComponent<HJArcs>();
            arcs.anchors = new[] { Bone("L_Hand"), Bone("R_Hand"), Bone("L_Shoulder"), Bone("R_Shoulder"), Bone("Torso") };
            arcs.count = 4; arcs.reach = 0.7f; arcs.width = 0.04f;
        }

        /// <summary>Every client: the tesla coils start arcing as it spins up (Switch_Arcs).</summary>
        public void SpinUp()
        {
            EnsureArcs();
            if (arcs) arcs.active = true;
        }

        /// <summary>Every client: the bubble goes up around the loader.</summary>
        public void Raise()
        {
            if (Up) return;
            Up = true; Broken = false; soak = 0f; raisedAt = Time.time;
            Center = (body ? body.footPosition : transform.position) + Vector3.up * 1.2f * Size();
            insiders.Clear();
            if (!Active.Contains(this)) Active.Add(this);
            SpinUp();

            if (!bubble)
            {
                var go = new GameObject("IonShieldBubble");
                bubble = go.transform;
                // Its own copy of the sphere so each bubble can fade its middle (vertex alpha) for a rim glow.
                rimMesh = Instantiate(HJLoaderFx.Sphere);
                rimNormals = rimMesh.normals;
                rimColors = new Color32[rimNormals.Length];
                go.AddComponent<MeshFilter>().sharedMesh = rimMesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (HJLoaderFx.HexMat) { mat = new Material(HJLoaderFx.HexMat); mat.mainTextureScale = new Vector2(10f, 5f); mr.sharedMaterial = mat; }
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                glow = go.AddComponent<Light>();
                glow.type = LightType.Point; glow.color = new Color(0.35f, 0.75f, 1f); glow.range = Radius * 2.5f;
            }
            bubble.gameObject.SetActive(true);
            bubble.position = Center;
            visual = 0f;
            HJSounds.Play("Wep_Soldier_Turret_Shield_Touch", Center, 0.8f);
            HJSounds.Stop(ref hum);
            hum = HJSounds.Loop("Mon_Loader_ION_Bolt_Start", transform, 0.35f);   // LoopingIonBoltAudio
        }

        /// <summary>Every client: the bubble comes down (the loop ended, the loader was interrupted, or it broke).</summary>
        public void Lower()
        {
            Up = false;
            Active.Remove(this);
            if (arcs) arcs.active = false;
            if (bubble) bubble.gameObject.SetActive(false);
            HJSounds.Stop(ref hum);
            if (body) HJSounds.Play("Mon_Loader_ION_Bolt_Stop", body.corePosition, 0.6f);
        }

        private float Size() => Mathf.Max(0.5f, transform.localScale.x);

        public bool Contains(Vector3 p, float margin = 0f) => (p - Center).sqrMagnitude <= (Radius + margin) * (Radius + margin);

        /// <summary>Server: a blocked hit. Flashes where it struck the bubble and wears the bubble down.</summary>
        public void Absorb(float damage, Vector3 from)
        {
            if (!NetworkServer.active || !Up || Broken) return;
            soak += damage;
            if (hitFxTimer <= 0f && HJLoaderFx.ShieldHit)
            {
                hitFxTimer = 0.1f;
                var dir = (from - Center).normalized;
                EffectManager.SpawnEffect(HJLoaderFx.ShieldHit, new EffectData { origin = Center + dir * Radius, scale = 1.6f, rotation = Quaternion.LookRotation(dir) }, true);
            }
            float max = body ? body.maxHealth * Soak : 200f;
            if (soak >= max) Break();
        }

        /// <summary>Server: the bubble collapses. The loader's system-link state sees Broken and winds down.</summary>
        public void Break()
        {
            if (!NetworkServer.active || Broken) return;
            Broken = true;
            if (HJLoaderFx.ShieldBreak) EffectManager.SpawnEffect(HJLoaderFx.ShieldBreak, new EffectData { origin = Center, scale = Radius }, true);
        }

        private void Update()
        {
            if (!Up || !bubble) return;
            visual = Mathf.MoveTowards(visual, 1f, Time.deltaTime / 0.35f);
            float pop = visual < 1f ? Mathf.Sin(visual * Mathf.PI) * 0.08f : 0f;   // a little overshoot as it snaps up
            float wobble = 1f + 0.012f * Mathf.Sin(Time.time * 7f);
            bubble.localScale = Vector3.one * Radius * 2f * (visual * wobble + pop);
            bubble.position = Center;
            if (mat)
            {
                mat.mainTextureOffset = new Vector2(Time.time * 0.03f, Time.time * 0.015f);
                float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0.3f);
                HJLoaderFx.Tint(mat, new Color(0.3f, 0.75f, 1f, 0.75f * flicker * visual));
            }
            Rim();
            if (glow) glow.intensity = 1.5f * visual;
        }

        /// <summary>Fresnel by hand: faces seen edge-on are opaque, faces seen head-on nearly clear (as Mat_Scorpio_Shield).</summary>
        private void Rim()
        {
            var cam = Camera.main;
            if (!cam || rimMesh == null) return;
            var eye = cam.transform.position;
            float r = bubble.localScale.x * 0.5f;
            for (int i = 0; i < rimNormals.Length; i++)
            {
                var n = rimNormals[i];
                var to = eye - (Center + n * r);
                float d = Mathf.Abs(Vector3.Dot(n, to.normalized));
                float a = 0.12f + 0.88f * Mathf.Pow(1f - d, 2.2f);
                rimColors[i] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            rimMesh.colors32 = rimColors;
        }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !Up || Broken) return;
            if (!body || !body.healthComponent || !body.healthComponent.alive) { Break(); return; }
            hitFxTimer -= Time.fixedDeltaTime;
            StopProjectiles();
            if ((zapTimer -= Time.fixedDeltaTime) <= 0f)
            {
                zapTimer = ZapInterval;
                Zap();
            }
            if ((healTimer -= Time.fixedDeltaTime) <= 0f)
            {
                healTimer = 0.5f;
                if (HJResearch.Has(body, Node.IonLinked)) HealInside();
            }
        }

        /// <summary>Enemy projectiles reaching the bubble from outside stop on it. Ones fired from inside fly out.</summary>
        private void StopProjectiles()
        {
            int n = Physics.OverlapSphereNonAlloc(Center, Radius + 1f, overlap, LayerIndex.projectile.mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var c = overlap[i];
                var pc = c ? c.GetComponentInParent<ProjectileController>() : null;
                if (!pc) continue;
                int id = pc.gameObject.GetInstanceID();
                if (insiders.Contains(id)) continue;
                var tf = pc.teamFilter;
                if (tf && tf.teamIndex == Team) continue;
                float d = Vector3.Distance(pc.transform.position, Center);
                if (d < Radius - 1.5f) { insiders.Add(id); continue; }   // launched inside: lets it out
                Absorb(pc.GetComponent<ProjectileDamage>() ? pc.GetComponent<ProjectileDamage>().damage : 10f, pc.transform.position);
                Destroy(pc.gameObject);
            }
        }

        /// <summary>R&amp;D Linked Network: allies inside the bubble heal 2% of max health a second.</summary>
        private void HealInside()
        {
            foreach (var member in TeamComponent.GetTeamMembers(Team))
            {
                var b = member ? member.body : null;
                if (!b || !b.healthComponent || !b.healthComponent.alive || !Contains(b.corePosition)) continue;
                b.healthComponent.Heal(b.healthComponent.fullHealth * 0.01f, default(ProcChainMask), true);
            }
        }

        /// <summary>Lightning from the pack into every enemy inside the bubble.</summary>
        private void Zap()
        {
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(Team),
                searchOrigin = Center,
                searchDirection = Vector3.forward,
                maxDistanceFilter = Radius,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = false,
                filterByDistinctEntity = true
            };
            search.RefreshCandidates();
            int n = 0;
            var origin = body.corePosition + Vector3.up * 0.9f * Size();
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults()))
            {
                if (!hb || !hb.healthComponent || !hb.healthComponent.alive) continue;
                OrbManager.instance.AddOrb(new LightningOrb
                {
                    origin = origin,
                    target = hb,
                    attacker = gameObject,
                    teamIndex = Team,
                    damageValue = body.damage * ZapCoefficient,
                    isCrit = body.RollCrit(),
                    bouncesRemaining = HJResearch.Has(body, Node.IonArc) ? 2 : 0,
                    bouncedObjects = new List<HealthComponent>(),
                    procCoefficient = 0.3f,
                    lightningType = LightningOrb.LightningType.Tesla,
                    damageColorIndex = DamageColorIndex.Default,
                    range = Radius * 2f
                });
                if (++n >= 4) break;
            }
        }

        private void OnDisable()
        {
            Active.Remove(this);
            HJSounds.Stop(ref hum);
            if (bubble) bubble.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
            if (bubble) Destroy(bubble.gameObject);
            if (rimMesh) Destroy(rimMesh);
            if (mat) Destroy(mat);
        }
    }

    /// <summary>
    /// Lets the ION Loader's bubble protect this body: a hit from an enemy standing outside a friendly bubble the body is
    /// inside is turned away (the bubble takes it instead). Server only. Robots carry it on their prefab; players get it
    /// added when their body spawns.
    /// </summary>
    public class HJIonCover : MonoBehaviour, IOnIncomingDamageServerReceiver
    {
        private CharacterBody body;
        private void Awake() => body = GetComponent<CharacterBody>();

        public void OnIncomingDamageServer(DamageInfo info)
        {
            if (info == null || info.rejected || HJIonShield.Active.Count == 0 || !body || !body.teamComponent) return;
            if (info.dotIndex != DotController.DotIndex.None || (info.damageType & DamageType.FallDamage) != 0) return;
            var attackerBody = info.attacker ? info.attacker.GetComponent<CharacterBody>() : null;
            if (!attackerBody || !attackerBody.teamComponent || attackerBody.teamComponent.teamIndex == body.teamComponent.teamIndex) return;
            var from = attackerBody.corePosition;
            foreach (var shield in HJIonShield.Active)
            {
                if (!shield || !shield.Up || shield.Broken || shield.Team != body.teamComponent.teamIndex) continue;
                if (!shield.Contains(body.corePosition) || shield.Contains(from, 0.5f)) continue;
                // Splash that goes off inside the bubble gets through, as in Borderlands 2.
                if ((info.damageType & DamageType.AOE) != 0 && shield.Contains(info.position, -0.5f)) continue;
                shield.Absorb(info.damage, from);
                info.rejected = true;
                return;
            }
        }

        private static FieldInfo receiversField;
        private static bool searched;

        /// <summary>Server: gives a body that's already spawned (a player) the bubble's protection.</summary>
        public static void AttachTo(CharacterBody b)
        {
            if (!b || !b.healthComponent || b.GetComponent<HJIonCover>()) return;
            if (!searched)
            {
                searched = true;
                receiversField = typeof(HealthComponent).GetField("onIncomingDamageReceivers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            if (receiversField == null) return;
            var cover = b.gameObject.AddComponent<HJIonCover>();
            var current = receiversField.GetValue(b.healthComponent) as IOnIncomingDamageServerReceiver[] ?? new IOnIncomingDamageServerReceiver[0];
            var list = new List<IOnIncomingDamageServerReceiver>(current) { cover };
            receiversField.SetValue(b.healthComponent, list.ToArray());
        }
    }
}
