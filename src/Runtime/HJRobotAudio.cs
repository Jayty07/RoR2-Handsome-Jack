using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// The non-animation half of a robot's Borderlands 2 audio, wired the way the game wires it:
    /// hit sparks on damage (HitRegion behaviors), the critical-damage alarm and voice (BodyClass_LoaderShared),
    /// death voices (DeathDef_*), the aggro bark when it starts fighting, beam loops (FiringModeSoundDefinition),
    /// the Surveyor's jet loop (AnimTree audio node), the crippled loader's scrape loop, and each GUN Loader's
    /// rolled assault rifle (Pool_Weapons_AssaultRifles_EnemyUse). Runs on every client from networked state.
    /// </summary>
    public class HJRobotAudio : MonoBehaviour
    {
        private static readonly string[] RifleShots =
        {
            "Wep_Rifle_Bandit_Shot_Short", "Wep_Rifle_Dahl_Shot", "Wep_Rifle_Jakobs_Shot", "Wep_Rifle_Torgue_Shot_Long", "Wep_Rifle_Vladof_Shot_Short"
        };

        private HJRobot robot;
        private CharacterBody body;
        private HealthComponent health;
        private float lastHealth = -1f, sparkCooldown, aggroCooldown, beamTimer;
        private bool critPlayed, dead;
        private AudioSource engine, beam, scrape;
        private string beamStop;

        public string RifleShot { get; private set; }

        public static HJRobotAudio Of(GameObject go) => go ? go.GetComponent<HJRobotAudio>() : null;

        private bool IsLoader => robot && robot.type != RobotType.Surveyor && robot.type != RobotType.Constructor && robot.type != RobotType.DigiJack;

        private void Start()
        {
            robot = GetComponent<HJRobot>();
            body = GetComponent<CharacterBody>();
            health = GetComponent<HealthComponent>();
            // Same rifle on every client: derive it from the network id.
            var id = GetComponent<NetworkIdentity>();
            int seed = id ? (int)id.netId.Value : GetInstanceID();
            RifleShot = RifleShots[Mathf.Abs(seed) % RifleShots.Length];
            if (robot && robot.type == RobotType.Surveyor) engine = HJSounds.Loop("Mon_Probe_Jet_lp", transform, 0.35f);
        }

        private void OnDestroy()
        {
            HJSounds.Stop(ref engine); HJSounds.Stop(ref beam); HJSounds.Stop(ref scrape);
        }

        /// <summary>Called when an attack starts: Borderlands 2 robots bark when they engage.</summary>
        public void Engage()
        {
            if (aggroCooldown > 0f || !robot) return;
            aggroCooldown = 12f;
            if (IsLoader) HJSounds.Play("Mon_Loader_Vox_Aggro", transform, 0.9f);
            else if (robot.type == RobotType.Constructor) HJSounds.Play(Random.value < 0.5f ? "Mon_Constructor_Vox_Prep1" : "Mon_Constructor_Vox_Prep2", transform, 1f);
        }

        /// <summary>Keep a beam loop alive for a moment; it stops (with its stop sound) when no longer refreshed.</summary>
        public void Beam(string loopEvent, string stopEvent, float keepAlive = 0.7f)
        {
            beamTimer = keepAlive;
            beamStop = stopEvent;
            if (!beam) beam = HJSounds.Loop(loopEvent, transform, 1f);
        }

        private void Update()
        {
            if (dead || !health) return;
            float dt = Time.deltaTime;
            sparkCooldown -= dt; aggroCooldown -= dt;

            if (beam && (beamTimer -= dt) <= 0f)
            {
                HJSounds.Stop(ref beam);
                if (beamStop != null) HJSounds.Play(beamStop, transform, 1f);
            }

            if (!health.alive) { OnDeath(); return; }

            float hp = health.combinedHealth;
            if (lastHealth >= 0f && hp < lastHealth - 0.5f)
            {
                if (IsLoader && sparkCooldown <= 0f) { sparkCooldown = 0.35f; HJSounds.Play("Mon_Loader_Damage_Spark", transform, 0.7f); }
                if (IsLoader && !critPlayed && health.combinedHealthFraction < 0.35f)
                {
                    critPlayed = true;
                    HJSounds.Play("Mon_Loader_Damage_Critical", transform, 1f);
                    HJSounds.Play("Mon_Loader_Vox_Damage_Critical", transform, 1f);
                }
            }
            lastHealth = hp;

            bool crawling = body && body.HasBuff(JackBuffs.LegLost) && body.characterMotor && body.characterMotor.velocity.sqrMagnitude > 0.2f;
            if (crawling && !scrape) scrape = HJSounds.Loop("Mon_Loader_Scrape_Long_Loop", transform, 0.6f);
            else if (!crawling && scrape) HJSounds.Stop(ref scrape);
        }

        private void OnDeath()
        {
            dead = true;
            HJSounds.Stop(ref engine); HJSounds.Stop(ref beam); HJSounds.Stop(ref scrape);
            if (!robot) return;
            var pos = transform.position;
            switch (robot.type)
            {
                case RobotType.Surveyor: HJSounds.Play("Mon_Probe_Death", pos); break;
                case RobotType.Constructor: HJSounds.Play("Mon_Constructor_Death_0" + Random.Range(1, 4), pos); break;
                case RobotType.DigiJack: break;
                case RobotType.WarLoader:
                case RobotType.SuperBadassLoader:
                    HJSounds.Play("Mon_Loader_Vox_Death", pos); HJSounds.Play("Mon_Loader_Damage_Spark", pos); break;
                default: HJSounds.Play("Mon_Loader_Vox_Death", pos); break;
            }
        }
    }
}
