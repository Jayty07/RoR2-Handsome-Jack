using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// The Constructor holds its landing spot for 20 s and digistructs builds from its eye:
    /// 5 in total, up to 3 alive at once, ignoring Jack's cap. Builds break down when it leaves. Server only.
    /// </summary>
    public class HJConstructorController : MonoBehaviour
    {
        private CharacterBody body;
        private float age;
        private float nextBuild = Tuning.ConstructorFirstBuild;
        private int built;

        private void Awake() => body = GetComponent<CharacterBody>();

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

            if (built >= Tuning.ConstructorBuilds || age < nextBuild) return;
            army.Cleanup();
            int live = 0;
            foreach (var r in army.robots) if (r.builtBy == body.master) live++;
            if (live >= JackConfig.ConstructorLiveBuilds.Value) return; // wait for a slot

            var eye = body.corePosition + Vector3.up * 1.5f;
            ArmyRegistry.ConstructorBuild(army, body.master, eye);
            Runtime.HJSounds.Play("Mon_Constructor_Construct_Start", transform);
            built++;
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
