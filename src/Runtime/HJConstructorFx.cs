using System.Collections;
using HandsomeJack.Content;
using RoR2;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// The Constructor's Borderlands 2 behavior on every client: it stays planted in construct mode, builds robots with a
    /// construction beam from its eye (Construct_Mode start / loop / end) while they digistruct in, and fights with its
    /// construct-mode laser (Attack_Construct_Laser start / loop / end) as a visible red beam.
    /// </summary>
    public class HJConstructorFx : MonoBehaviour
    {
        private static Material beamMaterial;
        private static bool searched;

        private CharacterBody body;
        private LineRenderer beam;                                 // weld laser (the centre beam of the Badass's three)
        private LineRenderer sideA, sideB;                         // the Badass Constructor's two outer laser points
        private bool triple;
        private float spread;
        private string loopEvent = "Mon_Constructor_Laser_Loop", stopEvent = "Mon_Constructor_Laser_Stop";
        private readonly System.Collections.Generic.List<(LineRenderer lr, Vector3 spot, float until)> builds =
            new System.Collections.Generic.List<(LineRenderer, Vector3, float)>();
        private Vector3 beamTarget;
        private float laserTimer;
        private bool lasering, building;

        /// <summary>True while a laser, a build beam or the nuke launch sequence is still playing.</summary>
        public bool Animating => lasering || building || Time.time < busyUntil;
        private float busyUntil;

        /// <summary>Holds off the build and laser animations (the nuke launch sequence owns the body until then).</summary>
        public void Busy(float seconds) => busyUntil = seconds > 0f ? Time.time + seconds : 0f;
        private bool IsBusy => Time.time < busyUntil;
        private AudioSource buildLoop;
        private Transform eye;

        private static readonly Color BuildColor = new Color(1f, 0.78f, 0.25f, 1f);
        private static readonly Color LaserColor = new Color(1f, 0.18f, 0.12f, 1f);

        public static HJConstructorFx Of(GameObject go) => go ? go.GetComponent<HJConstructorFx>() : null;

        private void Start()
        {
            body = GetComponent<CharacterBody>();
            beam = MakeBeam("HJConstructorLaser");
            sideA = MakeBeam("HJConstructorLaserA");
            sideB = MakeBeam("HJConstructorLaserB");
        }

        private LineRenderer MakeBeam(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.numCapVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = BeamMaterial();
            lr.enabled = false;
            return lr;
        }

        private void OnDestroy() => HJSounds.Stop(ref buildLoop);

        private static Material BeamMaterial()
        {
            if (searched) return beamMaterial;
            searched = true;
            foreach (var key in new[] { "RoR2/Base/Golem/LaserGolem.prefab", "RoR2/Base/Engi/LaserEngiTurret.prefab", "RoR2/Base/Titan/LaserTitan.prefab" })
            {
                try
                {
                    var locs = Addressables.LoadResourceLocationsAsync(key).WaitForCompletion();
                    if (locs == null || locs.Count == 0) continue;
                    var prefab = Addressables.LoadAssetAsync<GameObject>(key).WaitForCompletion();
                    var lr = prefab ? prefab.GetComponentInChildren<LineRenderer>(true) : null;
                    if (lr && lr.sharedMaterial) { beamMaterial = lr.sharedMaterial; return beamMaterial; }
                }
                catch { }
            }
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader) beamMaterial = new Material(shader);
            return beamMaterial;
        }

        private Transform Eye()
        {
            if (eye) return eye;
            var loc = GetComponent<ModelLocator>();
            var cl = loc && loc.modelTransform ? loc.modelTransform.GetComponent<ChildLocator>() : null;
            eye = cl ? cl.FindChild("Muzzle") : null;
            return eye ? eye : transform;
        }

        private HJAnimPlayer Player() => HJAnimPlayer.Find(gameObject);

        /// <summary>Build a robot at a spot: construct start, a beam to it while it digistructs, then construct end.
        /// A Badass Constructor builds three at once, so each build gets its own beam.</summary>
        public void Build(Vector3 spot, float duration)
        {
            LineRenderer lr = null;
            for (int i = 0; i < builds.Count; i++)
                if (Time.time >= builds[i].until) { lr = builds[i].lr; builds.RemoveAt(i); break; }
            if (!lr) lr = MakeBeam("HJConstructorBuildBeam");
            builds.Add((lr, spot, Time.time + duration));
            if (building) return;
            building = true;
            var p = Player();
            if (p && !lasering && !IsBusy) p.PlayAction("BuildStart", Mathf.Min(0.9f, duration * 0.3f));   // chains into BuildLoop
            HJSounds.Play("Mon_Constructor_Transform_Construct", transform, 0.9f);
            buildLoop = HJSounds.Loop("Mon_Constructor_Cnstrct", transform, 0.8f);
        }

        private void FinishBuilding()
        {
            building = false;
            HJSounds.Stop(ref buildLoop);
            HJSounds.Play("Mon_Constructor_Construct_End", transform, 1f);
            var p = Player();
            if (p && !lasering && !IsBusy) p.PlayAction("BuildEnd");
        }

        /// <summary>Called each time the weld laser fires (every 0.5 s); keeps the beam and loop going while refreshed.</summary>
        public void Laser(Vector3 hitPoint)
        {
            triple = false;
            loopEvent = "Mon_Constructor_Laser_Loop"; stopEvent = "Mon_Constructor_Laser_Stop";
            StartLaser(hitPoint);
        }

        /// <summary>Badass Constructor: three laser points that start apart and focus into one (Attack ThreeLaser).
        /// <paramref name="spreadNow"/> is how far the outer beams land from the centre beam.</summary>
        public void Laser3(Vector3 hitPoint, float spreadNow)
        {
            triple = true;
            spread = spreadNow;
            loopEvent = "Mon_Constructor_Laser3_Loop"; stopEvent = "Mon_Constructor_Laser3_Off";
            StartLaser(hitPoint);
        }

        private void StartLaser(Vector3 hitPoint)
        {
            laserTimer = 0.75f;
            beamTarget = hitPoint;
            if (lasering) return;
            lasering = true;
            var p = Player();
            if (p && !IsBusy) p.PlayAction("LaserStart", 0.35f);   // chains into LaserLoop
            var audio = HJRobotAudio.Of(gameObject);
            if (audio) audio.Beam(loopEvent, stopEvent, 0.75f);
        }

        private void Update()
        {
            if (lasering)
            {
                var audio = HJRobotAudio.Of(gameObject);
                if (audio) audio.Beam(loopEvent, stopEvent, 0.75f);
                if ((laserTimer -= Time.deltaTime) <= 0f)
                {
                    lasering = false;
                    var p = Player();
                    if (p && !IsBusy) p.PlayAction(building ? "BuildLoop" : "LaserEnd");
                }
            }
            bool alive = body && body.healthComponent && body.healthComponent.alive;
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 40f);
            float size = transform.localScale.x * (body && body.GetComponent<Components.HJRobot>() && body.GetComponent<Components.HJRobot>().type == RobotType.BadassConstructor ? 2f : 1f);
            bool anyBuild = false;
            foreach (var b in builds)
            {
                bool on = alive && Time.time < b.until;
                anyBuild |= on;
                if (!b.lr) continue;
                b.lr.enabled = on;
                if (!on) continue;
                b.lr.startColor = BuildColor; b.lr.endColor = BuildColor;
                b.lr.startWidth = 0.18f * size * flicker; b.lr.endWidth = 0.11f * size * flicker;
                b.lr.SetPosition(0, Eye().position);
                b.lr.SetPosition(1, b.spot);
            }
            if (building && !anyBuild) FinishBuilding();

            if (!beam) return;
            bool on3 = lasering && alive && triple;
            if (sideA) sideA.enabled = on3;
            if (sideB) sideB.enabled = on3;
            beam.enabled = lasering && alive;
            if (!beam.enabled) return;
            var eyePos = Eye().position;
            float focus = triple ? Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(1f - spread / 3f)) : 1f; // the focused beam is thicker
            SetBeam(beam, eyePos, beamTarget, 0.3f * size * flicker * focus);
            if (on3 && sideA && sideB)
            {
                var toTarget = beamTarget - eyePos;
                var right = Vector3.Cross(Vector3.up, toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward).normalized;
                var lateral = right * 0.7f * size;
                SetBeam(sideA, eyePos + lateral, beamTarget + right * spread, 0.2f * size * flicker);
                SetBeam(sideB, eyePos - lateral, beamTarget - right * spread, 0.2f * size * flicker);
            }
        }

        private static void SetBeam(LineRenderer lr, Vector3 from, Vector3 to, float width)
        {
            lr.startColor = LaserColor; lr.endColor = LaserColor;
            lr.startWidth = width; lr.endWidth = width * 0.6f;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
        }

        /// <summary>The nearest live Constructor to a point, for a robot it is building.</summary>
        public static HJConstructorFx Nearest(Vector3 point, float range)
        {
            HJConstructorFx best = null; float bestD = range * range;
            foreach (var cb in CharacterBody.readOnlyInstancesList)
            {
                if (!cb) continue;
                var r = cb.GetComponent<Components.HJRobot>();
                if (!r || !r.type.IsConstructor()) continue;
                float d = (cb.corePosition - point).sqrMagnitude;
                if (d < bestD) { var fx = cb.GetComponent<HJConstructorFx>(); if (fx) { best = fx; bestD = d; } }
            }
            return best;
        }
    }
}
