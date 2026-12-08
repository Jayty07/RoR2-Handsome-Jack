using RoR2;
using RoR2.CharacterAI;
using RoR2.Projectile;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>Super Badass Loader's third attack: a 4-rocket barrage every 6 s at its current enemy. Server only.</summary>
    public class HJHeavyRockets : MonoBehaviour
    {
        public float interval = 6f;
        public int rockets = 4;
        public float damageCoefficient = 1.5f;

        private CharacterBody body;
        private float timer;
        private static GameObject missile;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master) return;
            timer -= Time.fixedDeltaTime;
            if (timer > 0f) return;
            timer = interval;

            BaseAI ai = body.master.aiComponents != null && body.master.aiComponents.Length > 0 ? body.master.aiComponents[0] : null;
            var target = ai ? ai.currentEnemy.gameObject : null;
            if (!target) return;
            if (!missile) missile = LegacyResourcesAPI.Load<GameObject>("Prefabs/Projectiles/MissileProjectile");
            if (!missile) return;

            for (int i = 0; i < rockets; i++)
            {
                var dir = (Vector3.up + Random.insideUnitSphere * 0.4f).normalized;
                ProjectileManager.instance.FireProjectile(missile, body.corePosition + Vector3.up * 2f, Util.QuaternionSafeLookRotation(dir),
                    gameObject, body.damage * damageCoefficient, 0f, body.RollCrit(), DamageColorIndex.Default, target);
            }
        }
    }
}
