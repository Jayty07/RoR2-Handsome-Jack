using System.Collections.Generic;
using EntityStates;
using EntityStates.Commando.CommandoWeapon;
using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.Orbs;
using RoR2.Projectile;
using UnityEngine;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>Shared helpers for robot attacks. Robots are AI, so the server is the authority.</summary>
    public abstract class RobotAttack : BaseSkillState
    {
        /// <summary>Plays a state from the Borderlands 2 robot controller if the model has it (placeholders don't).</summary>
        protected HJRobotAudio Audio => HJRobotAudio.Of(gameObject);

        /// <summary>Play a Borderlands 2 sound event on this robot (Unity audio), or a vanilla stand-in if it isn't installed.</summary>
        protected void Sound(string ev, string vanilla = null, float volume = 1f) => HJSounds.PlayOr(ev, gameObject, vanilla, volume);

        public override void OnEnter()
        {
            base.OnEnter();
            var a = Audio;
            if (a) a.Engage();
        }

        protected void PlayRobotAnim(string state, float duration = 0f)
        {
            var player = HJAnimPlayer.Find(gameObject);
            if (player && player.Ready)
            {
                player.PlayAction(state, duration);
                return;
            }
            var animator = GetModelAnimator();
            if (!animator) return;
            int layer = animator.GetLayerIndex("Body");
            if (layer < 0 || !animator.HasState(layer, UnityEngine.Animator.StringToHash(state))) return;
            if (duration > 0f) PlayAnimation("Body", state, "Attack.playbackRate", duration);
            else PlayAnimation("Body", state);
        }

        protected RobotType RobotKind()
        {
            var r = GetComponent<Components.HJRobot>();
            return r ? r.type : RobotType.GunLoader;
        }

        /// <summary>Follow-up clip when an attack ends (e.g. a stop or stand-up), or just fade the action out.</summary>
        protected void EndRobotAnim(string next = null)
        {
            var player = HJAnimPlayer.Find(gameObject);
            if (!player || !player.Ready) return;
            if (next != null && player.Has(next)) player.PlayAction(next);
            else player.StopAction();
        }

        protected void FireBullet(float coefficient, float range, float spread, int count = 1, float proc = 1f)
        {
            if (!isAuthority) return;
            var ray = GetAimRay();
            new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = ray.origin,
                aimVector = ray.direction,
                minSpread = 0f,
                maxSpread = spread,
                bulletCount = (uint)count,
                damage = damageStat * coefficient,
                damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.DefaultBullet,
                force = 50f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = RollCrit(),
                maxDistance = range,
                muzzleName = "Muzzle",
                procCoefficient = proc,
                radius = 0.3f,
                smartCollision = true,
                tracerEffectPrefab = FirePistol2.tracerEffectPrefab,
                hitEffectPrefab = FirePistol2.hitEffectPrefab
            }.Fire();
        }

        protected void Blast(Vector3 position, float coefficient, float radius, float force, DamageType type = DamageType.Generic, Vector3 bonusForce = default)
        {
            if (!isAuthority) return;
            new BlastAttack
            {
                attacker = gameObject,
                inflictor = gameObject,
                teamIndex = GetTeam(),
                position = position,
                radius = radius,
                baseDamage = damageStat * coefficient,
                baseForce = force,
                bonusForce = bonusForce,
                crit = RollCrit(),
                procCoefficient = 1f,
                falloffModel = BlastAttack.FalloffModel.None,
                attackerFiltering = AttackerFiltering.NeverHitSelf,
                damageType = type
            }.Fire();
            HJEffects.Spawn(HJEffects.Explosion, position, radius);
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }

    /// <summary>GUN Loader: 4-round rifle burst, 35 m.</summary>
    public class RifleBurst : RobotAttack
    {
        private float duration, interval;
        private int fired;
        public override void OnEnter()
        {
            base.OnEnter();
            duration = 1f / attackSpeedStat;
            interval = 0.12f / attackSpeedStat;
            var p = HJAnimPlayer.Find(gameObject); if (p) p.MarkCombat();
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (fired < 4 && fixedAge >= interval * fired)
            {
                fired++;
                var audio = Audio;
                Sound(audio ? audio.RifleShot : null, "Play_commando_M1", 0.9f);
                FireBullet(1f, 40f, 1.5f);
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }
    }

    /// <summary>EXP Loader: short wind-up, then explodes for 600% in 5 m.</summary>
    public class ExpExplode : RobotAttack
    {
        private bool exploded;
        public override void OnEnter()
        {
            base.OnEnter();
            PlayRobotAnim("SignalSuicide");
            Sound("Mon_EXP_Loader_Suicide_Start", "Play_commando_M2_grenade_beep");
            Sound("Mon_EXP_Loader_Suicide_PreCharge");
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!exploded && fixedAge >= 0.4f)
            {
                exploded = true;
                HJSounds.Play("Mon_EXP_Loader_Suicide_Explode", characterBody.corePosition);
                Blast(characterBody.corePosition, 6f, 5f, 1500f);
                if (isAuthority && healthComponent) healthComponent.Suicide();
            }
        }
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
    }

    /// <summary>WAR, Badass and Super Badass Loaders: plant in siege mode and fire 4 homing rockets at 150% each, 50 m.
    /// Like Borderlands 2, a planted loader can't move until it has finished standing back up (Siege_End).</summary>
    public class RocketVolley : RobotAttack
    {
        private static GameObject missile;
        private float fireEnd, exitTime, interval, delay;
        private bool stomped, standing;
        private int fired;

        public override void OnEnter()
        {
            base.OnEnter();
            fireEnd = 2f / attackSpeedStat;
            // Borderlands 2's siege mode: Siege_Start -> Siege_Idle while firing, then Siege_End.
            PlayRobotAnim("SiegeStart");
            Sound("Mon_Loader_WAR_Siege_PowerUp");
            interval = 0.15f / attackSpeedStat;
            delay = 0.45f / attackSpeedStat;
            if (!missile) missile = LegacyResourcesAPI.Load<GameObject>("Prefabs/Projectiles/MissileProjectile");
            Plant();
        }

        /// <summary>Hold still: no walking, no drift, facing the target.</summary>
        private void Plant()
        {
            if (characterMotor)
            {
                characterMotor.walkSpeedPenaltyCoefficient = 0f;
                characterMotor.velocity = new Vector3(0f, Mathf.Min(0f, characterMotor.velocity.y), 0f);
                characterMotor.moveDirection = Vector3.zero;
            }
            if (inputBank) inputBank.moveVector = Vector3.zero;
            if (characterDirection) characterDirection.moveVector = GetAimRay().direction;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            Plant();
            if (!stomped && fixedAge >= delay * 0.8f) { stomped = true; Sound("Mon_Loader_WAR_Siege_Stomp"); }
            if (fired < 4 && fixedAge >= delay + interval * fired)
            {
                fired++;
                Sound("Mon_Ultimate_Bunker_Turret_Shot", "Play_commando_M2_grenade_beep", 0.8f);
                if (isAuthority && missile)
                {
                    var ray = GetAimRay();
                    var dir = (ray.direction + Vector3.up * 0.4f + Random.insideUnitSphere * 0.15f).normalized;
                    ProjectileManager.instance.FireProjectile(missile, ray.origin + Vector3.up, Util.QuaternionSafeLookRotation(dir),
                        gameObject, damageStat * 1.5f, 0f, RollCrit());
                }
            }
            if (!standing && fixedAge >= fireEnd)
            {
                standing = true;
                PlayRobotAnim("SiegeEnd");
                var player = HJAnimPlayer.Find(gameObject);
                float stand = player && player.Has("SiegeEnd") ? player.Length("SiegeEnd") : 0.7f;
                exitTime = fireEnd + stand;
            }
            if (isAuthority && standing && fixedAge >= exitTime) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            if (!standing) EndRobotAnim("SiegeEnd");
            base.OnExit();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }

    /// <summary>BUL Loader: short-range shotgun, 6 pellets at 60%.</summary>
    public class BulShotgun : RobotAttack
    {
        public override void OnEnter()
        {
            base.OnEnter();
            var p = HJAnimPlayer.Find(gameObject); if (p) p.MarkCombat();
            Sound("Mon_Loader_BUL_Gun_Fire", "Play_bandit2_m1_shotgun");
            FireBullet(0.6f, 20f, 8f, count: 6, proc: 0.5f);
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= 1.2f / attackSpeedStat) outer.SetNextStateToMain();
        }
    }

    /// <summary>ION Loader: shock bolt that chains to 3 enemies and stuns.</summary>
    public class IonBolt : RobotAttack
    {
        public override void OnExit()
        {
            EndRobotAnim("LaserStop");
            Sound("Mon_Loader_Signal_02");
            base.OnExit();
        }
        public override void OnEnter()
        {
            base.OnEnter();
            PlayRobotAnim("LaserLoop");   // the shock-barrel firing pose (Laser_Loop), then Laser_Stop on exit
            Sound("Mon_Loader_Signal_01");
            Sound("Mon_Loader_ION_Shock_Fire", "Play_mage_m1_shoot");
            if (!isAuthority) return;

            var ray = GetAimRay();
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(GetTeam()),
                searchOrigin = ray.origin,
                searchDirection = ray.direction,
                maxDistanceFilter = 30f,
                maxAngleFilter = 20f,
                sortMode = BullseyeSearch.SortMode.DistanceAndAngle,
                filterByLoS = true
            };
            search.RefreshCandidates();
            HurtBox first = null;
            foreach (var hb in search.GetResults()) { first = hb; break; }
            if (!first) return;

            OrbManager.instance.AddOrb(new LightningOrb
            {
                origin = ray.origin,
                target = first,
                attacker = gameObject,
                teamIndex = GetTeam(),
                damageValue = damageStat,
                isCrit = RollCrit(),
                bouncesRemaining = 2,
                bouncedObjects = new List<HealthComponent>(),
                procCoefficient = 0.8f,
                lightningType = LightningOrb.LightningType.Ukulele,
                damageColorIndex = DamageColorIndex.Default,
                range = 15f,
                targetsToFindPerBounce = 1,
                damageCoefficientPerBounce = 1f,
                damageType = DamageType.Stun1s
            });
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= 1.2f / attackSpeedStat) outer.SetNextStateToMain();
        }
    }

    /// <summary>Badass and Super Badass Loaders: minigun sweep, 12 rounds at 50%.</summary>
    public class Minigun : RobotAttack
    {
        private bool superBadass;
        private float interval;
        private int fired;
        public override void OnEnter()
        {
            base.OnEnter();
            var p = HJAnimPlayer.Find(gameObject); if (p) p.MarkCombat();
            interval = 0.08f / attackSpeedStat;
            superBadass = RobotKind() == RobotType.SuperBadassLoader;
            if (!superBadass) Sound("Mon_Loader_PwrUp_Eye");
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (fired < 12 && fixedAge >= interval * fired)
            {
                fired++;
                // Super Badass: the WAR arm cannon loop; Badass: the eye blaster (Anim_LoaderShared_ArmShot).
                Sound(superBadass ? "Mon_Loader_WAR_Cannon_Fire" : "Mon_Loader_Eye_Attack_Fire", "Play_commando_M1", 0.8f);
                FireBullet(0.5f, 45f, 3f, proc: 0.5f);
            }
            if (isAuthority && fired >= 12 && fixedAge >= interval * 12 + 0.2f) outer.SetNextStateToMain();
        }
    }

    /// <summary>Badass Loader: ground slam for 400% in 8 m.</summary>
    public class HeavySlam : RobotAttack
    {
        protected virtual float Radius => 8f;
        protected virtual Vector3 Knockback => Vector3.up * 800f;
        private bool slammed;
        public override void OnEnter()
        {
            base.OnEnter();
            PlayRobotAnim("GroundPound", 1.2f);   // its own BL2 cues: getup, servo up, stomp
            if (!HJSounds.Loaded) Util.PlaySound("Play_golem_clap_charge", gameObject);
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!slammed && fixedAge >= 0.5f)
            {
                slammed = true;
                Sound("Mon_Goliath_AOE_Slam", "Play_golem_clap");   // AnimMotion_LoaderShared_Stomp
                if (Radius > 8.5f) Sound("Mon_Loader_WAR_Ground_Stomp");
                Blast(characterBody.footPosition, 4f, Radius, 1500f, DamageType.Generic, Knockback);
            }
            if (isAuthority && fixedAge >= 1.2f) outer.SetNextStateToMain();
        }
    }

    /// <summary>Super Badass Loader: a bigger slam that knocks enemies back.</summary>
    public class SuperHeavySlam : HeavySlam
    {
        protected override float Radius => 9f;
        protected override Vector3 Knockback => Vector3.up * 2500f;
    }

    /// <summary>Constructor: welding laser, 100% every 0.5 s, 30 m.</summary>
    public class WeldLaser : RobotAttack
    {
        public override void OnEnter()
        {
            base.OnEnter();
            var fx = HJConstructorFx.Of(gameObject);
            if (fx)
            {
                // Construct-mode laser (Attack_Construct_Laser) with a visible beam; FiringModeSoundDef_ConstructorBeam sounds.
                var ray = GetAimRay();
                var end = ray.origin + ray.direction * 30f;
                if (Physics.Raycast(ray, out var hit, 30f, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore)) end = hit.point;
                fx.Laser(end);
            }
            if (!HJSounds.Loaded) Util.PlaySound("Play_engi_R_walkingTurret_laser_start", gameObject);
            FireBullet(1f, 30f, 0f, proc: 0.5f);
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= 0.5f) outer.SetNextStateToMain();
        }
    }

    /// <summary>A loader that lost its arm: lunges toward the target and swipes for 200% in 3 m.</summary>
    public class ArmlessSwipe : RobotAttack
    {
        public override void OnEnter()
        {
            base.OnEnter();
            PlayRobotAnim("Melee", 1.1f);
            Sound("Mon_Loader_Vox_Melee");
        }
        private bool swung;
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && !swung && characterMotor && fixedAge < 0.6f)
            {
                var dir = GetAimRay().direction;
                dir.y = 0f;
                characterMotor.rootMotion += dir.normalized * 12f * Time.fixedDeltaTime;
            }
            if (!swung && fixedAge >= 0.6f)
            {
                swung = true;
                Sound("Fol_BT_Nomad_Shield_Imp");   // MeleeDef_LoaderShared impact
                Blast(characterBody.corePosition + characterDirection.forward * 2f, 2f, 3f, 600f);
            }
            if (isAuthority && fixedAge >= 1.1f) outer.SetNextStateToMain();
        }
    }
}
