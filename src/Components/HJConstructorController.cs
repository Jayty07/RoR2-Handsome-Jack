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

            age += Time.fixedDeltaTime;
            if (age >= Tuning.ConstructorLifetime)
            {
                Leave(army);
                return;
            }

            int maxBuilds = Badass ? Tuning.BadassConstructorBuilds : Tuning.ConstructorBuilds;
            int perCycle = Badass ? Tuning.BadassConstructorPerCycle : 1;
            if (built >= maxBuilds || age < nextBuild) return;
            army.Cleanup();
            int live = 0;
            foreach (var r in army.robots) if (r.builtBy == body.master) live++;
            int liveCap = JackConfig.ConstructorLiveBuilds.Value * perCycle;
            if (live + perCycle > liveCap) return; // wait for room

            float size = Badass ? 2f : 1f;
            var eye = body.corePosition + Vector3.up * 1.5f * size;
            for (int i = 0; i < perCycle && built < maxBuilds; i++)
            {
                ArmyRegistry.ConstructorBuild(army, body.master, body.footPosition, 4f * size, 6.5f * size);
                built++;
            }
            nextBuild = age + Tuning.ConstructorBuildInterval;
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
