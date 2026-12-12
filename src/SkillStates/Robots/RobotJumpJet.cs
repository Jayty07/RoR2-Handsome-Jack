using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// A loader's jump-jet hop, as Borderlands 2 does it (BodyClass PhysicsJumpSMD = PhysicsJump_Loader_Leap): it crouches
    /// (Leap_Start) and fires its jump jets (Ak_Play_Mon_Loader_Jumpjets_On), arcs through the air (Leap_Idle) with
    /// thrust burning from its feet, and lands heavily (Leap_End, Mon_Loader_Land, Jumpjets_Off). Used to get up onto
    /// ledges and platforms it can't walk to and to cross long gaps. Runs in the body's state machine, so every player
    /// sees it; the launch velocity is set by the server (which simulates the robots).
    /// </summary>
    public class RobotJumpJet : BaseState
    {
        public Vector3 landing;
        private const float Crouch = 0.3f, MaxAir = 6f;
        private bool launched, landed;
        private float landAt;
        private GameObject[] jets;
        private AudioSource roar;

        public override void OnEnter()
        {
            base.OnEnter();
            Play("LeapStart");
            HJSounds.Play("Mon_Loader_Jumpjets_On", transform, 1f);
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 0f;
            Jets(true);
        }

        private void Play(string clip, bool hold = false)
        {
            var p = HJAnimPlayer.Find(gameObject);
            if (p && p.Ready && p.Has(clip)) p.PlayAction(clip, 0f, 0.08f, hold);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (inputBank) inputBank.moveVector = Vector3.zero;
            if (characterMotor) characterMotor.moveDirection = Vector3.zero;

            if (!launched && fixedAge >= Crouch)
            {
                launched = true;
                Play("LeapIdle", hold: true);
                roar = HJSounds.Loop("Mon_Loader_Jets_On", transform, 0.7f);
                if (isAuthority && characterMotor) Launch();
            }
            if (launched && !landed && fixedAge > Crouch + 0.35f && characterMotor && characterMotor.isGrounded)
            {
                landed = true;
                landAt = fixedAge;
                Jets(false);
                HJSounds.Stop(ref roar);
                Play("LeapEnd");
                HJSounds.Play("Mon_Loader_Land", transform.position, 1f);
                HJSounds.Play("Mon_Loader_Jumpjets_Off", transform, 0.8f);
                var dust = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/ImpactEffects/CharacterLandImpact");
                if (dust && characterBody) EffectManager.SpawnEffect(dust, new EffectData { origin = characterBody.footPosition, scale = characterBody.radius * 2f }, false);
            }
            if (isAuthority && ((landed && fixedAge >= landAt + 0.45f) || fixedAge >= Crouch + MaxAir)) outer.SetNextStateToMain();
        }

        /// <summary>A ballistic arc onto the landing point, peaking a few metres above the higher of the two ends.</summary>
        private void Launch()
        {
            var from = characterBody.footPosition;
            var delta = landing - from;
            var flat = new Vector3(delta.x, 0f, delta.z);
            float g = Mathf.Abs(Physics.gravity.y);
            float apex = Mathf.Max(0f, delta.y) + Mathf.Clamp(flat.magnitude * 0.18f, 3f, 8f);
            float up = Mathf.Sqrt(2f * g * apex);
            float t = up / g + Mathf.Sqrt(2f * Mathf.Max(0.1f, apex - delta.y) / g);
            characterMotor.Motor.ForceUnground();
            characterMotor.velocity = flat / t + Vector3.up * up;
            if (characterDirection && flat.sqrMagnitude > 0.01f) characterDirection.forward = flat.normalized;
        }

        /// <summary>Thrust from the soles of its feet while it's in the air.</summary>
        private void Jets(bool on)
        {
            if (!on)
            {
                if (jets != null) foreach (var j in jets) if (j) Object.Destroy(j, 0.4f);
                if (jets != null) foreach (var j in jets) if (j) { var ps = j.GetComponent<ParticleSystem>(); if (ps) ps.Stop(); var l = j.GetComponent<Light>(); if (l) l.enabled = false; }
                jets = null;
                return;
            }
            var ml = modelLocator ? modelLocator.modelTransform : null;
            if (!ml) return;
            Transform lf = null, rf = null;
            foreach (var t in ml.GetComponentsInChildren<Transform>())
            {
                if (t.name == "L_Heel") lf = t;
                else if (t.name == "R_Heel") rf = t;
            }
            float size = Mathf.Max(0.5f, ml.lossyScale.x);
            jets = new[] { Flame(lf, size), Flame(rf, size) };
        }

        private static GameObject Flame(Transform foot, float size)
        {
            if (!foot) return null;
            var go = new GameObject("JumpJet");
            go.transform.SetParent(foot, false);
            go.transform.rotation = Quaternion.LookRotation(Vector3.down);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f * size, 9f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f * size, 0.6f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.45f, 0.1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 60f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8f; shape.radius = 0.08f * size;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0.5f), new GradientColorKey(new Color(0.4f, 0.1f, 0.02f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) }
            };
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.4f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = HJMoonshotFx.Mat("Moonshot_Fire");
            if (m) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.range = 4f * size; light.intensity = 2.5f; light.color = new Color(1f, 0.6f, 0.25f);
            ps.Play();
            return go;
        }

        public override void OnExit()
        {
            Jets(false);
            HJSounds.Stop(ref roar);
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            base.OnExit();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(landing);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            landing = reader.ReadVector3();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Frozen;
    }

    /// <summary>Server: decides when a loader should jump-jet and where to.</summary>
    internal static class JumpJetPlanner
    {
        public const float Cooldown = 6f;

        /// <summary>Considers a hop toward <paramref name="goal"/>; returns true if one was started.</summary>
        public static bool Consider(CharacterBody body, Vector3 goal, ref float nextAllowed)
        {
            if (!NetworkServer.active || Time.time < nextAllowed || !body || !body.characterMotor || !body.characterMotor.isGrounded) return false;
            var robot = body.GetComponent<HJRobot>();
            if (!robot || !robot.type.IsLoader() || robot.type == RobotType.Saturn || robot.stationary || robot.selfDestructing) return false;
            if (body.HasBuff(JackBuffs.LegLost)) return false;   // down on its torso
            var bodyEsm = EntityStateMachine.FindByCustomName(body.gameObject, "Body");
            var weaponEsm = EntityStateMachine.FindByCustomName(body.gameObject, "Weapon");
            if (!bodyEsm || !bodyEsm.IsInMainState() || (weaponEsm && !weaponEsm.IsInMainState())) return false;

            var feet = body.footPosition;
            var delta = goal - feet;
            var flat = new Vector3(delta.x, 0f, delta.z);
            float dist = flat.magnitude;
            float size = Mathf.Max(1f, body.transform.localScale.x);
            Vector3 landing;
            if (delta.y > 3.5f * size && dist < 35f)
            {
                // Up onto a ledge or platform: land a few metres short of the goal, on its level.
                landing = goal - (dist > 0.1f ? flat / dist : Vector3.zero) * Mathf.Min(3f, dist * 0.3f);
            }
            else if (dist > 40f && Mathf.Abs(delta.y) < 30f)
            {
                // Covering ground: a long bound most of the way there.
                landing = feet + flat / dist * Random.Range(22f, 30f) + Vector3.up * Mathf.Clamp(delta.y, -10f, 10f);
            }
            else return false;

            if (!Ground(ref landing)) { nextAllowed = Time.time + 1.5f; return false; }
            if (!ClearArc(feet + Vector3.up * body.radius * 2f, landing + Vector3.up * 1.5f, Mathf.Max(0f, landing.y - feet.y) + 4f))
            {
                nextAllowed = Time.time + 1.5f;
                return false;
            }
            nextAllowed = Time.time + Cooldown * Random.Range(0.8f, 1.3f);
            bodyEsm.SetNextState(new RobotJumpJet { landing = landing });
            return true;
        }

        /// <summary>Finds solid ground under (or just over) the landing point.</summary>
        private static bool Ground(ref Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 20f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
            {
                if (Vector3.Angle(hit.normal, Vector3.up) > 45f) return false;   // too steep to stand on
                p = hit.point;
                return true;
            }
            return false;
        }

        /// <summary>A rough check that the arc isn't blocked: up to the apex, across, and down onto the landing.</summary>
        private static bool ClearArc(Vector3 from, Vector3 to, float rise)
        {
            var top = Mathf.Max(from.y, to.y) + rise * 0.6f;
            var a = new Vector3(from.x, top, from.z);
            var b = new Vector3(to.x, top, to.z);
            int mask = LayerIndex.world.mask;
            return !Physics.Linecast(from, a, mask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(a, b, mask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(b, to, mask, QueryTriggerInteraction.Ignore);
        }
    }
}
