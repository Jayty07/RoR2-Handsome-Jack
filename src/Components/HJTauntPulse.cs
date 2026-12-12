using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Pulls enemy AI within range onto this body. Used by the BUL Loader (every 8 s, 15 m)
    /// and the Digi-Jack decoy (every 1 s, 25 m). Server only.
    /// </summary>
    public class HJTauntPulse : MonoBehaviour
    {
        public float radius = 15f;
        public float interval = 8f;
        private float timer;
        private CharacterBody body;

        private Components.HJRobot robot;
        private void Awake() { body = GetComponent<CharacterBody>(); robot = GetComponent<Components.HJRobot>(); }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body) return;
            timer -= Time.fixedDeltaTime;
            if (timer > 0f) return;
            timer = interval;
            Pulse();
        }

        private void Pulse()
        {
            var myTeam = body.teamComponent.teamIndex;
            float r = robot && robot.type == Content.RobotType.BulLoader && Research.HJResearch.Has(body, Research.Node.BulBait) ? 22f : radius;   // R&D Bait
            float r2 = r * r;
            foreach (var master in CharacterMaster.readOnlyInstancesList)
            {
                if (!master || master.teamIndex == myTeam) continue;
                var enemyBody = master.GetBody();
                if (!enemyBody || (enemyBody.corePosition - body.corePosition).sqrMagnitude > r2) continue;
                foreach (var ai in master.aiComponents)
                {
                    if (!ai) continue;
                    ai.currentEnemy.gameObject = gameObject;
                    ai.targetRefreshTimer = interval;
                }
            }
        }
    }
}
