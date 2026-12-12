using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// A Hyperion turret's aim (every client): BL2's Skel_HyperionTurret_Gun turns on its post (TurretPitch01, yaw) and
    /// tilts its gun (TurretPitch02, pitch) toward what the AI is aiming at, at a heavy turret's pace, relative to whatever
    /// it stands or is bolted on. While it turns it runs Borderlands 2's Wep_Soldier_Turret_Scan_Motor loop.
    /// The skill fires only once the barrel is on target (<see cref="OnTarget"/>).
    /// Runs after the animation player and the ground fixer, so its turn is what's drawn.
    /// </summary>
    [DefaultExecutionOrder(25000)]
    public class HJTurretRig : MonoBehaviour
    {
        public const float YawSpeed = 160f, PitchSpeed = 110f, MinPitch = -50f, MaxPitch = 65f;

        private CharacterBody body;
        private InputBankTest input;
        private Transform yawBone, pitchBone, model;
        private Quaternion yawRest, pitchRest;
        private float yaw, pitch, turning;
        private AudioSource motor;
        private bool found;

        /// <summary>Degrees between where the gun points and where the AI wants it.</summary>
        public float AimError { get; private set; } = 180f;
        public bool OnTarget => AimError < 12f;

        public static HJTurretRig Of(GameObject go) => go ? go.GetComponent<HJTurretRig>() : null;

        private void Awake()
        {
            body = GetComponent<CharacterBody>();
            input = GetComponent<InputBankTest>();
        }

        private bool Find()
        {
            if (found) return yawBone && pitchBone;
            var ml = GetComponent<ModelLocator>();
            model = ml ? ml.modelTransform : null;
            if (!model) return false;
            found = true;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "TurretPitch01") yawBone = t;
                else if (t.name == "TurretPitch02") pitchBone = t;
            }
            if (yawBone) yawRest = yawBone.localRotation;
            if (pitchBone) pitchRest = pitchBone.localRotation;
            return yawBone && pitchBone;
        }

        private void LateUpdate()
        {
            if (!body || !Find()) return;
            bool alive = body.healthComponent && body.healthComponent.alive;
            float wantYaw = yaw, wantPitch = pitch;
            if (alive && input)
            {
                // The aim in the turret's own frame (its base: up is whatever it's bolted to points it at).
                var local = model.InverseTransformDirection(input.aimDirection);
                if (local.sqrMagnitude > 1e-4f)
                {
                    wantYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    wantPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(local.y / local.magnitude, -1f, 1f)) * Mathf.Rad2Deg, MinPitch, MaxPitch);
                }
            }
            float dt = Time.deltaTime;
            float ny = Mathf.MoveTowardsAngle(yaw, wantYaw, YawSpeed * dt);
            float np = Mathf.MoveTowards(pitch, wantPitch, PitchSpeed * dt);
            turning = Mathf.Abs(Mathf.DeltaAngle(ny, yaw)) + Mathf.Abs(np - pitch) > 0.05f ? 0.15f : turning - dt;
            yaw = ny; pitch = np;
            AimError = Mathf.Abs(Mathf.DeltaAngle(yaw, wantYaw)) + Mathf.Abs(pitch - wantPitch);

            // Yaw about the base's up, pitch about the gun's own side axis (the bones keep their bind rotations).
            yawBone.localRotation = yawRest;
            pitchBone.localRotation = pitchRest;
            var up = model.up;
            yawBone.rotation = Quaternion.AngleAxis(yaw, up) * yawBone.rotation;
            var side = Vector3.Cross(up, Quaternion.AngleAxis(yaw, up) * model.forward).normalized;
            pitchBone.rotation = Quaternion.AngleAxis(-pitch, side) * pitchBone.rotation;

            // Wep_Soldier_Turret_Scan_Motor while it swings round.
            if (alive && turning > 0f) { if (!motor) motor = HJSounds.Loop("Wep_Soldier_Turret_Scan_Motor", transform, 0.45f); }
            else HJSounds.Stop(ref motor);
        }

        private void OnDisable() => HJSounds.Stop(ref motor);
    }
}
