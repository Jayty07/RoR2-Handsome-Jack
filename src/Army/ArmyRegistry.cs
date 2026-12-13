using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using HandsomeJack.Research;
using HandsomeJack.SkillStates.Robots;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Army
{
    internal enum ArrivalKind { Moonshot, ConstructorDigistruct, QuickDigistruct }

    internal class RobotEntry
    {
        public CharacterMaster master;
        public RobotType type;
        public bool countsTowardCap;
        public CharacterMaster builtBy; // the Constructor that digistructed it, if any
        public Stage stage;             // the stage it was spawned on

        public CharacterBody Body => master ? master.GetBody() : null;
        public bool Alive
        {
            get
            {
                var b = Body;
                return b && b.healthComponent && b.healthComponent.alive;
            }
        }
    }

    /// <summary>One Jack's army. Server only.</summary>
    internal class JackArmy
    {
        public readonly CharacterMaster owner;
        public readonly List<RobotEntry> robots = new List<RobotEntry>();
        public int pendingCapSlots;

        public CharacterBody currentMark;
        public CharacterBody lastAttacker;
        public float lastAttackedTime = -100f;
        public Stage lastDeployStage;
        public CharacterMaster heavy;
        public CharacterMaster constructor;

        public JackArmy(CharacterMaster owner)
        {
            this.owner = owner;
            if (owner.inventory) owner.inventory.onInventoryChanged += SyncInventories;
        }

        public void Detach()
        {
            if (owner && owner.inventory) owner.inventory.onInventoryChanged -= SyncInventories;
        }

        public void Cleanup() => robots.RemoveAll(r => !r.Alive);

        public int CapUsed()
        {
            Cleanup();
            return pendingCapSlots + robots.Count(r => r.countsTowardCap);
        }

        public int Cap => HJResearch.Cap(owner);
        public int FreeSlots => Mathf.Max(0, Cap - CapUsed());

        public void SyncInventories()
        {
            if (!NetworkServer.active || !owner || !owner.inventory) return;
            foreach (var r in robots)
                if (r.master && r.master.inventory) ArmyRegistry.CopyItems(owner.inventory, r.master.inventory);
        }

        public void KillAll(System.Predicate<RobotEntry> which = null)
        {
            foreach (var r in robots.ToArray())
            {
                if (which != null && !which(r)) continue;
                if (r.master) r.master.TrueKill();
            }
            robots.RemoveAll(r => !r.master || which == null || which(r));
        }
    }

    /// <summary>Server-side army bookkeeping, spawning and orders.</summary>
    internal static class ArmyRegistry
    {
        private static readonly Dictionary<CharacterMaster, JackArmy> armies = new Dictionary<CharacterMaster, JackArmy>();

        public static IEnumerable<JackArmy> All => armies.Values;

        public static JackArmy Find(CharacterMaster owner)
        {
            if (!owner) return null;
            return armies.TryGetValue(owner, out var a) ? a : null;
        }

        public static JackArmy GetOrCreate(CharacterMaster owner)
        {
            if (!owner) return null;
            if (!armies.TryGetValue(owner, out var army))
            {
                army = new JackArmy(owner);
                armies[owner] = army;
            }
            return army;
        }

        public static void Clear()
        {
            foreach (var a in armies.Values) a.Detach();
            armies.Clear();
        }

        // ---------- Items ----------

        public static bool ItemFilter(ItemIndex index)
        {
            var def = ItemCatalog.GetItemDef(index);
            if (!def) return false;
            if (def.ContainsTag(ItemTag.AIBlacklist) || def.ContainsTag(ItemTag.CannotCopy)) return false;
            if (JackConfig.IsBlacklisted(def.name)) return false;
            return true;
        }

        /// <summary>
        /// Robots get Jack's items at half effectiveness: half of each stack, rounded up, so a single item still gives
        /// its effect (anything that's guaranteed at one stack stays guaranteed) and further stacks count half.
        /// </summary>
        public static void CopyItems(Inventory from, Inventory to)
        {
            if (!from || !to) return;
            // R&D Item Sync 2.0: three quarters of each stack, rounded up.
            bool sync = HJResearch.Has(from.GetComponent<CharacterMaster>(), Node.ArmyItemSync);
            for (int i = 0; i < ItemCatalog.itemCount; i++)
            {
                var index = (ItemIndex)i;
                int n = from.GetItemCount(index);
                int want = ItemFilter(index) ? (sync ? (3 * n + 3) / 4 : (n + 1) / 2) : 0;
                int have = to.GetItemCount(index);
                if (want > have) to.GiveItem(index, want - have);
                else if (want < have && ItemFilter(index)) to.RemoveItem(index, have - want);
            }
        }

        // ---------- Clearance pool ----------

        private static readonly (RobotType type, int weight)[][] pools =
        {
            new[] { (RobotType.GunLoader, 100) },
            new[] { (RobotType.GunLoader, 70), (RobotType.ExpLoader, 30) },
            new[] { (RobotType.GunLoader, 50), (RobotType.ExpLoader, 25), (RobotType.WarLoader, 25) },
            new[] { (RobotType.GunLoader, 35), (RobotType.ExpLoader, 20), (RobotType.WarLoader, 25), (RobotType.BulLoader, 20) },
            new[] { (RobotType.GunLoader, 25), (RobotType.ExpLoader, 20), (RobotType.WarLoader, 25), (RobotType.BulLoader, 15), (RobotType.IonLoader, 15) },
        };
        private const int ConstructorSurveyorWeight = 15;

        public static RobotType RollPool(int clearance, bool includeSurveyor)
        {
            var pool = pools[Mathf.Clamp(clearance, 1, 5) - 1].ToList();
            if (includeSurveyor) pool.Add((RobotType.Surveyor, ConstructorSurveyorWeight));
            int total = pool.Sum(p => p.weight);
            int roll = Random.Range(0, total);
            foreach (var p in pool)
            {
                if (roll < p.weight) return p.type;
                roll -= p.weight;
            }
            return RobotType.GunLoader;
        }

        // ---------- Spawning ----------

        /// <summary>Spawns a robot right away, owned by the army, and plays its arrival sequence.</summary>
        public static CharacterMaster SpawnNow(JackArmy army, RobotType type, Vector3 position, ArrivalKind arrival, CharacterMaster builtBy = null)
        {
            if (!NetworkServer.active || army == null || !army.owner) return null;
            var def = RobotCatalog.Get(type);
            if (def == null || !def.master) return null;
            var ownerBody = army.owner.GetBody();

            var facing = ownerBody ? position - ownerBody.footPosition : Vector3.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;

            var master = new MasterSummon
            {
                masterPrefab = def.master,
                position = position,
                rotation = Quaternion.LookRotation(facing),
                summonerBodyObject = ownerBody ? ownerBody.gameObject : null,
                ignoreTeamMemberLimit = true,
                teamIndexOverride = army.owner.teamIndex,
                useAmbientLevel = null
            }.Perform();
            if (!master) return null;

            // A Constructor's builds count toward Jack's cap (it builds only while there's room); things other robots make
            // (Saturn's Surveyors, turrets) don't.
            var builder = builtBy ? builtBy.GetBody() : null;
            var builderRobot = builder ? builder.GetComponent<Components.HJRobot>() : null;
            bool counts = def.countsTowardCap && (builtBy == null || (builderRobot && builderRobot.type.IsConstructor()));
            CopyItems(army.owner.inventory, master.inventory);
            army.robots.Add(new RobotEntry
            {
                master = master,
                type = type,
                countsTowardCap = counts,
                builtBy = builtBy,
                stage = Stage.instance
            });

            var body = master.GetBody();
            if (body)
            {
                if (builtBy && !counts) body.AddBuff(JackBuffs.ConstructorBuild);   // left out of the HUD's count
                var esm = EntityStateMachine.FindByCustomName(body.gameObject, "Body");
                if (esm)
                {
                    float duration = arrival == ArrivalKind.Moonshot ? Tuning.MoonshotStandUp
                        : arrival == ArrivalKind.ConstructorDigistruct ? Tuning.ConstructorDigistructTime
                        : Tuning.QuickDigistructTime;
                    if (HJResearch.Has(army.owner, Node.ArmyDigistruct)) duration *= 0.6f;   // R&D Rapid Digistruct
                    esm.SetNextState(new RobotArrival { duration = duration, moonshot = arrival == ArrivalKind.Moonshot, fromConstructor = arrival == ArrivalKind.ConstructorDigistruct });
                }
            }
            return master;
        }

        /// <summary>
        /// A Moonbase shot from Helios: a ground warning, a heavy landing that damages enemies, then the robot stands up.
        /// </summary>
        public static void Moonshot(JackArmy army, RobotType type, Vector3 ground, float impactDamageCoefficient, System.Action<CharacterMaster> onLanded = null)
        {
            if (!NetworkServer.active || army == null) return;
            var def = RobotCatalog.Get(type);
            bool reserves = def != null && def.countsTowardCap;
            if (reserves) army.pendingCapSlots++;
            HJRunner.Run(MoonshotRoutine(army, type, ground, impactDamageCoefficient, reserves, onLanded));
        }

        private static IEnumerator MoonshotRoutine(JackArmy army, RobotType type, Vector3 ground, float impactCoefficient, bool reserved, System.Action<CharacterMaster> onLanded)
        {
            if (!JackConfig.ReducedEffects.Value)
                HJEffects.Spawn(HJEffects.MoonshotWarning, ground, Tuning.MoonshotRadius);
            // Borderlands 2's moonshot: a streak dropping steeply out of the sky, from a random side.
            var from = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(25f, 45f);
            HJMoonshotFx.SpawnFall(ground, ground + from + Vector3.up * 160f, Tuning.MoonshotWarning);

            yield return new WaitForSeconds(Tuning.MoonshotWarning);
            if (reserved) army.pendingCapSlots = Mathf.Max(0, army.pendingCapSlots - 1);
            if (!army.owner) yield break;

            var ownerBody = army.owner.GetBody();
            if (HJResearch.Has(army.owner, Node.ArmyDigistruct)) impactCoefficient *= 1.5f;   // R&D Rapid Digistruct
            if (ownerBody && impactCoefficient > 0f)
            {
                new BlastAttack
                {
                    attacker = ownerBody.gameObject,
                    inflictor = ownerBody.gameObject,
                    teamIndex = army.owner.teamIndex,
                    position = ground,
                    radius = Tuning.MoonshotRadius,
                    baseDamage = ownerBody.damage * impactCoefficient,
                    baseForce = 1200f,
                    bonusForce = Vector3.up * 600f,
                    crit = ownerBody.RollCrit(),
                    procCoefficient = 1f,
                    falloffModel = BlastAttack.FalloffModel.None,
                    attackerFiltering = AttackerFiltering.NeverHitSelf,
                    damageColorIndex = DamageColorIndex.Default,
                    damageType = DamageType.Generic
                }.Fire();
            }
            HJMoonshotFx.SpawnImpact(ground, Tuning.MoonshotRadius);
            if (!JackConfig.ReducedEffects.Value)
                HJEffects.Spawn(HJEffects.MoonshotImpact, ground, Tuning.MoonshotRadius);

            var master = SpawnNow(army, type, ground, ArrivalKind.Moonshot);
            onLanded?.Invoke(master);
        }

        // ---------- Orders from Jack's skills ----------

        /// <summary>Call Loader: the loader picked from the roster, or a roll of the Clearance pool for Surprise Me.</summary>
        public static void CallLoader(CharacterBody jack, Vector3 ground, RosterEntry entry = RosterEntry.Surprise)
        {
            var army = GetOrCreate(jack.master);
            if (army == null) return;
            if (entry == RosterEntry.Saturn)
            {
                // Saturn doesn't take a slot, and only one is ever down at a time.
                if (army.robots.Any(r => r != null && r.type == RobotType.Saturn && r.master)) return;
                Moonshot(army, RobotType.Saturn, ground, Tuning.MoonshotDamage * 3f);
                return;
            }
            if (army.FreeSlots <= 0 && !RecycleOldest(army)) return;   // only loaders still in flight fill the cap
            if (entry != RosterEntry.Surprise)
            {
                Moonshot(army, LoaderRoster.Type(entry), ground, Tuning.MoonshotDamage);
                return;
            }
            var type = RollPool(Tuning.Clearance(Tuning.StageNumber), includeSurveyor: false);
            // Secret: from the second loop on (one loop cleared), a summon now and then brings Saturn down instead
            // (one at a time; he doesn't take a slot).
            if (Run.instance && Run.instance.loopClearCount >= 1 && Random.value < Tuning.SaturnChance
                && !army.robots.Any(r => r != null && r.type == RobotType.Saturn && r.master))
            {
                Moonshot(army, RobotType.Saturn, ground, Tuning.MoonshotDamage * 3f);
                return;
            }
            Moonshot(army, type, ground, Tuning.MoonshotDamage);
        }

        /// <summary>
        /// Recycles Jack's oldest cap-counting robot to make room for a new one: it blows its own circuits in a burst of
        /// sparks and drops dead. Saturn and turrets don't take slots and are never recycled. Returns false if
        /// there was nothing to recycle (the cap is held by robots still falling from the sky).
        /// </summary>
        /// <summary>How much a robot is worth keeping when the army is over its cap (lowest goes first).</summary>
        private static int Worth(RobotType t)
        {
            switch (t)
            {
                case RobotType.Surveyor: return 0;
                case RobotType.GunLoader: case RobotType.ExpLoader: return 1;
                case RobotType.BulLoader: case RobotType.IonLoader: return 2;
                case RobotType.WarLoader: return 3;
                case RobotType.BadassLoader: return 4;
                case RobotType.SuperBadassLoader: return 5;
                default: return 6;
            }
        }

        private static float capCheck;

        /// <summary>Server, every second: an army over its cap (the cap went down, or builds arrived together) loses its
        /// least powerful robot, the oldest of those first, until it fits.</summary>
        private static readonly List<JackArmy> capArmies = new List<JackArmy>();

        public static void CapWatch()
        {
            if (!NetworkServer.active || (capCheck -= Time.fixedDeltaTime) > 0f) return;
            capCheck = 1f;
            capArmies.Clear();
            capArmies.AddRange(armies.Values);
            foreach (var army in capArmies)
            {
                if (army == null || !army.owner) continue;
                army.Cleanup();
                int over = -army.Cap;
                foreach (var r in army.robots) if (r != null && r.countsTowardCap && r.Alive) over++;
                for (; over > 0; over--)
                {
                    // the least powerful, and of those the oldest (first in the list)
                    RobotEntry victim = null;
                    int worst = int.MaxValue;
                    foreach (var r in army.robots)
                    {
                        if (r == null || !r.countsTowardCap || !r.Alive) continue;
                        int w = Worth(r.type);
                        if (w < worst) { worst = w; victim = r; }
                    }
                    if (victim == null) break;
                    Scrap(army, victim);
                }
            }
        }

        private static void Scrap(JackArmy army, RobotEntry r)
        {
            army.robots.Remove(r);
            var body = r.Body;
            if (body)
            {
                var pop = HandsomeJack.Army.HJEffects.Cached("Prefabs/Effects/OmniEffect/OmniExplosionVFXQuick");
                if (pop) EffectManager.SpawnEffect(pop, new EffectData { origin = body.corePosition, scale = body.radius * 2f }, true);
            }
            if (r.master) r.master.TrueKill();
        }

        public static bool RecycleOldest(JackArmy army)
        {
            army.Cleanup();
            var oldest = army.robots.FirstOrDefault(r => r != null && r.countsTowardCap && r.Alive);   // the list is in spawn order
            if (oldest == null) return false;
            army.robots.Remove(oldest);
            var body = oldest.Body;
            if (body)
            {
                var pop = HandsomeJack.Army.HJEffects.Cached("Prefabs/Effects/OmniEffect/OmniExplosionVFXQuick");
                if (pop) EffectManager.SpawnEffect(pop, new EffectData { origin = body.corePosition, scale = body.radius * 2f }, true);
            }
            if (oldest.master) oldest.master.TrueKill();
            return true;
        }

        public static void InitialDeployment(JackArmy army)
        {
            if (army == null || !army.owner) return;
            var body = army.owner.GetBody();
            if (!body) return;
            int count = Mathf.Min(army.Cap / 2, army.FreeSlots);
            for (int i = 0; i < count; i++)
                Moonshot(army, RobotType.GunLoader, AimPoint.Ring(body.footPosition, 5f, 10f), Tuning.MoonshotDamage);
        }

        public static void SurveyorSwarm(CharacterBody jack)
        {
            var army = GetOrCreate(jack.master);
            if (army == null) return;
            int count = Mathf.Min(Tuning.SurveyorSwarmCount + (HJResearch.Has(jack.master, Node.SurveyorSwarm) ? 2 : 0), army.FreeSlots);
            for (int i = 0; i < count; i++)
            {
                var pos = jack.corePosition + Random.onUnitSphere * 2f + Vector3.up * 2f;
                var m = SpawnNow(army, RobotType.Surveyor, pos, ArrivalKind.QuickDigistruct);
                if (m) m.gameObject.AddComponent<HJTimedMaster>().lifetime = Tuning.SurveyorLifetime;
            }
        }

        /// <summary>R&amp;D Field Promotion: a robot is rebuilt in place as a bigger one (it keeps its slot).</summary>
        public static void Promote(CharacterBody robot, RobotType into)
        {
            if (!NetworkServer.active || !robot || !robot.master) return;
            var army = Find(HJResearch.Owner(robot));
            if (army == null) return;
            var entry = army.robots.FirstOrDefault(r => r != null && r.master == robot.master);
            if (entry == null) return;
            army.robots.Remove(entry);
            var at = robot.footPosition;
            HandsomeJack.Runtime.HJSounds.Play("Mon_Loader_Spawn_Box", at, 1f);
            robot.master.TrueKill();
            var m = SpawnNow(army, into, at, ArrivalKind.QuickDigistruct);
            if (!m) return;
            var e = army.robots.FirstOrDefault(r => r.master == m);
            if (e != null) e.countsTowardCap = entry.countsTowardCap;
        }

        public static void DigiJackDecoy(CharacterBody jack)
        {
            var army = GetOrCreate(jack.master);
            if (army == null) return;
            var m = SpawnNow(army, RobotType.DigiJack, jack.footPosition, ArrivalKind.QuickDigistruct);
            if (m) m.gameObject.AddComponent<HJTimedMaster>().lifetime = Tuning.DigiJackLifetime;
        }

        public static void ConstructorDrop(CharacterBody jack, Vector3 ground)
        {
            var army = GetOrCreate(jack.master);
            if (army == null) return;
            // One Constructor at a time: calling another destroys the old one. Everything it built stays, now on its own
            // (no longer the old Constructor's builds, so the new one starts its own count).
            var old = army.constructor;
            if (old)
            {
                foreach (var r in army.robots)
                    if (r.builtBy == old) r.builtBy = null;
                old.TrueKill();
            }
            // The Badass Constructor is the Constructor branch's R&D capstone.
            var constructorType = HJResearch.Has(jack.master, Node.ConstructorBadass) ? RobotType.BadassConstructor : RobotType.Constructor;
            Moonshot(army, constructorType, ground, Tuning.MoonshotDamage, m => { army.constructor = m; });

            // A heavy escort, once R&D has authorized one: the Super Badass Loader if researched, else the Badass Loader.
            bool super = HJResearch.Has(jack.master, Node.HeavySuperBadass), badass = HJResearch.Has(jack.master, Node.HeavyBadass);
            if (super || badass)
            {
                var heavyType = super ? RobotType.SuperBadassLoader : RobotType.BadassLoader;
                Moonshot(army, heavyType, AimPoint.Ring(ground, 5f, 7f), Tuning.MoonshotDamage, m => { army.heavy = m; });
            }
        }

        /// <summary>Called by a Constructor: digistructs one build. Constructors build GUN Loaders, and EXP Loaders once unlocked.</summary>
        public static CharacterMaster ConstructorBuild(JackArmy army, CharacterMaster constructor, Vector3 near, float ringMin = 4f, float ringMax = 6f)
        {
            int clearance = Tuning.Clearance(Tuning.StageNumber);
            bool expUnlocked = clearance >= RobotCatalog.Get(RobotType.ExpLoader).unlockClearance;
            var type = expUnlocked && Random.value < 0.35f ? RobotType.ExpLoader : RobotType.GunLoader;
            // The Badass Constructor builds from Borderlands 2's PopDef_LoaderMix_ConstructorBadass: GUN, BUL and Badass
            // Loaders among others (only the kinds Jack has unlocked).
            var cb = constructor ? constructor.GetBody() : null;
            var cr = cb ? cb.GetComponent<Components.HJRobot>() : null;
            if (cr && cr.type == RobotType.BadassConstructor)
            {
                var mix = new List<(RobotType type, int weight)> { (RobotType.GunLoader, 40), (RobotType.ExpLoader, 20), (RobotType.BulLoader, 25), (RobotType.BadassLoader, 15) };
                mix.RemoveAll(m => RobotCatalog.Get(m.type) == null || clearance < RobotCatalog.Get(m.type).unlockClearance
                    || (m.type == RobotType.BadassLoader && !HJResearch.Has(army.owner, Node.HeavyBadass)));   // Badass builds need the R&D authorization
                int total = 0; foreach (var m in mix) total += m.weight;
                int roll = Random.Range(0, Mathf.Max(1, total));
                foreach (var m in mix) { if (roll < m.weight) { type = m.type; break; } roll -= m.weight; }
            }
            return SpawnNow(army, type, AimPoint.Ring(near, ringMin, ringMax), ArrivalKind.ConstructorDigistruct, constructor);
        }

        /// <summary>Called by a Constructor now and then: digistructs a Surveyor above it, on top of its Loader builds.</summary>
        public static CharacterMaster ConstructorBuildSurveyor(JackArmy army, CharacterMaster constructor, Vector3 near, float height)
        {
            return SpawnNow(army, RobotType.Surveyor, near + Vector3.up * height, ArrivalKind.ConstructorDigistruct, constructor);
        }

        public static void SelfDestruct(CharacterBody jack)
        {
            var army = Find(jack.master);
            if (army == null) return;
            army.Cleanup();
            var mark = army.currentMark && army.currentMark.healthComponent && army.currentMark.healthComponent.alive ? army.currentMark : null;
            foreach (var r in army.robots)
            {
                if (r.type.IsConstructor() || r.type == RobotType.DigiJack) continue;
                var body = r.Body;
                if (!body) continue;
                var robot = body.GetComponent<HJRobot>();
                if (robot) robot.selfDestructing = true;
                var esm = EntityStateMachine.FindByCustomName(body.gameObject, "Body");
                if (esm) esm.SetInterruptState(new RobotSelfDestructDash { target = mark }, EntityStates.InterruptPriority.Death);
            }
        }

        public static void FastTravelSwap(GameObject robotObject, Vector3 destination)
        {
            if (!robotObject) return;
            var body = robotObject.GetComponent<CharacterBody>();
            if (!body) return;
            #pragma warning disable CS0618 // the replacement overload named in the warning is not public in this game version
            TeleportHelper.TeleportBody(body, destination);
            #pragma warning restore CS0618
            body.AddTimedBuff(JackBuffs.FastTravelShield, Tuning.FastTravelShieldDuration);
        }

        // ---------- Stage and death ----------

        public static void OnStageBegin()
        {
            foreach (var army in armies.Values)
            {
                // Only robots from earlier stages: event order relative to Jack's spawn isn't guaranteed.
                var current = Stage.instance;
                army.KillAll(r => r.stage != current);
                army.currentMark = null;
                army.lastAttacker = null;
                army.heavy = null;
                army.constructor = null;
            }
        }

        public static void OnJackDied(CharacterMaster owner)
        {
            var army = Find(owner);
            if (army == null) return;
            HJRunner.Delay(Tuning.PowerDownDelay, () =>
            {
                // A revive item gives Jack a new body; then the army keeps going.
                var body = owner ? owner.GetBody() : null;
                if (body && body.healthComponent && body.healthComponent.alive) return;
                army.KillAll();
            });
        }
    }
}
