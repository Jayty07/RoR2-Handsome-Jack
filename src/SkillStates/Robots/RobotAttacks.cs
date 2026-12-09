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

    /// <summary>
    /// WAR, Badass and Super Badass Loaders' siege mode, as in Borderlands 2:
    ///   1. the whole Siege_Start wind-up plays (no firing, can't move);
    ///   2. 6 s planted in Siege_Idle firing the shoulder cannons: homing rockets at 100% every 0.5 s, alternating sides.
    ///      It keeps firing whether or not its target dies, switching to any enemy nearby (60 m, line of sight), and keeps
    ///      shelling the last spot if nothing's left;
    ///   3. the whole Siege_End wind-down plays before it can move again.
    /// Nothing interrupts it once it starts.
    /// </summary>
    public class RocketVolley : RobotAttack
    {
        public const float FireTime = 6f, ShotInterval = 0.5f, Range = 60f;
        private static GameObject missile;
        private float startLen, endLen, fireEnd, exitTime, nextShot, retarget;
        private bool stomped, firing, standing, leftSide;
        private HurtBox target;
        private Vector3 lastAim;

        public override void OnEnter()
        {
            base.OnEnter();
            var player = HJAnimPlayer.Find(gameObject);
            startLen = player && player.Has("SiegeStart") ? player.Length("SiegeStart") : 1f;
            endLen = player && player.Has("SiegeEnd") ? player.Length("SiegeEnd") : 0.8f;
            fireEnd = startLen + FireTime;
            exitTime = fireEnd + endLen;
            PlayRobotAnim("SiegeStart");
            Sound("Mon_Loader_WAR_Siege_PowerUp");
            if (!missile) missile = LegacyResourcesAPI.Load<GameObject>("Prefabs/Projectiles/MissileProjectile");
            var ray = GetAimRay();
            lastAim = ray.origin + ray.direction * 30f;
            Plant();
        }

        /// <summary>Hold still: no walking, no drift, facing what it's shelling.</summary>
        private void Plant()
        {
            if (characterMotor)
            {
                characterMotor.walkSpeedPenaltyCoefficient = 0f;
                characterMotor.velocity = new Vector3(0f, Mathf.Min(0f, characterMotor.velocity.y), 0f);
                characterMotor.moveDirection = Vector3.zero;
            }
            if (inputBank) inputBank.moveVector = Vector3.zero;
            if (characterDirection)
            {
                var face = lastAim - transform.position; face.y = 0f;
                if (face.sqrMagnitude > 0.01f) characterDirection.moveVector = face.normalized;
            }
        }

        /// <summary>The AI's current enemy if it's alive, otherwise the nearest enemy in range and in sight.</summary>
        private HurtBox FindTarget()
        {
            var ai = characterBody && characterBody.master ? characterBody.master.GetComponent<RoR2.CharacterAI.BaseAI>() : null;
            var enemy = ai && ai.currentEnemy != null ? ai.currentEnemy.characterBody : null;
            if (enemy && enemy.healthComponent && enemy.healthComponent.alive && enemy.mainHurtBox
                && Vector3.Distance(enemy.corePosition, characterBody.corePosition) <= Range)
                return enemy.mainHurtBox;
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(GetTeam()),
                searchOrigin = characterBody.corePosition,
                searchDirection = Vector3.forward,
                maxDistanceFilter = Range,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = true,
                filterByDistinctEntity = true
            };
            search.RefreshCandidates();
            foreach (var hb in search.GetResults())
                if (hb && hb.healthComponent && hb.healthComponent.alive) return hb;
            return null;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!stomped && fixedAge >= startLen * 0.8f) { stomped = true; Sound("Mon_Loader_WAR_Siege_Stomp"); }

            if (!firing && fixedAge >= startLen)
            {
                firing = true;
                PlayRobotAnim("SiegeIdle");
                nextShot = fixedAge;
            }

            if (firing && !standing)
            {
                if (isAuthority && (retarget -= Time.fixedDeltaTime) <= 0f)
                {
                    retarget = 0.25f;
                    if (!target || !target.healthComponent || !target.healthComponent.alive) target = FindTarget();
                }
                if (target) lastAim = target.transform.position;
                if (fixedAge >= nextShot && fixedAge < fireEnd)
                {
                    nextShot += ShotInterval / attackSpeedStat;
                    leftSide = !leftSide;
                    Sound("Mon_Loader_WAR_Cannon_Fire", "Play_commando_M2_grenade_beep", 0.8f);
                    if (isAuthority && missile)
                    {
                        var size = transform.localScale.x;
                        var muzzle = characterBody.corePosition + Vector3.up * 1.2f + transform.right * (leftSide ? -0.8f : 0.8f) * Mathf.Max(1f, size);
                        var dir = ((lastAim - muzzle).normalized + Vector3.up * 0.5f + Random.insideUnitSphere * 0.12f).normalized;
                        ProjectileManager.instance.FireProjectile(missile, muzzle, Util.QuaternionSafeLookRotation(dir),
                            gameObject, damageStat * 1f, 0f, RollCrit(), DamageColorIndex.Default, target ? target.gameObject : null);
                    }
                }
            }
            Plant();

            if (!standing && fixedAge >= fireEnd)
            {
                standing = true;
                PlayRobotAnim("SiegeEnd");
            }
            if (isAuthority && fixedAge >= exitTime) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            if (!standing) EndRobotAnim("SiegeEnd");
            base.OnExit();
        }

        // Once planted it sees the whole sequence through.
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Frozen;
    }

    /// <summary>Any Loader, now and then: lobs a grenade at its target (Borderlands 2's loader grenade throw, with its
    /// Throw animation and Mon_Loader_Grenade_Throw sound). 250% blast, arced to land near the target.</summary>
    public class LoaderGrenade : RobotAttack
    {
        private static GameObject grenade;
        private float duration;
        private bool thrown;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = 1.1f / attackSpeedStat;
            PlayRobotAnim("Throw", duration);
            if (!grenade) grenade = LegacyResourcesAPI.Load<GameObject>("Prefabs/Projectiles/CommandoGrenadeProjectile");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!thrown && fixedAge >= duration * 0.45f)
            {
                thrown = true;
                Sound("Mon_Loader_Grenade_Throw", "Play_commando_M2_grenade_throw");
                if (isAuthority && grenade)
                {
                    var ray = GetAimRay();
                    var size = Mathf.Max(1f, transform.localScale.x);
                    var from = characterBody.corePosition + Vector3.up * 1.4f * size + transform.right * 0.5f * size;
                    // Aim a lob: pitch the throw up, more for far targets.
                    var dir = ray.direction; var flat = new Vector3(dir.x, 0f, dir.z).normalized;
                    float lift = Mathf.Clamp(0.35f + Mathf.Max(0f, -dir.y), 0.35f, 0.9f);
                    var throwDir = (flat + Vector3.up * lift + dir * 0.3f).normalized;
                    ProjectileManager.instance.FireProjectile(grenade, from, Util.QuaternionSafeLookRotation(throwDir),
                        gameObject, damageStat * 2.5f, 400f, RollCrit());
                }
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }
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
