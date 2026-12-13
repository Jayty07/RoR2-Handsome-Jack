using System.Linq;
using HandsomeJack.Army;
using HandsomeJack.Hooks;
using HandsomeJack.Modules;
using HandsomeJack.SkillStates.Robots;
using RoR2;
using RoR2.CharacterAI;
using RoR2.Projectile;
using UnityEngine;
using UnityEngine.Networking;
using HandsomeJack.Research;

namespace HandsomeJack.Components
{
    /// <summary>
    /// A Surveyor's brain, after Borderlands 2's AIDef_ProbeRepair (server only). The Surveyor has two stances and
    /// changes between them with BL2's transform sounds (Anim_ProbeShared_SupportToCombat / CombatToSupport):
    ///   Support  a robot nearby is hurt or missing a limb: it flies over ("Move To Target", a swoop), then hangs about
    ///            it at BL2's repair offsets (7.7-10 m out, 2.6-7.7 m up, a new spot every second: Action_DeathTrap_137,
    ///            "Repair Bots") with its repair beam on it: 4% of the robot's health a second, and lost limbs digistructed
    ///            back on.
    ///   Combat   nothing needs fixing and an enemy is about: one of BL2's attacks, picked at random each time:
    ///              Sweep (Action_SweepAttack: circling the target 7.2 m out, 1.3 m up, or 8 m out, 2.6 m up), raining
    ///                plasma down on it;
    ///              Repulsor field (Action_DeathTrap_138: buzzing right round the target within 1.3 m, pulses that
    ///                shock and shove enemies away);
    ///              Dive bomb (Action_SwoopAttack: pulls out to 35-40 m, 7.7 m up, then dives, and at 30 m drops its
    ///                shock bomb, Mon_Probe_Swoop_Blast).
    ///   Otherwise it keeps formation by Jack (MoveToFormation, the master's FollowLeader / Hover drivers).
    /// It flies to the spots it picks through the master's "Maneuver" driver (BaseAI.customTarget).
    /// </summary>
    public class HJSurveyorController : MonoBehaviour
    {
        private float losTimer;
        private bool losClear;
        private CharacterBody losFriend;
        public const string ManeuverDriverName = "Maneuver";
        public const float Sight = 40f, BeamRange = 16f;

        private enum Stance { Idle, Support, Combat }
        private enum Attack { None, SweepLow, SweepHigh, Repulsor, DiveOut, DiveIn }

        private CharacterBody body;
        private BaseAI ai;
        private AISkillDriver maneuver;
        private GameObject goal;
        private Stance stance = Stance.Idle;
        private Attack attack;
        private CharacterBody friend, enemy;
        private Vector3 offset, diveFrom;
        private float think, reOffset, beam, limbTimer, attackEnd, fireTimer, orbit, transformLock;
        private bool beaming;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void OnDestroy() { if (goal) Destroy(goal); }

        private bool Setup()
        {
            if (maneuver && ai) return true;
            if (!body.master) return false;
            ai = body.master.GetComponent<BaseAI>();
            maneuver = body.master.GetComponents<AISkillDriver>().FirstOrDefault(d => d.customName == ManeuverDriverName);
            if (!goal) goal = new GameObject("HJSurveyorGoal");
            return ai && maneuver;
        }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master || !body.healthComponent || !body.healthComponent.alive) return;
            var owner = body.master.minionOwnership ? body.master.minionOwnership.ownerMaster : null;
            var army = ArmyRegistry.Find(owner);
            if (army == null || !Setup()) return;
            float dt = Time.fixedDeltaTime;
            transformLock -= dt;

            if ((think -= dt) <= 0f)
            {
                think = 0.25f;
                friend = MostInNeed(army);
                if (!friend) enemy = enemy && Alive(enemy) && Near(enemy, Sight) ? enemy : FindEnemy();
                var want = friend ? Stance.Support : (enemy && !HJTargets.PeacefulStage ? Stance.Combat : Stance.Idle);
                if (want != stance && transformLock <= 0f)
                {
                    if (want == Stance.Combat) Fx(1, body.corePosition);
                    else if (stance == Stance.Combat) Fx(2, body.corePosition);
                    stance = want; attack = Attack.None; transformLock = 0.6f;
                    StopBeam();
                }
            }

