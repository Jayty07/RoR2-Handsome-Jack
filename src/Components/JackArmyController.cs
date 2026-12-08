using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// On Jack's body. Marks the body as Jack (used everywhere for "is this Jack?") and, on the server,
    /// pulses Chain of Command: +15% attack speed for robots within 30 m.
    /// </summary>
    public class JackArmyController : MonoBehaviour
    {
        private CharacterBody body;
        private float timer;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master) return;
            timer -= Time.fixedDeltaTime;
            if (timer > 0f) return;
            timer = 0.5f;

            var army = ArmyRegistry.Find(body.master);
            if (army == null) return;
            float r2 = Tuning.ChainOfCommandRadius * Tuning.ChainOfCommandRadius;
            foreach (var r in army.robots)
            {
                var b = r.Body;
                if (!b) continue;
                if ((b.corePosition - body.corePosition).sqrMagnitude <= r2)
                    b.AddTimedBuff(JackBuffs.ChainOfCommand, 0.6f);
            }
        }
    }
}
