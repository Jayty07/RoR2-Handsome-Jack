using System.Collections.Generic;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Saturn's four gatling turrets (Borderlands 2's GD_BigLoaderTurret: Skel_HyperionTurret_Gun at 1.5x, one on each
    /// shoulder and one on each thigh). They fire on their own at whatever Saturn is fighting, taking turns: BL2's turret
    /// rifle fires every 0.15 s for 35% of its damage with big Hyperion tracers (Part_Hyperion_Tracer_Big), 80 m, line of
    /// sight from the barrel. The bullets are the server's; every client hears the shots.
    /// </summary>
    public class HJSaturnTurrets : MonoBehaviour
    {
        public const float Interval = 0.15f, Coefficient = 0.35f, Range = 80f;
        private CharacterBody body;
        private readonly List<Transform> muzzles = new List<Transform>();
        private float timer, soundTimer;
        private int next;
        private static GameObject tracer, impact;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void FindMuzzles()
        {
            var ml = GetComponent<ModelLocator>();
            if (!ml || !ml.modelTransform) return;
            foreach (var t in ml.modelTransform.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("SaturnTurretMuzzle_")) muzzles.Add(t);
        }

        private void FixedUpdate()
        {
            if (!body || !body.healthComponent || !body.healthComponent.alive) return;
            if (muzzles.Count == 0) { FindMuzzles(); if (muzzles.Count == 0) return; }
            if ((timer -= Time.fixedDeltaTime) > 0f) return;
            timer = Interval / Mathf.Max(0.1f, body.attackSpeed);
            if (!NetworkServer.active || !body.master) return;

            var ai = body.master.GetComponent<BaseAI>();
            var target = ai && ai.currentEnemy != null ? ai.currentEnemy.characterBody : null;
            if (!target || !target.healthComponent || !target.healthComponent.alive || !HJTargets.Allowed(target)) return;

            // The next turret in turn that can see the target.
            for (int tries = 0; tries < muzzles.Count; tries++)
            {
                var m = muzzles[next = (next + 1) % muzzles.Count];
                if (!m) continue;
                var from = m.position;
                var aim = target.corePosition + Random.insideUnitSphere * 0.6f - from;
                if (aim.magnitude > Range || Physics.Linecast(from, target.corePosition, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)) continue;
                Fire(from, aim.normalized);
                return;
            }
        }

        private void Fire(Vector3 from, Vector3 dir)
        {
            if (!tracer)
            {
                tracer = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/Tracers/TracerCommandoDefault") ?? EntityStates.Commando.CommandoWeapon.FirePistol2.tracerEffectPrefab;
                impact = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
            }
            new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = from,
                aimVector = dir,
                minSpread = 0f, maxSpread = 1f,
                bulletCount = 1,
                damage = body.damage * Coefficient,
                damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.None,
                force = 100f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = body.RollCrit(),
                maxDistance = Range,
                procCoefficient = 0.4f,
                radius = 0.3f,
                smartCollision = true,
                tracerEffectPrefab = tracer,
                hitEffectPrefab = impact
            }.Fire();
            // Ak_Play_Mon_Ultimate_Bunker_Turret_Shot; only every other shot so four gatlings don't drown everything out.
            if ((soundTimer -= Interval) <= 0f) { soundTimer = Interval * 2f; HJSounds.Play("Mon_Ultimate_Bunker_Turret_Shot", from, 0.55f); }
        }
    }
}