            switch (stance)
            {
                case Stance.Support: Support(dt); break;
                case Stance.Combat: Combat(dt); break;
                default: Steer(null); StopBeam(); break;
            }
        }

        // ---------------- Support ----------------

        private CharacterBody MostInNeed(JackArmy army)
        {
            CharacterBody worst = null;
            float worstScore = 0.9f;   // only bother below 90%, or for a lost limb
            float range2 = Sight * Sight;
            foreach (var r in army.robots)
            {
                var b = r.Body;
                if (!b || b == body || !b.healthComponent || !b.healthComponent.alive) continue;
                if ((b.corePosition - body.corePosition).sqrMagnitude > range2) continue;
                bool limbless = b.HasBuff(Content.JackBuffs.LegLost) || b.HasBuff(Content.JackBuffs.ArmLost);
                float score = b.healthComponent.combinedHealthFraction - (limbless ? 1f : 0f);   // limbs first
                if (score < worstScore) { worstScore = score; worst = b; }
            }
            return worst;
        }

        private void Support(float dt)
        {
            if (!friend) { Steer(null); StopBeam(); return; }
            if ((reOffset -= dt) <= 0f)
            {
                // Action_DeathTrap_137: RandomHOffset 768-1024, RandomVOffset 256-768, a new spot every second.
                reOffset = 1f;
                float a = Random.Range(0f, Mathf.PI * 2f);
                offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(7.68f, 10.24f) * 0.6f + Vector3.up * Random.Range(2.56f, 7.68f) * 0.6f;
            }
            Steer(friend.corePosition + offset);
            bool overseer = HJResearch.Has(body, Node.SurveyorOverseer);   // R&D Overseer: 50% more reach, twice as often
            // line of sight is re-checked five times a second, not every physics tick
            if ((losTimer -= dt) <= 0f || losFriend != friend)
            {
                losTimer = 0.2f;
                losFriend = friend;
                losClear = !Physics.Linecast(body.corePosition, friend.corePosition, LayerIndex.world.mask, QueryTriggerInteraction.Ignore);
            }
            bool inReach = Near(friend, BeamRange * (overseer ? 1.5f : 1f)) && losClear;
            if (!inReach) { StopBeam(); return; }
            if (!beaming) { beaming = true; if (Random.value < 0.35f) Runtime.HJSounds.Play("Mon_Probe_Vox_Repair", transform, 0.8f); }
            if ((beam -= dt) <= 0f)
            {
                beam = overseer ? 0.25f : 0.5f;
                float repair = HJResearch.Has(body, Node.SurveyorRepair) ? 1.5f : 1f;   // R&D Repair Protocols
                friend.healthComponent.Heal(friend.healthComponent.fullHealth * Tuning.SurveyorRepairFraction * 0.5f * repair, default(ProcChainMask), true);
                Fx(0, body.corePosition, friend.corePosition);
                var player = Runtime.HJAnimPlayer.Find(gameObject);
                if (player && player.Ready) player.PlayAction("Repair", 0.9f);
            }
            if ((limbTimer -= dt) <= 0f) { limbTimer = 2f; LimbSystem.RepairOneLimb(friend); }
        }

        private void StopBeam()
        {
            if (!beaming) return;
            beaming = false;
            Fx(4, body.corePosition);   // Mon_Probe_Repair_Beam_Stop
        }

        // ---------------- Combat ----------------

        private void Combat(float dt)
        {
            if (!enemy || !Alive(enemy)) { attack = Attack.None; Steer(null); return; }
            var t = enemy.corePosition;
            if (attack == Attack.None || Time.time >= attackEnd)
            {
                // AIDef_ProbeRepair: "Pick DeathTrap Or Sweeps" (Repulsor field, or one of two sweeps) and the dive bomb.
                float r = Random.value;
                attack = r < 0.3f ? Attack.SweepLow : r < 0.55f ? Attack.SweepHigh : r < 0.75f ? Attack.Repulsor : Attack.DiveOut;
                attackEnd = Time.time + (attack == Attack.DiveOut ? 8f : 4f);
                orbit = Random.Range(0f, 360f);
                fireTimer = 0.4f;
                if (attack == Attack.DiveOut)
                {
                    var away = body.corePosition - t; away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere; away.y = 0f;
                    diveFrom = t + away.normalized * Random.Range(35f, 40f) + Vector3.up * 7.68f;   // SwoopFarDistance 3500-4000, height 768
                }
            }
            switch (attack)
            {
                case Attack.SweepLow: Sweep(t, 7.2f, 1.28f, dt); break;    // Action_SweepAttack_193: Radius 720, Height 128
                case Attack.SweepHigh: Sweep(t, 8f, 2.56f, dt); break;     // Action_SweepAttack_194: Radius 800, Height 256
                case Attack.Repulsor: Repulsor(t, dt); break;
                case Attack.DiveOut:
                    Steer(diveFrom);
                    if ((body.corePosition - diveFrom).sqrMagnitude < 36f) attack = Attack.DiveIn;
                    break;
                case Attack.DiveIn:
                    Steer(t + Vector3.up * 2.56f);                          // SwoopCloseHeight 256
                    if ((body.corePosition - t).sqrMagnitude < 30f * 30f && !Physics.Linecast(body.corePosition, t, LayerIndex.world.mask))
                    {
                        DiveBomb(enemy);                                    // SwoopAttackDistances: 3000
                        attack = Attack.None; attackEnd = 0f;
                    }
                    break;
            }
        }

        private void Sweep(Vector3 t, float radius, float height, float dt)
        {
            orbit += 90f * dt;   // round the target in about four seconds
            var p = t + Quaternion.Euler(0f, orbit, 0f) * Vector3.forward * radius + Vector3.up * height;
            Steer(p);
            if ((fireTimer -= dt) <= 0f)
            {
                fireTimer = 0.5f;
                Plasma(t);
            }
        }

        private void Repulsor(Vector3 t, float dt)
        {
            // Action_DeathTrap_138: MoveRange 800, RandomHOffset 128, RandomVOffset 0-256.
            orbit += 220f * dt;
            Steer(t + Quaternion.Euler(0f, orbit, 0f) * Vector3.forward * 1.28f + Vector3.up * (1.28f + Mathf.Sin(orbit * Mathf.Deg2Rad) * 1.28f));
            if ((fireTimer -= dt) <= 0f && Vector3.Distance(body.corePosition, t) < 6f)
            {
                fireTimer = 0.5f;
                var blast = new BlastAttack
                {
                    attacker = gameObject, inflictor = gameObject, teamIndex = body.teamComponent.teamIndex,
                    position = body.corePosition, radius = 4f, baseDamage = body.damage * 0.5f, baseForce = 1400f,
                    bonusForce = Vector3.up * 300f, crit = body.RollCrit(), procCoefficient = 0.3f,
                    falloffModel = BlastAttack.FalloffModel.None, attackerFiltering = AttackerFiltering.NeverHitSelf,
                    damageType = DamageType.Shock5s
                };
                blast.Fire();
                Fx(5, body.corePosition);
            }
        }

        /// <summary>Projectile_ProbeShared_Plasma: a falling plasma ball dropped onto the target.</summary>
        private void Plasma(Vector3 at)
        {
            var proj = LoaderProjectiles.EyeBlast;
            if (!proj || !ProjectileManager.instance) return;
            var from = body.corePosition + Vector3.down * 0.3f;
            var dir = (at + Random.insideUnitSphere * 0.8f - from).normalized;
            ProjectileManager.instance.FireProjectile(new FireProjectileInfo
            {
                projectilePrefab = proj, position = from, rotation = Util.QuaternionSafeLookRotation(dir), owner = gameObject,
                damage = body.damage * 0.6f, force = 200f, crit = body.RollCrit(), useSpeedOverride = true, speedOverride = 28f
            });
            Runtime.HJSounds.Play("Mon_Loader_Eye_Attack_Fire", transform, 0.45f);
        }

        private void DiveBomb(CharacterBody target)
        {
            var at = target.footPosition;
            bool dive = HJResearch.Has(body, Node.SurveyorDive);   // R&D Dive Bomber
            float radius = dive ? 6f : Tuning.SurveyorBombRadius;
            new BlastAttack
            {
                attacker = gameObject, inflictor = gameObject, teamIndex = body.teamComponent.teamIndex,
                position = at, radius = radius, baseDamage = body.damage * Tuning.SurveyorBombDamage * (dive ? 1.5f : 1f),
                baseForce = 0f, crit = body.RollCrit(), procCoefficient = 0.5f, falloffModel = BlastAttack.FalloffModel.None,
                attackerFiltering = AttackerFiltering.NeverHitSelf, damageType = DamageType.Shock5s
            }.Fire();
            HJEffects.Spawn(HJEffects.Explosion, at, radius);
            Fx(3, at);
        }

        // ---------------- helpers ----------------

        /// <summary>Fly to a point (or, with null, hand back to the formation drivers).</summary>
        private void Steer(Vector3? point)
        {
            if (point.HasValue)
            {
                goal.transform.position = point.Value;
                ai.customTarget.gameObject = goal;
                maneuver.minDistance = 0f;
                maneuver.maxDistance = float.PositiveInfinity;
            }
            else
            {
                if (ai.customTarget.gameObject == goal) ai.customTarget.gameObject = null;
                maneuver.maxDistance = -1f;
            }
        }

        private CharacterBody FindEnemy()
        {
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(body.teamComponent.teamIndex),
                searchOrigin = body.corePosition, searchDirection = Vector3.down,
                maxDistanceFilter = Sight, maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance, filterByLoS = true
            };
            search.RefreshCandidates();
            foreach (var hb in HJTargets.Valid(search.GetResults()))
                if (hb && hb.healthComponent && hb.healthComponent.alive && hb.healthComponent.body) return hb.healthComponent.body;
            return null;
        }

        private static bool Alive(CharacterBody b) => b && b.healthComponent && b.healthComponent.alive;
        private bool Near(CharacterBody b, float r) => (b.corePosition - body.corePosition).sqrMagnitude <= r * r;

        /// <summary>A networked Surveyor effect: 0 repair beam, 1/2 transform to combat/support, 3 swoop blast,
        /// 4 beam off, 5 repulsor pulse.</summary>
        private void Fx(uint kind, Vector3 at, Vector3 start = default)
        {
            if (!HJLoaderFx.SurveyorFx) return;
            EffectManager.SpawnEffect(HJLoaderFx.SurveyorFx, new EffectData { origin = at, start = start, genericUInt = kind, scale = 1f }, true);
        }
    }

    /// <summary>
    /// What every player sees and hears of a Surveyor's brain: its green repair beam onto the robot it's fixing
    /// (Mon_Probe_Repair_Beam_Start / _Stop), its change of stance (Mon_Probe_Transform_Combat / _Support), the dive
    /// bomb's blast (Mon_Probe_Swoop_Blast) and the repulsor pulse.
    /// </summary>
    public class HJSurveyorFx : MonoBehaviour
    {
        private LineRenderer line;
        private float age, life = 0.55f;

        private void Start()
        {
            var ec = GetComponent<EffectComponent>();
            var d = ec ? ec.effectData : null;
            if (d == null) { Destroy(gameObject); return; }
            var at = d.origin;
            switch (d.genericUInt)
            {
                case 0:
                    Runtime.HJSounds.Play("Mon_Probe_Repair_Beam_Start", at, 0.55f);
                    line = HJLoaderFx.Line(transform, "RepairBeam", new Color(0.35f, 1f, 0.55f, 0.9f), 0.12f, 2);
                    line.SetPosition(0, at); line.SetPosition(1, d.start);
                    break;
                case 1: Runtime.HJSounds.Play("Mon_Probe_Transform_Combat", at, 0.9f); break;
                case 2: Runtime.HJSounds.Play("Mon_Probe_Transform_Support", at, 0.9f); break;
                case 3: Runtime.HJSounds.Play("Mon_Probe_Swoop_Blast", at, 1f); break;
                case 4: Runtime.HJSounds.Play("Mon_Probe_Repair_Beam_Stop", at, 0.5f); break;
                case 5:
                    Runtime.HJSounds.Play("Wep_Soldier_Turret_Shield_Touch", at, 0.6f);
                    var flare = Army.HJMoonshotFx.Glow(transform, "Moonshot_Huge", new Color(0.5f, 0.8f, 1f, 0.7f), 4f);
                    Destroy(flare.gameObject, 0.15f);
                    break;
            }
            Destroy(gameObject, 1.2f);
        }

        private void Update()
        {
            if (!line) return;
            age += Time.deltaTime;
            float a = Mathf.Clamp01(1f - age / life);
            line.startColor = line.endColor = new Color(0.35f, 1f, 0.55f, 0.9f * a);
            line.widthMultiplier = 0.12f * (0.6f + 0.4f * Mathf.Sin(age * 40f));
        }
    }
}
