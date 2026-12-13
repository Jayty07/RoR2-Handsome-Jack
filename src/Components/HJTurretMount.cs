using System.Collections.Generic;
using System.Linq;
using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// A robot that carries Borderlands 2 turrets as their own NPCs: Saturn (four GD_BigLoaderTurret gatlings, on his
    /// shoulders and thighs) and the Badass Constructor (two, digistructed onto SpawnTurret_L/R). Its model marks the
    /// spots with HJTurretMount_* nodes. Server: spawns one turret per mount once the robot has arrived; the Badass
    /// Constructor rebuilds a lost one after a while (its AI keeps a Behavior_AISpawn on each socket), Saturn doesn't.
    /// </summary>
    public class HJTurretHost : MonoBehaviour
    {
        public const float RebuildDelay = 25f;
        public bool rebuild;

        private CharacterBody body;
        private Transform[] mounts;
        private CharacterMaster[] turrets;
        private float[] lostAt;
        private float age;
        private static readonly List<HJTurretHost> all = new List<HJTurretHost>();

        private void Awake() => body = GetComponent<CharacterBody>();
        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        public Transform[] Mounts
        {
            get
            {
                if (mounts != null)
                {
                    bool ok = true;
                    for (int i = 0; i < mounts.Length && ok; i++) ok = mounts[i];
                    if (ok) return mounts;
                }
                var ml = GetComponent<ModelLocator>();
                mounts = ml && ml.modelTransform
                    ? ml.modelTransform.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("HJTurretMount_")).OrderBy(t => t.name).ToArray()
                    : new Transform[0];
                return mounts;
            }
        }

        /// <summary>The free mount nearest a point, across every host (clients pairing a turret that just appeared).</summary>
        public static bool Nearest(Vector3 p, float within, out HJTurretHost host, out Transform mount)
        {
            host = null; mount = null; float best = within * within;
            foreach (var h in all)
            {
                if (!h || !h.body) continue;
                foreach (var m in h.Mounts)
                {
                    if (!m || HJTurretMount.Claimed(m)) continue;
                    float d = (m.position - p).sqrMagnitude;
                    if (d < best) { best = d; host = h; mount = m; }
                }
            }
            return mount;
        }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master || !body.healthComponent || !body.healthComponent.alive) return;
            age += Time.fixedDeltaTime;
            if (age < Modules.Tuning.QuickDigistructTime + 0.5f) return;   // let it finish arriving
            var ms = Mounts;
            if (ms.Length == 0) return;
            if (turrets == null) { turrets = new CharacterMaster[ms.Length]; lostAt = new float[ms.Length]; for (int i = 0; i < ms.Length; i++) lostAt[i] = -999f; }
            var owner = body.master.minionOwnership ? body.master.minionOwnership.ownerMaster : null;
            var army = ArmyRegistry.Find(owner);
            if (army == null) return;
            for (int i = 0; i < ms.Length; i++)
            {
                var t = turrets[i];
                bool alive = t && t.GetBody() && t.GetBody().healthComponent && t.GetBody().healthComponent.alive;
                if (alive) continue;
                if (t || lostAt[i] > -999f)
                {
                    if (lostAt[i] <= -999f || t) { lostAt[i] = age; turrets[i] = null; }
                    if (!rebuild || age - lostAt[i] < RebuildDelay) continue;
                }
                var m = ArmyRegistry.SpawnNow(army, RobotType.Turret, ms[i].position, ArrivalKind.QuickDigistruct, body.master);
                turrets[i] = m;
                lostAt[i] = -999f;
                var tb = m ? m.GetBody() : null;
                var mount = tb ? tb.GetComponent<HJTurretMount>() : null;
                if (mount) mount.Attach(this, ms[i]);
            }
        }
    }

    /// <summary>
    /// A turret bolted to a host robot (every client): rides its mount on the host's model, aims from there, and dies
    /// with the host (BL2 bKillWhenParentDies). Server: a share of the damage it takes reaches the host
    /// (BL2 bDamageParent, DamageParentScale 0.65).
    /// </summary>
    [DefaultExecutionOrder(24000)]
    public class HJTurretMount : MonoBehaviour, IOnTakeDamageServerReceiver
    {
        public const float DamageParentScale = 0.65f;
        private static readonly HashSet<Transform> claimed = new HashSet<Transform>();
        public static bool Claimed(Transform m) => claimed.Contains(m);

        private CharacterBody body;
        private HJTurretHost host;
        private Transform mount;
        private float searchFor = 3f;
        private bool hadHost;

        private void Awake() => body = GetComponent<CharacterBody>();

        public void Attach(HJTurretHost h, Transform m)
        {
            if (mount) claimed.Remove(mount);
            host = h; mount = m; hadHost = h;
            if (m) claimed.Add(m);
            Settle();
        }

        private void Start()
        {
            // A Constructor's ground turret has no host: it stands on its own.
            var r = GetComponent<HJRobot>();
            if (r && r.type == RobotType.ConstructorTurret)
            {
                HJSounds.Play("Mon_Constructor_Turret_Deploy", transform.position, 0.9f);   // BL2's turret deploy
                enabled = false;
            }
        }

        private void Settle()
        {
            // Bolted on: no ground snapping, no pushing the host around, scaled with the mount (Saturn's are bigger).
            var ml = GetComponent<ModelLocator>();
            var model = ml ? ml.modelTransform : null;
            if (model)
            {
                var g = model.GetComponent<HJGroundModel>(); if (g) g.enabled = false;
                if (mount) model.localScale = Vector3.one * Mathf.Max(0.5f, mount.lossyScale.x);
            }
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            var rb = GetComponent<Rigidbody>(); if (rb) { rb.isKinematic = true; rb.detectCollisions = false; }
            var dir = GetComponent<CharacterDirection>(); if (dir) dir.enabled = false;
            Glue();
        }

        private void Glue()
        {
            if (!mount) return;
            var pos = mount.position; var rot = Quaternion.LookRotation(mount.forward, mount.up);
            var motor = body ? body.characterMotor : null;
            if (motor && motor.Motor && body.hasEffectiveAuthority) motor.Motor.SetPositionAndRotation(pos, rot, true);
            transform.SetPositionAndRotation(pos, rot);
            var ml = GetComponent<ModelLocator>();
            if (ml && ml.modelTransform) ml.modelTransform.SetPositionAndRotation(pos, rot);
            if (motor) motor.velocity = Vector3.zero;
        }

        private void FixedUpdate()
        {
            if (!mount && !NetworkServer.active && searchFor > 0f)
            {
                // A client: find the mount this turret was spawned on (the nearest free one).
                searchFor -= Time.fixedDeltaTime;
                if (HJTurretHost.Nearest(transform.position, 3f, out var h, out var m)) Attach(h, m);
            }
            if (host && mount) Glue();
            if (NetworkServer.active && body && body.healthComponent && body.healthComponent.alive)
            {
                var hb = host ? host.GetComponent<CharacterBody>() : null;
                if ((hadHost && !host) || (host && (!hb || !hb.healthComponent || !hb.healthComponent.alive))) body.healthComponent.Suicide();
            }
        }

        private void LateUpdate() { if (host && mount) Glue(); }

        public void OnTakeDamageServer(DamageReport report)
        {
            var hb = host ? host.GetComponent<CharacterBody>() : null;
            if (!hb || !hb.healthComponent || !hb.healthComponent.alive || report.damageDealt <= 0f) return;
            hb.healthComponent.TakeDamage(new DamageInfo
            {
                damage = report.damageDealt * DamageParentScale,
                attacker = report.attacker,
                inflictor = report.damageInfo != null ? report.damageInfo.inflictor : null,
                position = hb.corePosition,
                crit = false,
                procCoefficient = 0f,
                damageType = DamageType.Silent,
                damageColorIndex = DamageColorIndex.Default
            });
        }

        private void OnDestroy() { if (mount) claimed.Remove(mount); }
    }
}
