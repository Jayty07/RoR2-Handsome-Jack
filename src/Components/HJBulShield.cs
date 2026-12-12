using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using HandsomeJack.Research;

namespace HandsomeJack.Components
{
    /// <summary>
    /// The BUL Loader's riot shield (Borderlands 2's HyperionBot_Shield on its left forearm, HitRegion_Shield).
    /// Hits from the front land on the shield instead of the loader: the shield has its own health (bUseIndependentHealth,
    /// scaled with level), about a quarter of bullets glance off it doing nothing (BulletReflectionOffSelfChance 0.25),
    /// and once its health runs out it breaks off and the loader takes hits normally. Damage over time and blasts from
    /// behind or the sides get past it.
    /// The break is server-side; a hidden buff tells every client to hide the shield model.
    /// </summary>
    public class HJBulShield : MonoBehaviour, IOnIncomingDamageServerReceiver
    {
        public const float FrontArc = 0.3f;          // cos of ~73 degrees either side of facing
        public const float ShieldHealthFraction = 0.8f;
        private CharacterBody body;
        private float shieldHealth = -1f;
        private bool hidden;
        private float brokenAt = -1f;

        private void Awake() => body = GetComponent<CharacterBody>();

        public void OnIncomingDamageServer(DamageInfo info)
        {
            if (!body || info == null || info.rejected || body.HasBuff(JackBuffs.BulShieldBroken)) return;
            if (info.dotIndex != DotController.DotIndex.None || (info.damageType & DamageType.FallDamage) != 0) return;
            var from = info.attacker ? info.attacker.transform.position : info.position;
            var dir = from - body.corePosition; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            if (Vector3.Dot(body.transform.forward, dir.normalized) < FrontArc) return;   // not from the front

            if (shieldHealth < 0f) shieldHealth = body.maxHealth * (HJResearch.Has(body, Node.BulRiot) ? 1.2f : ShieldHealthFraction);   // R&D Riot Shield
            if (Random.value < 0.25f && (info.damageType & DamageType.AOE) == 0)
            {
                info.rejected = true;   // glances off
                HJSounds.Play("Mon_Loader_Damage_Spark", info.position, 0.6f);
                return;
            }
            float absorbed = Mathf.Min(shieldHealth, info.damage);
            shieldHealth -= absorbed;
            info.damage -= absorbed;
            // R&D Bulwark: half of what the shield takes goes back at whoever fired it.
            var hc = info.attacker ? info.attacker.GetComponent<HealthComponent>() : null;
            if (absorbed > 0f && hc && hc.alive && HJResearch.Has(body, Node.BulBulwark))
                hc.TakeDamage(new DamageInfo
                {
                    damage = absorbed * 0.5f, attacker = gameObject, inflictor = gameObject, position = hc.body ? hc.body.corePosition : info.position,
                    procCoefficient = 0f, crit = false, damageColorIndex = DamageColorIndex.Item, damageType = DamageType.Generic
                });
            HJSounds.Play("Mon_Loader_Damage_Spark", info.position, 0.5f);
            if (info.damage <= 0.01f) info.rejected = true;
            if (shieldHealth <= 0f) Break();
        }

        private void Break()
        {
            if (!NetworkServer.active || body.HasBuff(JackBuffs.BulShieldBroken)) return;
            body.AddBuff(JackBuffs.BulShieldBroken);
            brokenAt = Time.time;
            HJSounds.Play("Mon_Loader_Damage_Critical", body.corePosition, 1f);
            var fx = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/ImpactEffects/ExplosionVFX");
            if (fx) EffectManager.SpawnEffect(fx, new EffectData { origin = body.corePosition + body.transform.right * -0.6f, scale = 1.5f }, true);
        }

        /// <summary>Server, R&amp;D Shield Rebuild: a shot-off shield comes back 8 s later.</summary>
        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || brokenAt < 0f || Time.time - brokenAt < 8f) return;
            if (!body.HasBuff(JackBuffs.BulShieldBroken)) { brokenAt = -1f; return; }
            if (!HJResearch.Has(body, Node.BulRecharge)) return;
            brokenAt = -1f;
            shieldHealth = -1f;
            body.RemoveBuff(JackBuffs.BulShieldBroken);
            HJSounds.Play("FX_Digistruct_Shot", body.corePosition, 0.8f);
        }

        private void Update()
        {
            if (!body) return;
            bool broken = body.HasBuff(JackBuffs.BulShieldBroken);
            if (broken == hidden) return;
            hidden = broken;
            var ml = GetComponent<ModelLocator>();
            if (!ml || !ml.modelTransform) return;
            foreach (var t in ml.modelTransform.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("att_HyperionBot_Shield")) t.gameObject.SetActive(!broken);
        }
    }
}
