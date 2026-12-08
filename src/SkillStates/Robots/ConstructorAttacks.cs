using EntityStates;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.Projectile;
using UnityEngine;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// The Constructors' Borderlands 2 attacks, from their AI definitions (AIDef_Constructor / AIDef_BadassConstructor):
    /// eye laser (Badass: three laser points that focus into one), mortar rockets fired 1-5 times, mini rocket salvos,
    /// homing nukes (one; the Badass fires three in a row) and a close-range ground blast.
    /// Damage keeps Borderlands 2's ratios where it can: laser 3/s per beam, rocket 1, mini rocket 0.65. The nuke is 50 in
    /// Borderlands 2, which would one-shot most of Risk of Rain 2, so it is capped at 15x a rocket.
    /// </summary>
    public abstract class ConstructorAttack : RobotAttack
    {
        protected bool Badass => RobotKind() == RobotType.BadassConstructor;
        protected float Size => Badass ? 2f : 1f;

        protected Vector3 Eye()
        {
            var ray = GetAimRay();
            return ray.origin;
        }

        /// <summary>Where the aim ray lands (world or a hurtbox), up to a range.</summary>
        protected Vector3 AimPoint(float range)
        {
            var ray = GetAimRay();
            var end = ray.origin + ray.direction * range;
            if (Physics.Raycast(ray, out var hit, range, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore)) end = hit.point;
            return end;
        }

        protected void FireAt(Vector3 from, Vector3 point, float coefficient, float range, DamageTypeCombo type, float proc)
        {
            if (!isAuthority) return;
            var dir = point - from;
            if (dir.sqrMagnitude < 0.01f) return;
            new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = from,
                aimVector = dir.normalized,
                minSpread = 0f,
                maxSpread = 0f,
                bulletCount = 1,
                damage = damageStat * coefficient,
                damageType = type,
                falloffModel = BulletAttack.FalloffModel.None,
                force = 100f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = RollCrit(),
                maxDistance = range,
                procCoefficient = proc,
                radius = 0.5f * Size,
                smartCollision = true,
                stopperMask = LayerIndex.world.mask
            }.Fire();
        }

        protected void FireMissile(GameObject prefab, Vector3 dir, float coefficient, float speedOverride = 0f)
        {
            if (!isAuthority || !prefab) return;
            var info = new FireProjectileInfo
            {
                projectilePrefab = prefab,
                position = Eye() + Vector3.up * 1.2f * Size,
                rotation = Util.QuaternionSafeLookRotation(dir),
                owner = gameObject,
                damage = damageStat * coefficient,
                force = 200f,
                crit = RollCrit()
            };
            if (speedOverride > 0f) { info.useSpeedOverride = true; info.speedOverride = speedOverride; }
            ProjectileManager.instance.FireProjectile(info);
        }
    }

    /// <summary>Constructor eye laser: BL2 loops it 5 times. 100% every 0.5 s, incendiary, 40 m.
    /// The Badass fires three laser points that start apart and focus onto one spot.</summary>
    public class ConstructorLaser : ConstructorAttack
    {
        private const float Range = 40f, Tick = 0.5f;
        private float duration, nextTick;
        private bool started;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = (Badass ? 3f : 2.5f) / attackSpeedStat;
            if (Badass) Sound("Mon_Constructor_Laser3_Charge");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            var fx = HJConstructorFx.Of(gameObject);
            var center = AimPoint(Range);
            float charge = Badass ? 0.4f : 0f;
            if (fixedAge >= charge)
            {
                if (!started) { started = true; if (Badass) Sound("Mon_Constructor_Laser3_Start"); }
                // The outer points converge over 1.5 s.
                float spread = Badass ? Mathf.Lerp(3f, 0f, Mathf.Clamp01((fixedAge - charge) / 1.5f)) : 0f;
                if (fx) { if (Badass) fx.Laser3(center, spread); else fx.Laser(center); }
                if (fixedAge >= nextTick)
                {
                    nextTick = fixedAge + Tick / attackSpeedStat;
                    var eye = Eye();
                    var type = new DamageTypeCombo(DamageType.IgniteOnHit, DamageTypeExtended.Generic, DamageSource.Primary);
                    FireAt(eye, center, 1f, Range, type, 0.5f);
                    if (Badass)
                    {
                        var right = Vector3.Cross(Vector3.up, (center - eye).normalized).normalized;
                        FireAt(eye + right * 0.7f * Size, center + right * spread, 1f, Range, type, 0.5f);
                        FireAt(eye - right * 0.7f * Size, center - right * spread, 1f, Range, type, 0.5f);
                    }
                }
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }
    }

    /// <summary>Mortar: 1-5 volleys of three homing rockets at 100% (Anim_Constructor_Mortar, Projectile_Constructor_Rocket).
    /// About a third of the time it's a salvo of six homing mini rockets at 65% instead (Projectile_Constructor_MiniRockets).</summary>
    public class ConstructorRockets : ConstructorAttack
    {
        private int volleys, fired, perVolley;
        private float interval, start, coefficient;
        private bool mini, ended;

        public override void OnEnter()
        {
            base.OnEnter();
            mini = Random.value < 0.35f;
            volleys = mini ? 1 : Random.Range(1, 6);
            perVolley = mini ? 6 : 3;
            coefficient = mini ? 0.65f : 1f;
            interval = (mini ? 0.12f : 0.7f) / attackSpeedStat;
            start = 0.45f / attackSpeedStat;
            PlayRobotAnim("Rocket");
            Sound(mini ? "Mon_Constructor_Missile_Fire" : "Mon_Constructor_Mortar_Start", "Play_commando_M2_grenade_beep");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            int total = mini ? perVolley : volleys;
            if (fired < total && fixedAge >= start + interval * fired)
            {
                fired++;
                var aim = GetAimRay().direction;
                if (mini)
                {
                    Sound("Mon_Constructor_Missile_Fire", null, 0.6f);
                    FireMissile(ConstructorProjectiles.MiniRocket, (aim + Vector3.up * 0.6f + Random.insideUnitSphere * 0.35f).normalized, coefficient);
                }
                else
                {
                    Sound("Mon_Constructor_Mortar_Shot", "Play_commando_M2_grenade_beep");
                    for (int i = 0; i < perVolley; i++)
                        FireMissile(ConstructorProjectiles.Rocket, (aim + Vector3.up * 1.1f + Random.insideUnitSphere * 0.4f).normalized, coefficient);
                }
            }
            float end = start + interval * total + 0.5f / attackSpeedStat;
            if (!ended && fired >= total && fixedAge >= end - 0.3f) { ended = true; if (!mini) Sound("Mon_Constructor_Mortar_End"); }
            if (isAuthority && fixedAge >= end) outer.SetNextStateToMain();
        }
    }

    /// <summary>
    /// Homing nukes, timed like Borderlands 2's Anim_Constructor_BigMissile:
    ///   wind-up: Construct_Reveal_Start played at 0.1x, about 17 s, siren and alarm, nuke sequence sound;
    ///   one Construct_Reveal_Loop (5 s) per nuke, the nuke launching as each loop starts (one for the Constructor,
    ///   three for the Badass);
    ///   then Construct_Reveal_End (1.7 s).
    /// Projectile_Constructor_Nuke: slow and homing, 15 m blast at 1500%.
    /// </summary>
    public class ConstructorNukes : ConstructorAttack
    {
        private const float WindUp = 17f, LoopLength = 151f / 30f, EndLength = 51f / 30f, LaunchDelay = 0.3f;
        private int count, fired;
        private float exitTime;
        private bool alarm2, ending;

        private float LoopStart(int i) => WindUp + LoopLength * i;

        public override void OnEnter()
        {
            base.OnEnter();
            count = Badass ? 3 : 1;
            exitTime = LoopStart(count) + EndLength;
            var player = HJAnimPlayer.Find(gameObject);
            if (player && player.Ready) player.PlayAction("NukeStart", WindUp, 0.3f, hold: true);
            else PlayRobotAnim("Rocket");
            var fx = HJConstructorFx.Of(gameObject);
            if (fx) fx.Busy(exitTime + 0.2f);
            Sound("Mon_Constructor_Nuke_Sequence");
            Sound("Mon_Constructor_Nuke_Alarm");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!alarm2 && fixedAge >= WindUp * 0.5f) { alarm2 = true; Sound("Mon_Constructor_Nuke_Alarm"); }
            if (fired < count && fixedAge >= LoopStart(fired))
            {
                var player = HJAnimPlayer.Find(gameObject);
                if (player && player.Ready) player.PlayAction("NukeLoop", LoopLength, 0.15f, hold: true);
                if (fixedAge >= LoopStart(fired) + LaunchDelay)
                {
                    fired++;
                    Sound("Mon_Constructor_Nuke_Fire", "Play_commando_M2_grenade_beep");
                    FireMissile(ConstructorProjectiles.Nuke, (Vector3.up + Random.insideUnitSphere * 0.05f).normalized, 15f);
                }
            }
            if (!ending && fired >= count && fixedAge >= LoopStart(count))
            {
                ending = true;
                var player = HJAnimPlayer.Find(gameObject);
                if (player && player.Ready) player.PlayAction("NukeEnd", EndLength, 0.15f);
            }
            if (isAuthority && fixedAge >= exitTime) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            var fx = HJConstructorFx.Of(gameObject);
            if (fx) fx.Busy(0f);
            if (!ending) EndRobotAnim("NukeEnd");
            base.OnExit();
        }

        // One action at a time, as in Borderlands 2: nothing interrupts the launch sequence.
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Frozen;
    }

    /// <summary>Ground blast (Anim_Constructor_GroundBlast, AI range limit 1024 units = 10 m): slams down and
    /// releases a fire nova, 400% and burning, knocking enemies away.</summary>
    public class ConstructorGroundBlast : ConstructorAttack
    {
        private bool blasted;
        private float duration;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = 1.4f / attackSpeedStat;
            PlayRobotAnim("GroundBlast", duration);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!blasted && fixedAge >= duration * 0.45f)
            {
                blasted = true;
                Sound("Mon_Constructor_Ground_Blast", "Play_golem_clap");
                float radius = 10f * (Badass ? 1.25f : 1f);
                Blast(characterBody.footPosition, 4f, radius, 2500f, DamageType.IgniteOnHit, Vector3.up * 600f);
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }
    }

    /// <summary>Projectile prefabs for the Constructors, cloned from vanilla homing missiles.</summary>
    public static class ConstructorProjectiles
    {
        public static GameObject Rocket, MiniRocket, Nuke;

        public static void Init()
        {
            Rocket = Make("HJConstructorRocket", 5.12f, 15f, 10f, null, 1f);          // Projectile_Constructor_Rocket: 512 units
            MiniRocket = Make("HJConstructorMiniRocket", 2.56f, 15f, 10f, null, 0.6f); // MiniRockets: 256 units
            Nuke = Make("HJConstructorNuke", 15.36f, 36f, 30f, null, 1f); // Nuke: 1536 units, 30 s life
            if (Nuke)
            {
                // Our own flight: straight up, then a homing dive (see HJNukeFlight).
                var mc = Nuke.GetComponent<MissileController>();
                if (mc) Object.DestroyImmediate(mc);
                Nuke.AddComponent<HJNukeFlight>();
                Nuke.AddComponent<HJProjectileSound>().loopEvent = "Mon_Constructor_Nuke_Proj";
                Nuke.AddComponent<HJNukeBlast>();
                // Our own ghost (the visible part). The vanilla missile's ghost loads asynchronously from an addressable
                // reference, so it isn't there to copy at load time and would replace ours later: clear that reference.
                var pc = Nuke.GetComponent<ProjectileController>();
                if (pc)
                {
                    foreach (var f in typeof(ProjectileController).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                        if (f.Name.IndexOf("ghost", System.StringComparison.OrdinalIgnoreCase) >= 0 && f.FieldType.Name.Contains("AssetReference"))
                            f.SetValue(pc, null);
                    pc.ghostPrefab = HJNukeGhost.MakePrefab();
                }
            }
        }

        private static GameObject Make(string name, float radius, float speed, float life, string explodeSound, float visualScale)
        {
            var go = Modules.Prefabs.Clone("Prefabs/Projectiles/MissileProjectile", name);
            if (!go) return null;
            var impact = go.GetComponent<ProjectileImpactExplosion>();
            if (impact)
            {
                impact.blastRadius = radius;
                impact.lifetime = life;
                impact.falloffModel = BlastAttack.FalloffModel.None;
            }
            var missile = go.GetComponent<MissileController>();
            if (missile) missile.maxVelocity = speed;
            go.transform.localScale *= visualScale;
            if (explodeSound != null) go.AddComponent<HJProjectileSound>().explodeEvent = explodeSound;
            R2API.ContentAddition.AddProjectile(go);
            return go;
        }
    }

    /// <summary>Borderlands 2 sounds on a projectile: a loop while it flies and a sound where it blows up.</summary>
    public class HJProjectileSound : MonoBehaviour
    {
        public string loopEvent, explodeEvent;
        private AudioSource loop;

        private void Start()
        {
            if (loopEvent != null) loop = HJSounds.Loop(loopEvent, transform, 0.8f);
        }

        private void OnDestroy()
        {
            HJSounds.Stop(ref loop);
            if (explodeEvent != null) HJSounds.Play(explodeEvent, transform.position, 1f);
        }
    }
}
