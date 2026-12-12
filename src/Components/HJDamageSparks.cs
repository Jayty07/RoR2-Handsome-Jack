using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// A damaged robot sparks and sputters: below half health it throws off sparks (faster the lower it gets) with
    /// Borderlands 2's loader spark sounds, and below a quarter it also pops with small sputtering bursts.
    /// Runs on every client from the synced health, so everyone sees it.
    /// </summary>
    public class HJDamageSparks : MonoBehaviour
    {
        private static GameObject spark, pop;
        private static bool loaded;
        private CharacterBody body;
        private float timer;

        private void Awake() => body = GetComponent<CharacterBody>();

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            spark = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
            pop = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFXQuick");
        }

        private void Update()
        {
            var hc = body ? body.healthComponent : null;
            if (!hc || !hc.alive) return;
            float f = hc.combinedHealthFraction;
            if (f >= 0.5f) return;
            if ((timer -= Time.deltaTime) > 0f) return;
            Load();
            // Too far away to see sparks: don't spend effects on it (sounds have their own distance limit).
            var cam = Camera.main;
            if (cam && (cam.transform.position - body.corePosition).sqrMagnitude > 70f * 70f) { timer = 0.5f; return; }
            float damage = Mathf.InverseLerp(0.5f, 0f, f);            // 0 at half health, 1 near death
            timer = Mathf.Lerp(0.9f, 0.18f, damage) * Random.Range(0.6f, 1.4f);
            float size = Mathf.Max(0.5f, body.radius);
            var at = body.corePosition + Random.insideUnitSphere * size * 1.1f + Vector3.up * size * 0.4f;
            if (spark) EffectManager.SpawnEffect(spark, new EffectData { origin = at, scale = size, rotation = Random.rotation }, false);
            if (Random.value < 0.35f) HJSounds.Play("Mon_Loader_Damage_Spark", at, 0.45f + 0.3f * damage);
            if (f < 0.25f && pop && Random.value < 0.3f)
            {
                EffectManager.SpawnEffect(pop, new EffectData { origin = at, scale = size * 0.6f }, false);
                if (Random.value < 0.5f) HJSounds.Play("Mon_Loader_Damage_Critical", at, 0.4f);
            }
        }
    }
}
