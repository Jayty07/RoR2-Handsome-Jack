using EntityStates;
using HandsomeJack.Components;
using HandsomeJack.Content;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// The Borderlands 2 arrival: after a moonshot the robot unfolds from a crouch (1.0 s); after a digistruct it builds
    /// from the feet up (1.2 s from a Constructor, 0.4 s for Jack's own tech). It can be hit but can't act until done.
    /// Runs on the robot's "Body" state machine.
    /// </summary>
    public class RobotArrival : BaseState
    {
        public float duration = 1f;
        public bool moonshot = true;
        public bool fromConstructor;
        private BaseAI ai;

        public override void OnEnter()
        {
            base.OnEnter();
            if (NetworkServer.active && characterBody && characterBody.master)
            {
                ai = characterBody.master.GetComponent<BaseAI>();
                if (ai) ai.enabled = false;
            }
            // Borderlands 2: PopPointDef_OrbitalDrop plays the air brake and ground impact; PopPointDef_Digistruct the digistruct shot.
            if (moonshot)
            {
                // The air break plays from the falling streak (HJMoonshotFall); the robot brings the ground impact
                // and Borderlands 2's red-hot glow that cools over 10 s.
                Runtime.HJSounds.PlayOr("Map_DamTop_MoonShot_Imp_Ground", gameObject, "Play_golem_spawn");
                if (!gameObject.GetComponent<Army.HJMoonshotGlow>()) gameObject.AddComponent<Army.HJMoonshotGlow>();
            }
            else Runtime.HJSounds.PlayOr("FX_Digistruct_Shot", gameObject, "Play_engi_R_place");
            if (!PlayRuntimeArrival() && !PlayBl2Arrival() && moonshot) PlayAnimation("Body", "Spawn"); // placeholder model fallback
        }

        private bool PlayRuntimeArrival()
        {
            var player = Runtime.HJAnimPlayer.Find(gameObject);
            if (!player || !player.Ready) return false;
            var robot = GetComponent<HJRobot>();
            bool constructor = robot && robot.type.IsConstructor();
            if (fromConstructor)
            {
                // Built under a Constructor's beam: digistructs in place while the Constructor works.
                player.Materialize(duration);
                var fx = Runtime.HJConstructorFx.Nearest(transform.position, 30f);
                if (fx) fx.Build(characterBody ? characterBody.corePosition : transform.position, duration);
            }
            // The Constructor lands with the touchdown of Spawn_Drop (it stays in construct mode); spawn_sky ends hovering.
            string clip = moonshot ? (constructor && player.Has("SpawnLand") ? "SpawnLand" : "SpawnMoonshot")
                                   : (player.Has("SpawnDigistruct") ? "SpawnDigistruct" : "SpawnLaunch");
            if (!player.Has(clip)) return true;
            float start = moonshot && clip == "SpawnMoonshot" ? 0.46f : 0f;
            // Same unfold as Borderlands 2, sped up to fit; the clip's own sound cues (servos, transform) fire as it plays.
            player.PlayAction(clip, duration, 0f, hold: false, startNormalized: start);
            return true;
        }

        /// <summary>
        /// Borderlands 2's spawn_sky spends its first half balled up on the ground, then unfolds. Start at the unfold
        /// and speed it up to fit this arrival's duration.
        /// </summary>
        private bool PlayBl2Arrival()
        {
            var animator = GetModelAnimator();
            if (!animator) return false;
            string state = moonshot ? "SpawnMoonshot" : "SpawnDigistruct";
            int layer = animator.GetLayerIndex("Body");
            int hash = Animator.StringToHash(state);
            if (layer < 0 || !animator.HasState(layer, hash)) return false;

            var robot = GetComponent<HJRobot>();
            float start = moonshot ? (robot && robot.type.IsConstructor() ? 0.53f : 0.46f) : 0f;
            animator.SetFloat("Spawn.playbackRate", 1f);
            animator.Play(hash, layer, start);
            animator.Update(0f);
            float remaining = animator.GetCurrentAnimatorStateInfo(layer).length * (1f - start);
            animator.SetFloat("Spawn.playbackRate", Mathf.Max(0.1f, remaining / Mathf.Max(0.1f, duration)));
            return true;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            if (ai) ai.enabled = true;
            base.OnExit();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(duration);
            writer.Write(moonshot);
            writer.Write(fromConstructor);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            duration = reader.ReadSingle();
            moonshot = reader.ReadBoolean();
            fromConstructor = reader.ReadBoolean();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
    }
}
