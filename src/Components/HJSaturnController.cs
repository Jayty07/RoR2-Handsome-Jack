using HandsomeJack.Army;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>Saturn's Surveyors break down when he goes down. Server only.</summary>
    public class HJSaturnController : MonoBehaviour
    {
        private CharacterBody body;
        private bool cleaned;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void FixedUpdate()
        {
            if (cleaned || !NetworkServer.active || !body || !body.healthComponent || body.healthComponent.alive) return;
            Clean();
        }

        private void OnDestroy() { if (NetworkServer.active) Clean(); }

        private void Clean()
        {
            if (cleaned) return;
            cleaned = true;
            var me = body ? body.master : null;
            if (!me) return;
            var owner = me.minionOwnership ? me.minionOwnership.ownerMaster : null;
            var army = ArmyRegistry.Find(owner);
            army?.KillAll(r => r.builtBy == me);
        }
    }
}
