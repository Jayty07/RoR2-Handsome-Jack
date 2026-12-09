using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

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
        private bool leaving;
        private const float MaxOvertime = 45f;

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

            age += Time.fixedDeltaTime;
            if (age >= Tuning.ConstructorLifetime)
            {
                if (!leaving) StartLeaving();
                HoldFire();
                if (!Busy() || age >= Tuning.ConstructorLifetime + MaxOvertime) Leave(army);
                return;
            }

            int maxBuilds = Badass ? Tuning.BadassConstructorBuilds : Tuning.ConstructorBuilds;
            int perCycle = Badass ? Tuning.BadassConstructorPerCycle : 1;
            if (built >= maxBuilds || age < nextBuild) return;
            army.Cleanup();
            int live = 0, liveSurveyors = 0;
            foreach (var r in army.robots)
            {
                if (r.builtBy != body.master) continue;
                if (r.type == Content.RobotType.Surveyor) liveSurveyors++;
                else live++;
            }
            built = Mathf.Max(built, live);   // Loaders taken over from a Constructor this one replaced count as built
            int liveCap = JackConfig.ConstructorLiveBuilds.Value * perCycle;
            if (live + perCycle > liveCap) return; // wait for room

            float size = Badass ? 2f : 1f;
            var eye = body.corePosition + Vector3.up * 1.5f * size;
            for (int i = 0; i < perCycle && built < maxBuilds; i++)
            {
                ArmyRegistry.ConstructorBuild(army, body.master, body.footPosition, 4f * size, 6.5f * size);
                built++;
            }
            int maxSurveyors = Badass ? Tuning.BadassConstructorMaxSurveyors : Tuning.ConstructorMaxSurveyors;
            if (liveSurveyors < maxSurveyors && Random.value < Tuning.ConstructorSurveyorChance)
                ArmyRegistry.ConstructorBuildSurveyor(army, body.master, body.footPosition, 3f * size);
            nextBuild = age + Tuning.ConstructorBuildInterval;
        }

        /// <summary>Stop the AI choosing new attacks; whatever is already playing carries on.</summary>
        private void StartLeaving()
        {
            leaving = true;
            var ai = body.master.GetComponent<RoR2.CharacterAI.BaseAI>();
            if (ai) ai.enabled = false;
        }

        private void HoldFire()
        {
            var input = body.inputBank;
            if (!input) return;
            input.skill1.PushState(false); input.skill2.PushState(false);
            input.skill3.PushState(false); input.skill4.PushState(false);
            input.moveVector = Vector3.zero;
        }

        /// <summary>Still in an attack, or a laser, build beam or nuke sequence is still playing.</summary>
        private bool Busy()
        {
            var weapon = EntityStateMachine.FindByCustomName(gameObject, "Weapon");
            if (weapon && weapon.state != null && !(weapon.state is EntityStates.Idle) && weapon.state.GetType() != weapon.mainStateType.stateType)
                return true;
            var fx = GetComponent<Runtime.HJConstructorFx>();
            return fx && fx.Animating;
        }

        private void Leave(JackArmy army)
        {
            var me = body.master;
            army.KillAll(r => r.builtBy == me);
            if (army.constructor == me) army.constructor = null;
            me.TrueKill();
            enabled = false;
        }
    }
}
