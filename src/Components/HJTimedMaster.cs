using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>Kills a temporary unit (Surveyor Swarm, Digi-Jack) after its lifetime. Server only.</summary>
    public class HJTimedMaster : MonoBehaviour
    {
        public float lifetime = 10f;
        private float age;

        private void FixedUpdate()
        {
            if (!NetworkServer.active) return;
            age += Time.fixedDeltaTime;
            if (age < lifetime) return;
            var master = GetComponent<CharacterMaster>();
            if (master) master.TrueKill();
            Destroy(this);
        }
    }
}
