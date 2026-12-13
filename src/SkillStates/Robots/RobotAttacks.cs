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
using HandsomeJack.Research;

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
            // Out of the gun's barrel when the model holds one (GUN Loader's gun, BUL Loader's shotgun), converging on
            // what the robot is aiming at.
            var origin = ray.origin; var dir = ray.direction;
            var guns = HandsomeJack.Runtime.HJMuzzles.Get(gameObject, "Gun");
            if (guns.Length > 0)
            {
                origin = guns[0].position;
                var at = Physics.Raycast(ray, out var hit, range, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore) ? hit.point : ray.GetPoint(range);
                var d = at - origin;
                if (d.sqrMagnitude > 0.25f) dir = d.normalized;
            }
            new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = origin,
                aimVector = dir,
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
        private float duration, interval, range = 40f, spread = 1.5f;
        private int fired, shots = 4;
        public override void OnEnter()
        {
            base.OnEnter();
            duration = 1f / attackSpeedStat;
            interval = 0.12f / attackSpeedStat;
            if (HJResearch.Has(gameObject, Node.GunMagazine)) { shots = 6; duration = Mathf.Max(duration, interval * 6f + 0.2f); }
            if (HJResearch.Has(gameObject, Node.GunMarksman)) { range = 60f; spread = 0.75f; }
            var p = HJAnimPlayer.Find(gameObject); if (p) p.MarkCombat();
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (fired < shots && fixedAge >= interval * fired)
            {
                fired++;
                var audio = Audio;
                Sound(audio ? audio.RifleShot : null, "Play_commando_M1", 0.9f);
                FireBullet(1f, range, spread);
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }
    }

    /// <summary>
    /// EXP Loader detonating (Action_AnimAttack_74/75 within ~386 units: Anim_LoaderEXP_Explode). It shudders with
    /// lightning crawling over it and shock rings rolling off it (Switch_Arcs1/2, Switch_ShockRing,
    /// Ak_Play_Mon_EXP_Loader_Suicide_PreCharge), then kills itself. The blast is its death (DeathDef_LoaderEXP's
    /// Behavior_Explode, see GameHooks), the same one it goes off with if it's shot down.
    /// </summary>
    public class ExpExplode : RobotAttack
    {
        public const float Fuse = 0.6f;
        private bool detonated;
        private float fuse = Fuse;
        public override void OnEnter()
        {
            base.OnEnter();
            if (HJResearch.Has(gameObject, Node.ExpHairTrigger)) fuse = Fuse * 0.5f;
            PlayRobotAnim("SuicideCringe");
            var fx = GetComponent<Components.HJExpLoaderFx>();
            if (fx) fx.Charge();
            else Sound("Mon_EXP_Loader_Suicide_PreCharge", "Play_commando_M2_grenade_beep");
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (characterMotor) { characterMotor.walkSpeedPenaltyCoefficient = 0.15f; }
            if (!detonated && fixedAge >= fuse)
            {
                detonated = true;
                if (isAuthority && healthComponent) healthComponent.Suicide();
            }
        }
        public override void OnExit()
        {
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            base.OnExit();
        }
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
    }

    /// <summary>
    /// WAR, Badass and Super Badass Loaders' siege mode, as in Borderlands 2 (Action_AttackLoop: Anim_LoaderWAR_ArmGun
    /// Start, Loop x15, Stop; range 1024-4096 units):
    ///   1. the whole Siege_Start wind-up plays (no firing, can't move);
    ///   2. 15 rounds over 6 s from the shoulder guns, the barrels taking turns one after another. Each round is a railgun slug from every barrel (WAR and Badass: 2,
    ///      R_/L_Gun_Barrel; Super Badass: 6, Gun_Barrel 1-3 on each side): Projectile_WARLoader, a fast (8000 units/s),
    ///      straight, direct-hit incendiary slug, not a missile. It keeps firing whether or not its target dies, switching
    ///      to any enemy nearby, and keeps shelling the last spot if nothing's left;
    ///   3. the whole Siege_End wind-down plays before it can move again.
    /// Nothing interrupts it once it starts.
    /// </summary>
    public class RocketVolley : RobotAttack
    {
        public const float FireTime = 6f, Range = 60f;
        public const int Rounds = 15;
        private static GameObject tracer, impact;
        private float startLen, endLen, fireEnd, exitTime, nextShot, retarget, interval;
        private bool stomped, firing, standing;
        private int rounds, barrels, totalRounds = Rounds;
        private float slugDamage, range = Range;
        private bool brace, heSlugs;
        private HurtBox target;
        private Vector3 lastAim;

        public override void OnEnter()
        {
            base.OnEnter();
            var player = HJAnimPlayer.Find(gameObject);
            startLen = (player && player.Has("SiegeStart") ? player.Length("SiegeStart") : 1f) * HandsomeJack.Modules.Tuning.SiegeEntryScale;
            endLen = player && player.Has("SiegeEnd") ? player.Length("SiegeEnd") : 0.8f;
            // R&D (the WAR Loader's branch only applies to WAR Loaders).
            bool war = RobotKind() == RobotType.WarLoader;
            float fireTime = war && HJResearch.Has(gameObject, Node.WarBarrage) ? 8f : FireTime;
            totalRounds = Mathf.RoundToInt(Rounds * fireTime / FireTime) * (war && HJResearch.Has(gameObject, Node.WarThunder) ? 2 : 1);
            if (war && HJResearch.Has(gameObject, Node.WarBrace)) { startLen *= 0.6f; endLen *= 0.6f; brace = true; }
            heSlugs = war && HJResearch.Has(gameObject, Node.WarSlugs);
            range = war && HJResearch.Has(gameObject, Node.WarOptics) ? 90f : Range;
            fireEnd = startLen + fireTime;
            exitTime = fireEnd + endLen;
            bool super = RobotKind() == RobotType.SuperBadassLoader;
            barrels = super ? 6 : 2;
            interval = fireTime / (totalRounds * barrels);   // one barrel at a time, walking down the row
            slugDamage = super ? 0.22f : 0.35f;   // BL2 0.1 per slug; six barrels share the Super Badass's damage
            PlayRobotAnim("SiegeStart", startLen);   // stretched to the (longer) entry time, or the Quick Brace one
            Sound("Mon_Loader_WAR_Siege_PowerUp");
            if (!tracer)
            {
                tracer = SiegeTracer();
                impact = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
            }
            var ray = GetAimRay();
            lastAim = ray.origin + ray.direction * 30f;
            legFacing = characterDirection ? characterDirection.forward : transform.forward;
            legFacing.y = 0f;
            Plant();
        }

        /// <summary>A bright slug streak for the siege railguns (Part_WARLoader_RailGun). Not the MUL-T rebar tracer: that
        /// one leaves a rebar spike stuck in whatever it hits.</summary>
        public static GameObject SiegeTracer()
        {
            return HandsomeJack.Army.HJEffects.Cached("Prefabs/Effects/Tracers/TracerCommandoBoost")
                ?? HandsomeJack.Army.HJEffects.Cached("Prefabs/Effects/Tracers/TracerCommandoDefault")
                ?? EntityStates.Commando.CommandoWeapon.FirePistol2.tracerEffectPrefab;
        }

        private Vector3 legFacing;

        /// <summary>Hold still: no walking, no drift, and the legs keep the heading it dug in with. Only the upper body
        /// turns to track the target (HJAnimPlayer swivels the torso on the hips).</summary>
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

        /// <summary>The AI's current enemy if it's alive, otherwise the nearest enemy in range and in sight.</summary>
        private HurtBox FindTarget()
        {
            var ai = characterBody && characterBody.master ? characterBody.master.GetComponent<RoR2.CharacterAI.BaseAI>() : null;
            var enemy = ai && ai.currentEnemy != null ? ai.currentEnemy.characterBody : null;
            if (enemy && enemy.healthComponent && enemy.healthComponent.alive && enemy.mainHurtBox
                && Vector3.Distance(enemy.corePosition, characterBody.corePosition) <= range)
                return enemy.mainHurtBox;
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(GetTeam()),
                searchOrigin = characterBody.corePosition,
                searchDirection = Vector3.forward,
                maxDistanceFilter = range,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = true,
                filterByDistinctEntity = true
            };
            search.RefreshCandidates();
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults()))
                if (hb && hb.healthComponent && hb.healthComponent.alive) return hb;
            return null;
        }

        /// <summary>One slug from barrel <paramref name="i"/> (they take turns), straight at the target with Borderlands 2's
        /// small aim error.</summary>
        private void FireRound(int shot)
        {
            // Borderlands 2's ArmGun_Loop sounds: the WAR (and Badass) siege fires Mon_Ultimate_Bunker_Turret_Shot,
            // the Super Badass's six barrels Mon_Loader_WAR_Cannon_Fire.
            if (barrels > 2) Sound("Mon_Loader_WAR_Cannon_Fire", "Play_commando_M1", 0.85f);
            else Sound("Mon_Ultimate_Bunker_Turret_Shot", "Play_commando_M1", 0.9f);
            if (!isAuthority) return;
            float size = Mathf.Max(1f, transform.localScale.x);
            {
                int i = shot % barrels;
                // Barrels on both shoulders; the Super Badass stacks three per side.
                float side = (i % 2 == 0) ? 1f : -1f;
                int row = i / 2;
                // From the barrel itself (R/L_Gun_Barrel sockets); the old offset if the model has no markers.
                var muzzle = HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Gun", i,
                    characterBody.corePosition + Vector3.up * (1.3f + row * 0.25f) * size + transform.right * side * 0.8f * size);
                var aim = lastAim + Random.insideUnitSphere * 1.28f;   // Error=128 units
                var dir = aim - muzzle;
                new BulletAttack
                {
                    owner = gameObject,
                    weapon = gameObject,
                    origin = muzzle,
                    aimVector = dir.normalized,
                    minSpread = 0f, maxSpread = 0f, bulletCount = 1,
                    damage = damageStat * slugDamage,
                    damageType = DamageType.IgniteOnHit,   // DmgType_Incendiary_Impact
                    falloffModel = BulletAttack.FalloffModel.None,
                    force = 300f,
                    hitMask = LayerIndex.CommonMasks.bullet,
                    isCrit = RollCrit(),
                    maxDistance = range + 10f,
                    procCoefficient = 0.5f,
                    radius = 0.4f,
                    smartCollision = true,
                    stopperMask = LayerIndex.world.mask,
                    tracerEffectPrefab = tracer,
                    hitEffectPrefab = impact,
                    hitCallback = heSlugs ? HighExplosive : BulletAttack.defaultHitCallback
                }.Fire();
            }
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
                if (rounds < totalRounds * barrels && fixedAge >= nextShot && fixedAge < fireEnd)
                {
                    nextShot += interval / attackSpeedStat;
                    FireRound(rounds);
                    rounds++;
                    if (rounds % (3 * barrels) == 0) HJSounds.Play("Wep_Missile_Explode", lastAim, 0.55f);   // the slugs' impacts
                }
            }
            Plant();

            if (!standing && fixedAge >= fireEnd)
            {
                standing = true;
                if (brace) PlayRobotAnim("SiegeEnd", endLen); else PlayRobotAnim("SiegeEnd");
            }
            if (isAuthority && fixedAge >= exitTime) outer.SetNextStateToMain();
        }

        /// <summary>R&amp;D HE Slugs: each slug also bursts in a 2 m blast where it lands.</summary>
        private bool HighExplosive(BulletAttack attack, ref BulletAttack.BulletHit hit)
        {
            bool result = BulletAttack.defaultHitCallback(attack, ref hit);
            new BlastAttack
            {
                attacker = gameObject,
                inflictor = gameObject,
                teamIndex = GetTeam(),
                position = hit.point,
                radius = 2f,
                baseDamage = attack.damage * 0.5f,
                baseForce = 200f,
                crit = attack.isCrit,
                procCoefficient = 0.3f,
                falloffModel = BlastAttack.FalloffModel.None,
                attackerFiltering = AttackerFiltering.NeverHitSelf,
                damageType = DamageType.Generic
            }.Fire();
            HJEffects.Spawn(HJEffects.Explosion, hit.point, 2f);
            return result;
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

    /// <summary>
    /// WAR, Badass and Super Badass Loaders' eye blast (Anim_LoaderShared_EyeBlast / Anim_LoaderSuperBadass_EyeBlast,
    /// range 512-3072 units): an electric ball from the eye, Projectile_Loader_EyeBlast: 4000 units/s, 256-unit shock
    /// blast with a kick, 250%. Flies with Mon_Loader_Eye_Projectile and bursts with Mon_Loader_Eye_Attack_Explode.
    /// </summary>
    public class LoaderEyeBlast : RobotAttack
    {
        private float duration;
        private bool fired;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = 0.9f / attackSpeedStat;
            PlayRobotAnim("LaserStart", duration);
            Sound("Mon_Loader_PwrUp_Eye");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!fired && fixedAge >= duration * 0.5f)
            {
                fired = true;
                Sound("Mon_Loader_Eye_Attack_Fire", "Play_mage_m1_shoot");
                if (isAuthority && LoaderProjectiles.EyeBlast)
                {
                    var ray = GetAimRay();
                    float size = Mathf.Max(1f, transform.localScale.x);
                    ProjectileManager.instance.FireProjectile(new FireProjectileInfo
                    {
                        projectilePrefab = LoaderProjectiles.EyeBlast,
                        position = HandsomeJack.Runtime.HJMuzzles.Eye(gameObject, ray.direction, characterBody.corePosition + Vector3.up * 1.6f * size + ray.direction * 0.6f * size),
                        rotation = Util.QuaternionSafeLookRotation(ray.direction),
                        owner = gameObject,
                        damage = damageStat * 2.5f,
                        force = 3000f,
                        crit = RollCrit(),
                        useSpeedOverride = true,
                        speedOverride = 40f
                    });
                }
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }
    }

    /// <summary>
    /// Badass Loader's back pods (Action_AttackLoop with the JET Loader's Anim_JETLoader_BackPod, 3 loops, range
    /// 1100-4000 units): each loop throws a rocket from each pod straight at the target (Projectile_JetRocket, no homing),
    /// with Mon_Loader_JET_Barrage_Fire.
    /// </summary>
    public class LoaderBackPod : RobotAttack
    {
        private const int BaseLoops = 3;
        private int Loops = BaseLoops;
        private float interval, start;
        private int fired;

        public override void OnEnter()
        {
            base.OnEnter();
            if (HJResearch.Has(gameObject, Node.HeavyBackPod)) Loops = 5;
            interval = 0.45f / attackSpeedStat;
            start = 0.35f / attackSpeedStat;
            PlayRobotAnim("Throw", start + interval * Loops);
            Sound("Mon_Loader_Spawn_Box");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (fired < Loops && fixedAge >= start + interval * fired)
            {
                fired++;
                Sound("Mon_Loader_JET_Barrage_Fire", "Play_commando_M2_grenade_throw");
                if (isAuthority && LoaderProjectiles.JetRocket)
                {
                    float size = Mathf.Max(1f, transform.localScale.x);
                    var ray = GetAimRay();
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var pod = HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Pod", side < 0 ? 1 : 0,
                            characterBody.corePosition + Vector3.up * 1.4f * size + transform.right * side * 0.9f * size);
                        var aim = ray.origin + ray.direction * 30f + Random.insideUnitSphere * 1f;   // Error=100 units
                        ProjectileManager.instance.FireProjectile(LoaderProjectiles.JetRocket, pod, Util.QuaternionSafeLookRotation(aim - pod),
                            gameObject, damageStat * 1.2f, 300f, RollCrit());
                    }
                }
            }
            if (isAuthority && fixedAge >= start + interval * Loops + 0.4f / attackSpeedStat) outer.SetNextStateToMain();
        }
    }

    /// <summary>Projectiles for the loaders' Borderlands 2 attacks, cloned from vanilla ones and given BL2 sounds.</summary>
    public static class LoaderProjectiles
    {
        public static GameObject EyeBlast, JetRocket;

        public static void Init()
        {
            EyeBlast = Modules.Prefabs.Clone("Prefabs/Projectiles/MageLightningboltBasic", "HJLoaderEyeBlast");
            if (EyeBlast)
            {
                var ex = EyeBlast.GetComponent<ProjectileImpactExplosion>();
                if (ex) ex.blastRadius = 2.56f;
                var snd = EyeBlast.AddComponent<HJProjectileSound>();
                snd.loopEvent = "Mon_Loader_Eye_Projectile"; snd.explodeEvent = "Mon_Loader_Eye_Attack_Explode";
                R2API.ContentAddition.AddProjectile(EyeBlast);
            }
            JetRocket = Modules.Prefabs.Clone("Prefabs/Projectiles/ToolbotGrenadeLauncherProjectile", "HJLoaderJetRocket");
            if (JetRocket)
            {
                JetRocket.AddComponent<HJProjectileSound>().explodeEvent = "Wep_Missile_Explode";
                R2API.ContentAddition.AddProjectile(JetRocket);
            }
        }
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
            duration = 1.65f / attackSpeedStat;   // the 2.27 s Throw clip at about 1.4x (was 1.1 s, about 2x)
            PlayRobotAnim("Throw", duration);
            if (!grenade) grenade = HandsomeJack.Army.HJEffects.Cached("Prefabs/Projectiles/CommandoGrenadeProjectile");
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
                    float coefficient = RobotKind() == RobotType.GunLoader && HJResearch.Has(gameObject, Node.GunGrenadier) ? 5f : 2.5f;
                    ProjectileManager.instance.FireProjectile(grenade, from, Util.QuaternionSafeLookRotation(throwDir),
                        gameObject, damageStat * coefficient, 400f, RollCrit());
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
            FireBullet(0.6f, 20f, 8f, count: HJResearch.Has(gameObject, Node.BulBuckshot) ? 8 : 6, proc: 0.5f);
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
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults())) { first = hb; break; }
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
