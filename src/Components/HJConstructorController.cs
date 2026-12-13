using HandsomeJack.Content;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using HandsomeJack.Research;

namespace HandsomeJack.Components
{
    /// <summary>
    /// A Constructor holds its landing spot and digistructs Loaders under its build beam (Borderlands 2 style).
    /// Constructor: up to 6 builds, one at a time. Badass Constructor: up to 12, three at a time.
    /// Builds are GUN Loaders, plus EXP Loaders once unlocked; they ignore Jack's cap and break down when it leaves.
    /// A Constructor that replaces another takes over its surviving builds; they count toward the limits.
    /// Now and then it also builds a Surveyor as an extra (not counted toward the Loader builds; 2 live at most, 4 for the Badass).
    /// When its time is up it starts nothing new, finishes whatever it's in the middle of (a nuke sequence, rocket
    /// volley, ground blast, laser or build) and only then leaves (at most 45 s late, in case something hangs).
    /// Server only (the beams and animations run on every client from the builds' arrival state).
    /// </summary>
    public class HJConstructorController : MonoBehaviour
    {
        private CharacterBody body;
        private HJRobot robot;
        private float age;
        private float nextBuild = Tuning.ConstructorFirstBuild;
        private int built;

        private void Awake()
        {
            body = GetComponent<CharacterBody>();
            robot = GetComponent<HJRobot>();
        }

        private bool Badass => robot && robot.type == Content.RobotType.BadassConstructor;

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master) return;
            var owner = body.master.minionOwnership ? body.master.minionOwnership.ownerMaster : null;
            var army = ArmyRegistry.Find(owner);
            if (army == null) return;

            age += Time.fixedDeltaTime;   // no time limit: it stays until it's destroyed or replaced by the next Constructor Drop

            if (!Badass) TurretUpkeep(army);

            FieldRepairs(army);
            int maxBuilds = Badass ? Tuning.BadassConstructorBuilds : Tuning.ConstructorBuilds;
            int perCycle = Badass ? Tuning.BadassConstructorPerCycle : 1;
            if (HJResearch.Has(body, Node.ConstructorMass)) { perCycle++; maxBuilds = Mathf.CeilToInt(maxBuilds * 1.5f); }   // R&D Mass Production
            if (age < nextBuild) return;
            army.Cleanup();
            // Limits are on what it has standing: when its builds are destroyed it builds more.
            int live = 0, liveSurveyors = 0;
            foreach (var r in army.robots)
            {
                if (r.builtBy != body.master || r.type.IsTurret()) continue;   // its turrets aren't Loader builds
                if (r.type == Content.RobotType.Surveyor) liveSurveyors++;
                else live++;
            }
            built = live;
            if (army.FreeSlots <= 0) return;   // its builds count toward Jack's cap: it builds until the army is full

            float size = Badass ? 2f : 1f;
            for (int i = 0; i < perCycle && built < maxBuilds && army.FreeSlots > 0; i++)
            {
                ArmyRegistry.ConstructorBuild(army, body.master, body.footPosition, 4f * size, 6.5f * size);
                built++;
            }
            // Surveyors on top: it keeps up to 2 (Badass: 4) flying, building one a cycle until it has them.
            int maxSurveyors = Badass ? Tuning.BadassConstructorMaxSurveyors : Tuning.ConstructorMaxSurveyors;
            if (liveSurveyors < maxSurveyors && army.FreeSlots > 0)
                ArmyRegistry.ConstructorBuildSurveyor(army, body.master, body.footPosition, 3f * size);
            nextBuild = age + Tuning.ConstructorBuildInterval * (HJResearch.Has(body, Node.ConstructorRapid) ? 0.7f : 1f);   // R&D Rapid Build
        }

        private float repairTimer;

        /// <summary>R&amp;D Field Repairs: the army's robots within 10 m heal 2% of max health a second.</summary>
        private void FieldRepairs(JackArmy army)
        {
            if ((repairTimer -= Time.fixedDeltaTime) > 0f) return;
            repairTimer = 0.5f;
            if (!HJResearch.Has(body, Node.ConstructorFieldRepair)) return;
            float r = 10f * (Badass ? 2f : 1f);
            foreach (var entry in army.robots)
            {
                var b = entry != null ? entry.Body : null;
                if (!b || b == body || !b.healthComponent || !b.healthComponent.alive) continue;
                if ((b.corePosition - body.corePosition).sqrMagnitude > r * r) continue;
                b.healthComponent.Heal(b.healthComponent.fullHealth * 0.01f, default(ProcChainMask), true);
            }
        }

        // ---- its turret (BL2 GD_ConstructorTurret: Flag_CanSpawnTurret / Flag_TurretCurrentlySpawned, one at a time) ----
        public const float TurretFirst = 3f, TurretRebuild = 20f;
        private CharacterMaster turret;
        private float nextTurret = TurretFirst;
        private bool turretUp;

        /// <summary>Keeps one Constructor Turret standing beside it: builds it a few seconds after landing, and builds a
        /// new one 20 s after the last is destroyed.</summary>
        private void TurretUpkeep(JackArmy army)
        {
            var tb = turret ? turret.GetBody() : null;
            if (tb && tb.healthComponent && tb.healthComponent.alive) { turretUp = true; return; }
            if (turretUp) { turretUp = false; turret = null; nextTurret = age + TurretRebuild; }
            if (age < nextTurret) return;
            // On the ground a few metres out, toward what it's fighting if it has a target.
            var ai = body.master.GetComponent<RoR2.CharacterAI.BaseAI>();
            var enemy = ai && ai.currentEnemy != null ? ai.currentEnemy.characterBody : null;
            var toward = enemy ? (enemy.corePosition - body.footPosition) : body.transform.forward;
            toward.y = 0f;
            if (toward.sqrMagnitude < 0.01f) toward = body.transform.forward;
            var spot = body.footPosition + toward.normalized * 5f + Quaternion.Euler(0f, 90f, 0f) * toward.normalized * Random.Range(-2.5f, 2.5f);
            if (Physics.Raycast(spot + Vector3.up * 6f, Vector3.down, out var hit, 14f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)) spot = hit.point;
            else spot = AimPoint.Ring(body.footPosition, 4f, 6.5f);
            turret = ArmyRegistry.SpawnNow(army, Content.RobotType.ConstructorTurret, spot, ArrivalKind.ConstructorDigistruct, body.master);
            nextTurret = age + 2f;   // if that failed, try again shortly
        }
    }
}
