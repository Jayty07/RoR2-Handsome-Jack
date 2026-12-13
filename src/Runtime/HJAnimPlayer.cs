using System;
using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Content;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Plays the runtime-loaded clips on a model without a Unity AnimatorController.
    /// Layers, bottom to top: locomotion (picked from the body's movement), action (one-shots and loops: attacks,
    /// spawns, deaths, full body or upper body), gesture (Jack's upper-body skill animations), additive aim (Jack).
    /// Sound and footstep cues baked into clips (Borderlands 2's own AnimNotify timings) fire as the clips play.
    /// Runs on every client; it only reads networked state.
    /// </summary>
    public class HJAnimPlayer : MonoBehaviour
    {
        public string modelKey;

        private class Layer
        {
            public HJClip clip;
            public float time, speed = 1f, weight, target, fadeRate = 10f;
            public bool hold, masked;
        }

        private ModelLib lib;
        private Transform[] bones;
        private Vector3[] restPos, curPos;
        private Quaternion[] restRot, curRot;
        private bool[] upper;
        private readonly Dictionary<HJClip, int[]> bindings = new Dictionary<HJClip, int[]>();

        private readonly Layer action = new Layer(), gesture = new Layer();
        private float siegeAimFade;
        private readonly List<HJClip> locoClips = new List<HJClip>();
        private readonly Dictionary<HJClip, float> locoWeight = new Dictionary<HJClip, float>(), locoTime = new Dictionary<HJClip, float>();
        private readonly Dictionary<HJClip, float> locoTarget = new Dictionary<HJClip, float>(), locoRate = new Dictionary<HJClip, float>();

        private CharacterBody body;
        private CharacterMotor motor;
        private Rigidbody rb;
        private HealthComponent health;
        private InputBankTest input;
        private HJRobot robot;
        private bool isJack, dead, wasGrounded = true;
        private int lastJumpCount;
        private float combatTimer;
        private HJClip aimPitch, aimYaw;
        private float pitchCycle = 0.5f, yawCycle = 0.5f;
        private HJClip shootClip;

        private static readonly Dictionary<string, string> Chain = new Dictionary<string, string>
        {
            { "LaserStart", "LaserLoop" }, { "ChargeStart", "ChargeLoop" }, { "BuildStart", "BuildLoop" }, { "SiegeStart", "SiegeIdle" }
        };

        /// <summary>Clip names the action layer plays on the upper body only while the robot is moving.</summary>
        private static readonly HashSet<string> TorsoActions = new HashSet<string> { "Throw", "LaserStart", "LaserLoop", "LaserStop", "Signal" };

        public bool Ready => lib != null;
        public bool Has(string clip) => lib != null && lib.clips.ContainsKey(clip);
        public float Length(string clip) => lib != null && lib.clips.TryGetValue(clip, out var c) ? c.length : 0f;
        public string CurrentAction => action.weight > 0.01f && action.clip != null ? action.clip.name : null;

        public static HJAnimPlayer Find(GameObject bodyObject)
        {
            if (!bodyObject) return null;
            var loc = bodyObject.GetComponent<ModelLocator>();
            return loc && loc.modelTransform ? loc.modelTransform.GetComponent<HJAnimPlayer>() : null;
        }

        private void Awake()
        {
            lib = RuntimeModels.Get(modelKey);
            if (lib == null) { enabled = false; return; }
            var all = GetComponentsInChildren<Transform>(true);
            var list = new List<Transform>();
            foreach (var t in all) if (t != transform && !t.GetComponent<Renderer>() && t.GetComponent<Collider>() == null) list.Add(t);
            bones = list.ToArray();
            restPos = new Vector3[bones.Length]; restRot = new Quaternion[bones.Length];
            curPos = new Vector3[bones.Length]; curRot = new Quaternion[bones.Length];
            upper = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                restPos[i] = bones[i].localPosition; restRot[i] = bones[i].localRotation;
                upper[i] = lib.upperBones.Contains(bones[i].name);
            }
            lib.clips.TryGetValue("AimPitch", out aimPitch);
            lib.clips.TryGetValue("AimYaw", out aimYaw);
            lib.clips.TryGetValue("Shoot", out shootClip);
        }

        private void Start()
        {
            var cm = GetComponent<CharacterModel>();
            body = cm ? cm.body : GetComponentInParent<CharacterBody>();
            if (body)
            {
                motor = body.characterMotor;
                rb = body.rigidbody;
                health = body.healthComponent;
                input = body.inputBank;
                robot = body.GetComponent<HJRobot>();
            }
            isJack = modelKey == "mdlHandsomeJack";   // Jack and his Digi-Jack decoy
            if (isJack && !body) PlayAction("Spawn", 0f, 0f);   // character select: he digistructs in
        }

        // ---------------- public API (called from entity states) ----------------

        /// <summary>Play a clip on the action layer. duration &gt; 0 stretches it to fit (like a playbackRate parameter).</summary>
        public void PlayAction(string clipName, float duration = 0f, float fade = 0.12f, bool hold = false, float startNormalized = 0f)
        {
            if (lib == null || !lib.clips.TryGetValue(clipName, out var clip)) return;
            // Down on the ground with a leg gone, standing attack animations would pop it back up: it fights lying down.
            if (Crawling && !clipName.StartsWith("Death") && clipName != "Crawl") return;
            if (action.clip == clip && clip.loop && action.target > 0f && duration <= 0f) return; // keep a running loop going
            action.clip = clip;
            action.time = clip.length * Mathf.Clamp01(startNormalized);
            action.speed = duration > 0f ? clip.length * (1f - startNormalized) / duration : 1f;
            action.hold = hold;
            action.target = 1f;
            action.fadeRate = fade > 0f ? 1f / fade : 1000f;
            if (action.weight < 0.01f) action.weight = fade > 0f ? 0f : 1f;
            combatTimer = 4f;
        }

        /// <summary>A loader that's lost a leg and is down on its torso.</summary>
        public bool Crawling => !isJack && robot && body && body.HasBuff(JackBuffs.LegLost) && Has("CrawlIdle");

        public void StopAction(float fade = 0.15f)
        {
            action.target = 0f;
            action.fadeRate = fade > 0f ? 1f / fade : 1000f;
        }

        /// <summary>Jack's upper-body skill animations.</summary>
        public void PlayGesture(string clipName, float duration = 0f, float fade = 0.06f)
        {
            if (lib == null || !lib.clips.TryGetValue(clipName, out var clip)) return;
            if (gesture.clip == clip && clip.loop && gesture.target > 0f) return;
            gesture.clip = clip; gesture.time = 0f;
            gesture.speed = duration > 0f ? clip.length / duration : 1f;
            gesture.target = 1f; gesture.fadeRate = 1f / Mathf.Max(0.01f, fade);
            gesture.masked = true;
        }

        public void StopGesture(float fade = 0.12f)
        {
            gesture.target = 0f; gesture.fadeRate = 1f / Mathf.Max(0.01f, fade);
        }

        public void MarkCombat(float seconds = 4f) => combatTimer = Mathf.Max(combatTimer, seconds);

        // ---- Jack's pistol: the arm locked out on the aim point, his body turning left as he strafes, recoil ----
        private float aimHoldUntil, recoil, bodyTurn, strafeTurnWant;
        private const float StrafeTurnMax = 60f, StrafeTurnSpeed = 300f, RecoilDecay = 16f, RecoilMax = 24f;

        public bool CanAim => shootClip != null;

        /// <summary>Raise the pistol (or keep it up) for at least this long. Called by every shot and every laser tick.</summary>
        public void HoldAim(float seconds)
        {
            if (shootClip == null) return;
            if (gesture.clip != shootClip || gesture.target <= 0f) PlayGesture("Shoot", 0f, 0.07f);
            aimHoldUntil = Mathf.Max(aimHoldUntil, Time.time + seconds);
        }

        /// <summary>A shot's kick: the gun flips up this many degrees and settles.</summary>
        public void Kick(float degrees) => recoil = Mathf.Min(recoil + degrees, RecoilMax);

        private float AimWeight => shootClip != null && gesture.clip == shootClip && !dead ? gesture.weight : 0f;

        // ---- digistruct: the robot builds up from nothing over the arrival ----
        private Vector3 baseScale;
        private float materializeTime, materializeDuration;

        public void Materialize(float duration)
        {
            if (baseScale == Vector3.zero) baseScale = transform.localScale;
            materializeDuration = Mathf.Max(0.05f, duration);
            materializeTime = 0f;
            transform.localScale = baseScale * 0.02f;
        }

        private void UpdateMaterialize(float dt)
        {
            if (materializeDuration <= 0f) return;
            materializeTime += dt;
            float k = Mathf.Clamp01(materializeTime / materializeDuration);
            float e = k * k * (3f - 2f * k);
            transform.localScale = baseScale * Mathf.Lerp(0.02f, 1f, e);
            if (k >= 1f) materializeDuration = 0f;
        }

        // ---------------- update ----------------

        private void LateUpdate()
        {
            if (lib == null || Ragdolled) return;
            float dt = Time.deltaTime;
            TrackObservedVelocity(dt);
            combatTimer -= dt;

            if (!dead && health && !health.alive) OnDeath();
            if (!isJack && SkipThisFrame(ref dt)) return;
            ChooseLocomotion(dt);

            // Rest pose, then each layer on top.
            for (int i = 0; i < bones.Length; i++) { curRot[i] = restRot[i]; curPos[i] = restPos[i]; }
            ApplyLocomotion(dt);
            ApplyLayer(action, dt, false);
            if (shootClip != null && gesture.clip == shootClip && gesture.target > 0f && Time.time > aimHoldUntil) StopGesture(0.2f);
            ApplyLayer(gesture, dt, true);
            if (!dead && aimPitch != null) ApplyAim(dt);
            UpdateMaterialize(dt);

            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i]) continue;
                bones[i].localRotation = curRot[i];
                bones[i].localPosition = curPos[i];
            }
            if (!isJack && !dead) ApplySiegeTwist(dt);
            if (isJack && shootClip != null) ApplyShootPose(dt);
        }

        private bool armSearched;
        private Transform rootBone, upperArm, handBone, weaponBone, neckBone, headBone;

        private bool ArmBones()
        {
            if (!armSearched)
            {
                armSearched = true;
                foreach (var b in bones)
                {
                    if (!b) continue;
                    switch (b.name)
                    {
                        case "Root": rootBone = b; break;
                        case "R_Upperarm": upperArm = b; break;
                        case "R_Hand": handBone = b; break;
                        case "R_Weapon_Bone": weaponBone = b; break;
                        case "Neck": neckBone = b; break;
                        case "Head": headBone = b; break;
                    }
                }
            }
            return rootBone && upperArm && handBone && weaponBone;
        }

        /// <summary>
        /// While he shoots, the pistol points at what he's shooting at: the upper arm turns so the barrel lines up with
        /// the aim point and the gun stays upright. Strafing, his body turns left (right shoulder to the target) while
        /// the arm and his head stay on it. Each shot kicks the gun up at the shoulder and wrist.
        /// </summary>
        private void ApplyShootPose(float dt)
        {
            float w = AimWeight;
            bodyTurn = Mathf.MoveTowards(bodyTurn, w > 0.01f ? strafeTurnWant : 0f, StrafeTurnSpeed * dt);
            recoil *= Mathf.Exp(-RecoilDecay * dt);
            if (!ArmBones()) return;
            if (bodyTurn > 0.01f)
            {
                rootBone.rotation = Quaternion.AngleAxis(-bodyTurn, Vector3.up) * rootBone.rotation;
                if (neckBone) neckBone.rotation = Quaternion.AngleAxis(bodyTurn * 0.3f, Vector3.up) * neckBone.rotation;
                if (headBone) headBone.rotation = Quaternion.AngleAxis(bodyTurn * 0.45f, Vector3.up) * headBone.rotation;
            }
            if (w <= 0.001f || !input) return;
            var target = AimPoint();
            for (int pass = 0; pass < 2; pass++)   // turning the arm moves the gun a little: settle it in two steps
            {
                var dir = target - weaponBone.position;
                if (dir.sqrMagnitude < 1e-4f) break;
                // The barrel runs along the weapon bone's +Z, the top of the slide is +Y.
                var delta = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Inverse(weaponBone.rotation);
                upperArm.rotation = Quaternion.Slerp(Quaternion.identity, delta, w) * upperArm.rotation;
            }
            if (recoil > 0.05f)
            {
                var f = weaponBone.forward;
                var kick = Quaternion.FromToRotation(f, Vector3.RotateTowards(f, Vector3.up, recoil * Mathf.Deg2Rad, 0f));
                upperArm.rotation = Quaternion.Slerp(Quaternion.identity, kick, 0.35f * w) * upperArm.rotation;
                handBone.rotation = Quaternion.Slerp(Quaternion.identity, kick, 0.65f * w) * handBone.rotation;
            }
        }

        /// <summary>Where his shots are going: along the aim ray, past his own body.</summary>
        private Vector3 AimPoint()
        {
            var ray = input.GetAimRay();
            var dir = ray.direction.normalized;
            float along = Mathf.Max(0f, Vector3.Dot(transform.position - ray.origin, dir)) + 1f;
            var start = ray.origin + dir * along;
            float dist = 300f;
            if (Physics.Raycast(start, dir, out var hit, dist, LayerIndex.CommonMasks.bullet, QueryTriggerInteraction.Ignore))
                dist = Mathf.Max(3f, hit.distance);
            return start + dir * dist;
        }

        // ---- siege mode: the legs stay planted where it dug in, the upper body swivels on the hips to track ----
        private int torsoIndex = -2;
        private float siegeTwist;
        private const float SiegeTwistSpeed = 100f, SiegeTwistMax = 170f;   // degrees per second, degrees

        private void ApplySiegeTwist(float dt)
        {
            if (torsoIndex == -2) torsoIndex = Array.FindIndex(bones, b => b && b.name == "Torso");
            if (torsoIndex < 0 || !bones[torsoIndex]) return;
            bool sieging = action.clip != null && action.weight > 0.01f && action.clip.name.StartsWith("Siege") && action.clip.name != "SiegeEnd";
            float want = 0f;
            if (sieging && input)
            {
                var fwd = transform.forward; fwd.y = 0f;
                var aim = input.aimDirection; aim.y = 0f;
                if (fwd.sqrMagnitude > 1e-4f && aim.sqrMagnitude > 1e-4f)
                    want = Mathf.Clamp(Vector3.SignedAngle(fwd, aim, Vector3.up), -SiegeTwistMax, SiegeTwistMax);
            }
            siegeTwist = Mathf.MoveTowards(siegeTwist, want, SiegeTwistSpeed * dt);
            if (Mathf.Abs(siegeTwist) < 0.01f) return;
            var t = bones[torsoIndex];
            t.rotation = Quaternion.AngleAxis(siegeTwist, Vector3.up) * t.rotation;
        }

        // ---- level of detail: robots far away or off screen are posed less often (their clocks keep running) ----
        private Renderer[] renderers;
        private float lodPending;
        private int lodFrame = UnityEngine.Random.Range(0, 60);   // spread the skipped frames across robots
        private static Camera cam;
        private static int camFrame = -1;

        private bool SkipThisFrame(ref float dt)
        {
            lodPending += dt;
            int every = LodInterval();
            if (every > 1 && (++lodFrame % every) != 0) return true;
            dt = lodPending;
            lodPending = 0f;
            return false;
        }

        private int LodInterval()
        {
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            bool visible = false;
            foreach (var r in renderers) if (r && r.isVisible) { visible = true; break; }
            if (!visible) return 6;                  // off screen: ~10 poses a second is plenty for nobody to see
            if (camFrame != Time.frameCount) { camFrame = Time.frameCount; cam = Camera.main; }
            if (!cam) return 1;
            float d = (cam.transform.position - transform.position).sqrMagnitude / Mathf.Max(0.25f, transform.lossyScale.x * transform.lossyScale.x);
            if (d > 90f * 90f) return 4;
            if (d > 55f * 55f) return 3;
            if (d > 30f * 30f) return 2;
            return 1;
        }

        /// <summary>Set by <see cref="HJRagdoll"/> once physics has the bones; the player stops posing them.</summary>
        [NonSerialized] public bool Ragdolled;

        private void OnDeath()
        {
            dead = true;
            gesture.target = 0f;
            var kind = robot ? robot.type : (RobotType?)null;
            var push = Velocity() + UnityEngine.Random.insideUnitSphere * 0.8f;
            // Borderlands 2's WAR and Super Badass Loaders (and Saturn) have no death animation: straight into the ragdoll.
            if (kind == RobotType.WarLoader || kind == RobotType.SuperBadassLoader || kind == RobotType.Saturn || Crawling)
            {
                HJRagdoll.Begin(this, 0f, false, push);
                return;
            }
            var options = new List<string>();
            // The EXP Loader's blast takes its upper body; its legs play Borderlands 2's AnimRandom_DeathLegs on their own.
            bool exp = kind == RobotType.ExpLoader && Has("DeathLegs1");
            var names = exp ? new[] { "DeathLegs1", "DeathLegs2" } : new[] { "Death", "Death2", "Death3" };
            foreach (var n in names) if (Has(n)) options.Add(n);
            string clip = options.Count > 0 ? options[UnityEngine.Random.Range(0, options.Count)] : "Death";
            if (Has(clip)) PlayAction(clip, 0f, 0.08f, hold: true);
            // The rest (bDeathAnimRagdoll): part of the death animation, then limp. The EXP's legs see theirs through.
            if (kind.HasValue && kind.Value.IsLoader())
                HJRagdoll.Begin(this, Length(clip) * (exp ? 0.9f : 0.45f), exp, push * 0.3f);
        }

        private int[] Binding(HJClip clip)
        {
            if (bindings.TryGetValue(clip, out var map)) return map;
            map = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++) map[i] = Array.IndexOf(clip.bones, bones[i].name);
            bindings[clip] = map;
            return map;
        }

        private void Sample(HJClip clip, float t, int bone, int[] map, out Quaternion q, out Vector3 p)
        {
            int track = map[bone];
            q = restRot[bone]; p = restPos[bone];
            if (track < 0) return;
            clip.Frame(t, out int a, out int b, out float w);
            var r = clip.rot[track];
            if (r != null) q = Quaternion.Slerp(r[a], r[b], w);
            var ps = clip.pos[track];
            if (ps != null) p = Vector3.Lerp(ps[a], ps[b], w);
        }

        private void ApplyLayer(Layer layer, float dt, bool upperOnly)
        {
            if (layer.clip == null) return;
            layer.weight = Mathf.MoveTowards(layer.weight, layer.target, layer.fadeRate * dt);
            float prev = layer.time;
            layer.time += dt * layer.speed;
            var clip = layer.clip;
            if (!clip.loop && layer.time >= clip.length && Chain.TryGetValue(clip.name, out var next) && lib.clips.TryGetValue(next, out var nextClip))
            {
                // Start -> Loop transitions an AnimatorController would make on its own.
                float over = (layer.time - clip.length) / Mathf.Max(0.01f, layer.speed);
                layer.clip = nextClip; layer.time = over; layer.speed = 1f; clip = nextClip;
            }
            if (!clip.loop && layer.time >= clip.length)
            {
                layer.time = clip.length;
                if (!layer.hold && layer.target > 0f) { layer.target = 0f; layer.fadeRate = 1f / 0.15f; }
            }
            FireCues(clip, prev, layer.time, footsteps: false);
            if (layer.weight <= 0.001f) { if (layer.target <= 0f) layer.clip = null; return; }

            bool masked = upperOnly || clip.upperMask || (layer == action && TorsoActions.Contains(clip.name) && IsMoving());
            var map = Binding(clip);
            for (int i = 0; i < bones.Length; i++)
            {
                if (masked && !upper[i]) continue;
                if (upperOnly && map[i] < 0) continue;
                Sample(clip, layer.time, i, map, out var q, out var p);
                curRot[i] = Quaternion.Slerp(curRot[i], q, layer.weight);
                curPos[i] = Vector3.Lerp(curPos[i], p, layer.weight);
            }
        }

        private void ApplyAim(float dt)
        {
            if (!input || aimPitch == null) return;
            var aim = input.aimDirection;
            float pitch = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;
            var fwd = transform.forward; fwd.y = 0f;
            var flat = aim; flat.y = 0f;
            float yaw = fwd.sqrMagnitude > 1e-4f && flat.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(fwd, flat, Vector3.up) : 0f;
            float weight = body && body.isSprinting ? 0.25f : 1f;
            // Siege mode: the torso swivels on the hips instead (ApplySiegeTwist). The loader aim poses swing the
            // shoulder bones (up to 35 degrees) but not the collarbones, so any aim offset while planted pulled the
            // shoulder-mounted guns away from the armour they sit on. Fade the aim offset out for the whole sequence.
            bool siege = action.clip != null && action.weight > 0.01f && action.clip.name.StartsWith("Siege");
            siegeAimFade = Mathf.MoveTowards(siegeAimFade, siege ? 1f : 0f, dt * 4f);
            weight *= 1f - siegeAimFade;
            pitchCycle = Mathf.Lerp(pitchCycle, Mathf.Clamp01(0.5f + pitch / 140f), 1f - Mathf.Exp(-18f * dt));
            yawCycle = Mathf.Lerp(yawCycle, Mathf.Clamp01(0.5f + yaw / 180f), 1f - Mathf.Exp(-18f * dt));
            Additive(aimPitch, Mathf.Lerp(0.5f, pitchCycle, weight));
            if (aimYaw != null) Additive(aimYaw, Mathf.Lerp(0.5f, yawCycle, weight));
        }

        private void Additive(HJClip clip, float cycle)
        {
            var map = Binding(clip);
            bool upperOnly = !isJack;
            float t = cycle * (clip.frames - 1) / clip.fps;
            int refFrame = (clip.frames - 1) / 2;
            for (int i = 0; i < bones.Length; i++)
            {
                int track = map[i];
                if (track < 0 || clip.rot[track] == null || (upperOnly && !upper[i])) continue;
                clip.Frame(t, out int a, out int b, out float w);
                var q = Quaternion.Slerp(clip.rot[track][a], clip.rot[track][b], w);
                curRot[i] = curRot[i] * (Quaternion.Inverse(clip.rot[track][refFrame]) * q);
            }
        }

        // ---------------- locomotion ----------------

        // Only the machine simulating a body (the host, for robots) has a real motor velocity; everyone else sees the
        // body moved by network updates with velocity zero. So on those machines speed comes from the body's actual
        // movement, smoothed, which is why other players saw loaders slide around in their idle pose.
        private Vector3 lastBodyPos, observedVelocity;
        private bool hasLastBodyPos;

        private void TrackObservedVelocity(float dt)
        {
            var p = body ? body.transform.position : transform.position;
            if (hasLastBodyPos && dt > 0.0001f)
            {
                var instant = (p - lastBodyPos) / dt;
                if (instant.sqrMagnitude > 2500f) instant = Vector3.zero;   // a teleport, not movement
                observedVelocity = Vector3.Lerp(observedVelocity, instant, 1f - Mathf.Exp(-dt * 10f));
            }
            lastBodyPos = p;
            hasLastBodyPos = true;
        }

        private Vector3 Velocity()
        {
            bool simulatedHere = !body || body.hasEffectiveAuthority;
            if (simulatedHere)
            {
                if (motor) return motor.velocity;
                if (rb) return rb.velocity;
            }
            return observedVelocity;
        }

        private bool IsMoving()
        {
            var v = Velocity(); v.y = 0f;
            return v.magnitude > 0.4f;
        }

        private void Want(string clip, float weight, float rate = 1f)
        {
            if (weight <= 0f || lib == null || !lib.clips.TryGetValue(clip, out var c)) return;
            if (!locoClips.Contains(c)) { locoClips.Add(c); locoWeight[c] = 0f; locoTime[c] = UnityEngine.Random.value * c.length; }
            locoTarget[c] = (locoTarget.TryGetValue(c, out var w) ? w : 0f) + weight;
            locoRate[c] = rate;
        }

        private void ChooseLocomotion(float dt)
        {
            foreach (var c in locoClips) locoTarget[c] = 0f;
            if (dead) return;
            var v = Velocity();
            var flat = new Vector3(v.x, 0f, v.z);
            float speed = flat.magnitude;
            bool grounded = !motor || motor.isGrounded;

            if (isJack) JackLocomotion(v, flat, speed, grounded);
            else if (robot) RobotLocomotion(speed, grounded);
            else Want("Idle", 1f);
            wasGrounded = grounded;
        }

        // Jack's run, backpedal, strafe and sprint are Borderlands 2's own cycles (Anim_Jack: Run_F/B/R/L, sprint_F)
        // with the strides lengthened (1.3-1.5x the ground per cycle), so his legs turn over slower with bigger steps,
        // like the other survivors. Ground speeds measured from their planted feet, m/s at model scale 1. Playback
        // matches his real speed so the feet stay planted, capped at 2x so the legs never blur.
        private const float JackRunF = 4.49f, JackRunB = 4.40f, JackRunR = 4.66f, JackRunL = 4.42f, JackSprint = 5.90f, JackMaxRate = 2f;
        // Off the ground the legs slow down: run cycles still fading out drop to this rate, and the air poses blend in
        // over AirBlend seconds instead of the ground's GroundBlend.
        private const float AirLegRate = 0.35f, AirBlend = 0.3f, GroundBlend = 0.18f;
        private float locoBlend = GroundBlend;

        private void JackLocomotion(Vector3 v, Vector3 flat, float speed, bool grounded)
        {
            float moveSpeed = body ? Mathf.Max(1f, body.moveSpeed) : 7f;
            locoBlend = grounded ? GroundBlend : AirBlend;
            if (!grounded)
            {
                foreach (var c in locoClips)
                    if (c.name.StartsWith("Run") || c.name == "Sprint")
                        locoRate[c] = Mathf.Min(locoRate.TryGetValue(c, out var r) ? r : 1f, AirLegRate);
                if (wasGrounded && v.y > 1f) PlayAction("Jump", 0f, 0.08f);
                if (motor && motor.jumpCount > lastJumpCount && motor.jumpCount > 1) PlayAction("BonusJump", 0f, 0.08f);
                float up = Mathf.Clamp01(0.5f + v.y / 10f);
                Want("Ascend", up); Want("Descend", 1f - up);
            }
            else
            {
                if (!wasGrounded && v.y < -6f) PlayAction("LightImpact", 0f, 0.04f);
                if (speed < 0.3f) { Want("Idle", 1f); strafeTurnWant = 0f; }
                else if (body && body.isSprinting) Want("Sprint", 1f, Mathf.Clamp(speed / (JackSprint * StrideScale()), 0.5f, JackMaxRate));
                else
                {
                    var local = transform.InverseTransformDirection(flat / speed);
                    // Shooting on the move: strafing turns his body left, and the legs run relative to where it faces.
                    strafeTurnWant = AimWeight > 0.01f ? StrafeTurnMax * Mathf.Clamp01(Mathf.Abs(local.x)) : 0f;
                    local = Quaternion.AngleAxis(bodyTurn, Vector3.up) * local;
                    float f = Mathf.Max(0f, local.z), bk = Mathf.Max(0f, -local.z), r = Mathf.Max(0f, local.x), l = Mathf.Max(0f, -local.x);
                    float sum = f + bk + r + l;
                    // One shared rate for the blend (from the blended ground speed) so diagonal feet stay in step.
                    float refSpeed = sum > 0f ? (f * JackRunF + bk * JackRunB + r * JackRunR + l * JackRunL) / sum : JackRunF;
                    float rate = Mathf.Clamp(speed / (refSpeed * StrideScale()), 0.5f, JackMaxRate);
                    float blend = Mathf.Clamp01(speed / (moveSpeed * 0.3f));
                    Want("Idle", 1f - blend);
                    if (sum > 0f)
                    {
                        Want("RunForward", blend * f / sum, rate); Want("RunBackward", blend * bk / sum, rate);
                        Want("RunRight", blend * r / sum, rate); Want("RunLeft", blend * l / sum, rate);
                    }
                }
            }
            if (motor) lastJumpCount = grounded ? 0 : motor.jumpCount;
        }

        // Ground speeds measured from Borderlands 2's own loader cycles (planted-foot speed, m/s at the GUN Loader's size).
        // Bigger loaders are scaled-up skeletons, so their stride and speeds scale with them.
        private const float LoaderWalk = 0.6f, LoaderRun = 2.0f, LoaderSprint = 4.8f, LoaderInjured = 1.55f;

        private void RobotLocomotion(float speed, bool grounded)
        {
            bool combat = combatTimer > 0f;
            switch (robot.type)
            {
                case RobotType.Surveyor:
                    if (speed < 0.5f) Want(combat ? "CombatIdle" : "Idle", 1f);
                    else Want(combat ? "CombatMove" : "Move", 1f, Mathf.Clamp(speed / 6f, 0.6f, 1.8f));
                    return;
                case RobotType.Constructor:
                case RobotType.BadassConstructor:
                    Want("Idle", 1f);   // stays planted in construct mode; building and the laser play on the action layer
                    return;
            }
            float s = StrideScale();
            bool legLost = body && body.HasBuff(JackBuffs.LegLost);
            if (legLost && Has("CrawlIdle"))
            {
                // Borderlands 2: a loader that's lost a leg drags itself along on its torso and the leg it has left
                // (Torso_Idle, Torso_L_Leg_F/B/L/R).
                if (speed < 0.15f * s) { Want("CrawlIdle", 1f); return; }
                var v = Velocity(); v.y = 0f;
                var local = transform.InverseTransformDirection(v.normalized);
                float f = Mathf.Max(0f, local.z), bk = Mathf.Max(0f, -local.z), r = Mathf.Max(0f, local.x), l = Mathf.Max(0f, -local.x);
                float sum = Mathf.Max(0.001f, f + bk + r + l);
                float rate = Mathf.Clamp(speed / (0.6f * s), 0.5f, 1.8f);
                Want("CrawlF", f / sum, rate); Want("CrawlB", bk / sum, rate);
                Want("CrawlR", r / sum, rate); Want("CrawlL", l / sum, rate);
                return;
            }
            if (legLost)
            {
                if (speed < 0.2f * s) Want("InjuredIdle", 1f);
                else Want("InjuredMove", 1f, Mathf.Clamp(speed / (LoaderInjured * s), 0.5f, 1.8f));
                return;
            }
            if (speed < 0.2f * s) Want("Idle", 1f);
            else if (speed < 1.3f * s) Want("Walk", 1f, Mathf.Clamp(speed / (LoaderWalk * s), 0.5f, 2f));
            else if (speed < 3.4f * s) Want("Run", 1f, Mathf.Clamp(speed / (LoaderRun * s), 0.5f, 1.8f));
            else Want("Sprint", 1f, Mathf.Clamp(speed / (LoaderSprint * s), 0.5f, 1.8f));
        }

        private float strideScale;
        private float StrideScale()
        {
            if (strideScale <= 0f) strideScale = Mathf.Max(0.1f, (baseScale != Vector3.zero ? baseScale : transform.localScale).x);
            return strideScale;
        }

        private void ApplyLocomotion(float dt)
        {
            float total = 0f;
            HJClip dominant = null; float best = 0f;
            for (int k = locoClips.Count - 1; k >= 0; k--)
            {
                var c = locoClips[k];
                float w = Mathf.MoveTowards(locoWeight[c], locoTarget[c], dt / (isJack ? locoBlend : 0.18f));
                locoWeight[c] = w;
                if (w <= 0.001f && locoTarget[c] <= 0f) { locoClips.RemoveAt(k); locoWeight.Remove(c); locoTarget.Remove(c); continue; }
                float prev = locoTime[c];
                locoTime[c] = prev + dt * (locoRate.TryGetValue(c, out var r) ? r : 1f);
                if (w > best) { best = w; dominant = c; }
                total += w;
            }
            if (dominant != null && motor && motor.isGrounded) FireCues(dominant, locoTime[dominant] - dt * locoRate[dominant], locoTime[dominant], footsteps: true);
            if (total <= 0.001f) return;

            float acc = 0f;
            foreach (var c in locoClips)
            {
                float w = locoWeight[c];
                if (w <= 0.001f) continue;
                var map = Binding(c);
                float f = w / (acc + w);
                for (int i = 0; i < bones.Length; i++)
                {
                    Sample(c, locoTime[c], i, map, out var q, out var p);
                    if (acc <= 0f) { curRot[i] = q; curPos[i] = p; }
                    else { curRot[i] = Quaternion.Slerp(curRot[i], q, f); curPos[i] = Vector3.Lerp(curPos[i], p, f); }
                }
                acc += w;
            }
        }

        // ---------------- cues ----------------

        private void FireCues(HJClip clip, float from, float to, bool footsteps)
        {
            if (clip.cues.Count == 0 || to <= from) return;
            if (clip.loop && clip.length > 0f)
            {
                float a = from % clip.length, span = to - from;
                if (a < 0f) a += clip.length;
                float b = a + span;
                Fire(clip, a, Mathf.Min(b, clip.length), footsteps);
                if (b > clip.length) Fire(clip, -0.0001f, b - clip.length, footsteps);
            }
            else Fire(clip, from, to, footsteps);
        }

        private void Fire(HJClip clip, float a, float b, bool footsteps)
        {
            foreach (var cue in clip.cues)
            {
                if (cue.time <= a || cue.time > b) continue;
                if (cue.ev == "FOOTSTEP")
                {
                    if (footsteps && lib.footstepEvent != null) HJSounds.Play(lib.footstepEvent, transform.position, 0.6f);
                }
                else HJSounds.Play(cue.ev, transform, 1f);
            }
        }
    }
}
