using System.Linq;
using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.Projectile;
using UnityEngine;
using UnityEngine.Networking;
using HandsomeJack.Research;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// EXP Loader leap (Action_LeapAtTarget: within 1024 units, 45-degree launch): a ballistic jump onto the target that
    /// detonates on landing if it's close enough, otherwise it goes back to sprinting at it.
    /// </summary>
    public class ExpLeap : RobotAttack
    {
        private bool launched, landedCheck;
        private Vector3 targetPos;

        public override void OnEnter()
        {
            base.OnEnter();
            PlayRobotAnim("LeapStart");   // Anim_LoaderEXP_AttackLeap_Launch
            Sound("Mon_Loader_EXP_Charge_Pwr_Up");
            var ray = GetAimRay();
            float reach = HJResearch.Has(gameObject, Node.ExpLeap) ? 1.5f : 1f;   // R&D Leap Booster
            targetPos = Physics.Raycast(ray, out var hit, 12f * reach, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore)
                ? hit.point : ray.origin + ray.direction * 8f * reach;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!launched && fixedAge >= 0.2f)
            {
                launched = true;
                var player = HJAnimPlayer.Find(gameObject);
                if (player && player.Ready && player.Has("LeapIdle")) player.PlayAction("LeapIdle", 0f, 0.08f, hold: true);   // AttackLeap_Idle in the air
                if (isAuthority && characterMotor)
                {
                    // 45 degrees: equal horizontal and vertical speed, v = sqrt(g * d).
                    var flat = targetPos - characterBody.footPosition; flat.y = 0f;
                    float d = Mathf.Max(2f, flat.magnitude);
                    float g = Mathf.Abs(Physics.gravity.y);
                    float v = Mathf.Sqrt(g * d);
                    characterMotor.Motor.ForceUnground();
                    characterMotor.velocity = flat.normalized * v * 0.7071f + Vector3.up * v * 0.7071f;
                }
            }
            if (launched && fixedAge > 0.45f && !landedCheck && characterMotor && characterMotor.isGrounded)
            {
                landedCheck = true;
                PlayRobotAnim("LeapEnd");   // AttackLeap_Land
                if (isAuthority)
                {
                    float dist = Vector3.Distance(characterBody.footPosition, targetPos);
                    if (dist <= 4.5f) { outer.SetNextState(new ExpExplode()); return; }
                    outer.SetNextStateToMain();
                }
            }
            if (isAuthority && fixedAge >= 3f) outer.SetNextStateToMain();
        }
    }

    /// <summary>Saturn's stomp (AnimRandom_LoaderShared_Stomp within 1024 units): a huge slam that throws enemies away.</summary>
    public class SaturnStomp : HeavySlam
    {
        protected override float Radius => 18f;
        protected override Vector3 Knockback => Vector3.up * 4000f;
    }

    /// <summary>
    /// Saturn's planted attacks share Borderlands 2's giant siege sequence: SiegeBig_Start played at half speed (a slow
    /// wind-up), Siege_Idle once per loop (at 2x for the guns and missiles), then Siege_End. He can't move during it and
    /// nothing interrupts it.
    /// </summary>
    public abstract class SaturnSiege : RobotAttack
    {
        protected abstract int MinLoops { get; }
        protected abstract int MaxLoops { get; }
        protected virtual float LoopRate => 2f;
        private float startLen, loopLen, endLen, endAt, exitAt;
        private int loops, done;
        private bool looping, standing;
        private readonly System.Collections.Generic.List<(float at, System.Action act)> later = new System.Collections.Generic.List<(float, System.Action)>();

        /// <summary>How long one loop lasts, for spreading its shots across it.</summary>
        protected float LoopLength => loopLen;

        /// <summary>Runs <paramref name="act"/> <paramref name="delay"/> seconds from now (within this state).</summary>
        protected void Later(float delay, System.Action act) => later.Add((fixedAge + delay, act));

        public override void OnEnter()
        {
            base.OnEnter();
            var p = HJAnimPlayer.Find(gameObject);
            startLen = (p && p.Has("SiegeBigStart") ? p.Length("SiegeBigStart") : 1.5f) / 0.5f * HandsomeJack.Modules.Tuning.SiegeEntryScale;   // PlayRate 0.5
            loopLen = (p && p.Has("SiegeIdle") ? p.Length("SiegeIdle") : 1f) / LoopRate;
            endLen = p && p.Has("SiegeEnd") ? p.Length("SiegeEnd") : 1f;
            loops = Random.Range(MinLoops, MaxLoops + 1);
            endAt = startLen + loopLen * loops;
            exitAt = endAt + endLen;
            PlayRobotAnim(p && p.Has("SiegeBigStart") ? "SiegeBigStart" : "SiegeStart", startLen);
            Sound("Mon_Loader_WAR_Siege_PowerUp");
            legFacing = characterDirection ? characterDirection.forward : transform.forward;
            legFacing.y = 0f;
            Plant();
        }

        private Vector3 legFacing;

        /// <summary>Planted: legs keep their heading; the upper body swivels to track (HJAnimPlayer).</summary>
        private void Plant()
        {
            if (characterMotor)
            {
                characterMotor.walkSpeedPenaltyCoefficient = 0f;
                characterMotor.velocity = new Vector3(0f, Mathf.Min(0f, characterMotor.velocity.y), 0f);
                characterMotor.moveDirection = Vector3.zero;
            }
            if (inputBank) inputBank.moveVector = Vector3.zero;
            if (characterDirection && legFacing.sqrMagnitude > 0.01f) characterDirection.moveVector = legFacing.normalized;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            Plant();
            for (int i = later.Count - 1; i >= 0; i--)
                if (fixedAge >= later[i].at) { var a = later[i].act; later.RemoveAt(i); a(); }
            if (!looping && fixedAge >= startLen) { looping = true; Sound("Mon_Loader_WAR_Siege_Stomp"); }
            if (looping && !standing && done < loops && fixedAge >= startLen + loopLen * done)
            {
                PlayRobotAnim("SiegeIdle", loopLen);
                Loop(done);
                done++;
            }
            if (!standing && fixedAge >= endAt) { standing = true; PlayRobotAnim("SiegeEnd", endLen); }
            if (isAuthority && fixedAge >= exitAt) outer.SetNextStateToMain();
        }

        protected abstract void Loop(int index);

        protected float Size => Mathf.Max(1f, transform.localScale.x);

        public override void OnExit()
        {
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            if (!standing) EndRobotAnim("SiegeEnd");
            base.OnExit();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Frozen;
    }

    /// <summary>Saturn's arm guns (Anim_LoaderUltimateBadass_ArmGun, 4-16 loops): each loop both guns fire a heavy
    /// shell (Projectile_UltimateLoader: 8000 units/s, wide 512-unit error, 4x a WAR slug) with a burst where it lands.</summary>
    public class SaturnGuns : SaturnSiege
    {
        protected override int MinLoops => 4;
        protected override int MaxLoops => 16;
        private static GameObject tracer, impact, blast;

        public override void OnEnter()
        {
            base.OnEnter();
            Sound("Mon_Loader_Charge_Cannons");   // Anim_LoaderUltimateBadass_ArmGun_Start
        }

        protected override void Loop(int index)
        {
            // The two cannons take turns: one at the top of the loop, the other halfway through it.
            FireGun(index % 2);
            Later(LoopLength * 0.5f, () => FireGun(1 - index % 2));
        }

        private void FireGun(int which)
        {
            Sound("Mon_Ultimate_Bunker_Turret_Shot", "Play_commando_M1", 1f);   // Anim_LoaderUltimateBadass_ArmGun_Loop
            if (!isAuthority) return;
            if (!tracer)
            {
                tracer = RocketVolley.SiegeTracer();
                impact = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
                blast = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFXQuick");
            }
            var ray = GetAimRay();
            var aimAt = Physics.Raycast(ray, out var hit, 80f, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore)
                ? hit.point : ray.origin + ray.direction * 40f;
            float side = which == 0 ? 1f : -1f;
            // Gun_L_Shot / Gun_R_Shot: the muzzles of his shoulder cannons.
            var gun = HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Gun", which,
                characterBody.corePosition + Vector3.up * 0.35f * Size + transform.right * side * 0.85f * Size);
            var at = aimAt + Random.insideUnitSphere * 5.12f;   // Error=512 units
            var dir = (at - gun).normalized;
            new BulletAttack
            {
                owner = gameObject, weapon = gameObject, origin = gun, aimVector = dir,
                minSpread = 0f, maxSpread = 0f, bulletCount = 1,
                damage = damageStat * 1f, damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.None, force = 1200f,
                hitMask = LayerIndex.CommonMasks.bullet, isCrit = RollCrit(), maxDistance = 90f,
                procCoefficient = 0.8f, radius = 1.2f, smartCollision = true, stopperMask = LayerIndex.world.mask,
                tracerEffectPrefab = tracer, hitEffectPrefab = impact
            }.Fire();
            // The shell's burst where it lands.
            if (Physics.Raycast(gun, dir, out var h, 90f, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore))
            {
                Blast(h.point, 0.6f, 3f, 600f);
                if (blast) EffectManager.SpawnEffect(blast, new EffectData { origin = h.point, scale = 3f }, true);
            }
            HJSounds.Play("Wep_Missile_Explode", aimAt, 0.8f);
        }
    }

    /// <summary>Saturn's rocket barrage (Anim_LoaderUltimateBadass_Missile, 4-16 loops, 2000-4000 units): four
    /// Constructor rockets per loop from his launchers.</summary>
    public class SaturnMissiles : SaturnSiege
    {
        protected override int MinLoops => 4;
        protected override int MaxLoops => 16;

        protected override void Loop(int index)
        {
            // Four rockets a loop, one after another, alternating between the two pods on his shoulders.
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                if (k == 0) FireRocket(index * 4);
                else Later(LoopLength * k / 4f, () => FireRocket(index * 4 + k));
            }
        }

        private void FireRocket(int n)
        {
            Sound("Mon_Constructor_Mortar_Shot", "Play_commando_M2_grenade_beep");
            if (!isAuthority || !ConstructorProjectiles.Rocket) return;
            var aim = GetAimRay().direction;
            // Out of the top of a shoulder pod (L/R_Arm_Pod), climbing steeply before they turn onto the target.
            var pos = HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Pod", n,
                characterBody.corePosition + Vector3.up * 0.5f * Size + transform.right * (n % 2 == 0 ? -1f : 1f) * 0.5f * Size);
            var dir = (aim * 0.6f + Vector3.up * 1.6f + Random.insideUnitSphere * 0.35f).normalized;
            ProjectileManager.instance.FireProjectile(ConstructorProjectiles.Rocket, pos, Util.QuaternionSafeLookRotation(dir),
                gameObject, damageStat * 0.6f, 200f, RollCrit());
        }
    }

    /// <summary>
    /// Saturn's Surveyor launchers (Anim_LoaderUltimateBadass_Surveyor and SurHoming, 3-6 loops): either digistructs
    /// Surveyors that fight beside him (up to 6 at once; they break down when he dies), or launches homing Surveyor bombs.
    /// </summary>
    public class SaturnSurveyors : SaturnSiege
    {
        protected override int MinLoops => 3;
        protected override int MaxLoops => 6;
        protected override float LoopRate => 1f;
        private bool homing;

        public override void OnEnter()
        {
            homing = Random.value < 0.5f;
            base.OnEnter();
        }

        protected override void Loop(int index)
        {
            Sound("Mon_Loader_Spawn_Box");
            if (!NetworkServer.active) return;
            if (homing)
            {
                if (!ConstructorProjectiles.MiniRocket) return;
                for (int i = 0; i < 3; i++)
                {
                    var pos = HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Pod", i, characterBody.corePosition + Vector3.up * 0.6f * Size);
                    var dir = (Vector3.up + Random.insideUnitSphere * 0.6f).normalized;
                    ProjectileManager.instance.FireProjectile(ConstructorProjectiles.MiniRocket, pos, Util.QuaternionSafeLookRotation(dir),
                        gameObject, damageStat * 0.8f, 200f, RollCrit());
                }
                return;
            }
            var me = characterBody.master;
            var owner = me && me.minionOwnership ? me.minionOwnership.ownerMaster : null;
            var army = ArmyRegistry.Find(owner);
            if (army == null) return;
            int alive = army.robots.Count(r => r != null && r.builtBy == me && r.Alive);
            for (int i = 0; i < 3 && alive < 6; i++, alive++)
                ArmyRegistry.SpawnNow(army, RobotType.Surveyor, HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Pod", i,
                    characterBody.corePosition + Vector3.up * 0.8f * Size) + Vector3.up * 1.5f + Random.insideUnitSphere * 1.5f,
                    ArrivalKind.ConstructorDigistruct, me);
        }
    }
}
