using HandsomeJack.Modules;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>Jack's reactive voice: the New-U line when he spawns, pain when hit hard, his death line. Local player only.</summary>
    public class JackVoice : MonoBehaviour
    {
        private CharacterBody body;
        private HealthComponent health;
        private float lastHealth = -1f, lastShield;
        private bool dead, greeted;
        private float startTime;

        private void Start()
        {
            body = GetComponent<CharacterBody>();
            health = GetComponent<HealthComponent>();
            startTime = Time.time;
        }

        private void Update()
        {
            if (!body || !health || !body.hasEffectiveAuthority || dead) return;
            if (!greeted && Time.time - startTime > 1.2f && HJSounds.Loaded) { greeted = true; Barks.Say(BarkType.Spawn, body); }
            if (!health.alive) { dead = true; Barks.Say(BarkType.Death, body); return; }
            float hp = health.combinedHealth;
            float lost = lastHealth > 0f ? lastHealth - hp : 0f;
            if (lost > health.fullCombinedHealth * 0.2f) Barks.Say(BarkType.PainCrit, body);       // a big hit: his crit-pain lines
            else if (lost > health.fullCombinedHealth * 0.08f) Barks.Say(BarkType.Pain, body);
            lastHealth = hp;
            // His shield just went down (Start_Shield_Down, from his boss fight).
            if (lastShield > 1f && health.shield <= 0f && health.fullShield > 0f) Barks.Say(BarkType.ShieldBroken, body);
            lastShield = health.shield;
        }
    }
}
