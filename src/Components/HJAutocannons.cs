using EntityStates.Commando.CommandoWeapon;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// The Badass Constructor's two side-mounted auto-cannons (Borderlands 2 digistructs them onto its SpawnTurret_L and
    /// SpawnTurret_R sockets). They fire on their own at whatever the Constructor is fighting, alternating sides:
    /// 35% per shot, about 3 shots a second, 60 m, line of sight. Server only.
    /// </summary>
    public class HJAutocannons : MonoBehaviour
    {
        private CharacterBody body;
        private float timer;
        private bool left;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master || !body.healthComponent || !body.healthComponent.alive) return;
            if ((timer -= Time.fixedDeltaTime) > 0f) return;
            timer = 0.3f / Mathf.Max(0.1f, body.attackSpeed);

            var ai = body.master.GetComponent<BaseAI>();
            var enemy = ai && ai.currentEnemy != null ? ai.currentEnemy.gameObject : null;
            var target = enemy ? enemy.GetComponent<CharacterBody>() : null;
            if (!target || !target.healthComponent || !target.healthComponent.alive) return;

            left = !left;
            const float size = 2f;
            var muzzle = body.corePosition + Vector3.up * 0.8f * size + body.transform.right * (left ? -1.6f : 1.6f) * size;
            var aim = target.corePosition - muzzle;
            if (aim.magnitude > 60f || Physics.Linecast(muzzle, target.corePosition, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)) return;

            new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = muzzle,
                aimVector = aim.normalized,
                minSpread = 0f,
                maxSpread = 1.5f,
                bulletCount = 1,
                damage = body.damage * 0.35f,
                damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.DefaultBullet,
                force = 40f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = body.RollCrit(),
                maxDistance = 60f,
                procCoefficient = 0.3f,
                radius = 0.3f,
                smartCollision = true,
                tracerEffectPrefab = FirePistol2.tracerEffectPrefab,
                hitEffectPrefab = FirePistol2.hitEffectPrefab
            }.Fire();
            HJSounds.PlayOr("Mon_Ultimate_Bunker_Turret_Shot", gameObject, "Play_commando_M1", 0.45f);
        }
    }
}
