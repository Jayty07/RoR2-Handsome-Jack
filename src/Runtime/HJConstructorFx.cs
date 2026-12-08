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
        private LineRenderer beam;
        private Vector3 beamTarget;
        private float laserTimer, buildTimer;
        private bool lasering, building;
        private AudioSource buildLoop;
        private Transform eye;

        private static readonly Color BuildColor = new Color(1f, 0.78f, 0.25f, 1f);
        private static readonly Color LaserColor = new Color(1f, 0.18f, 0.12f, 1f);

        public static HJConstructorFx Of(GameObject go) => go ? go.GetComponent<HJConstructorFx>() : null;

        private void Start()
        {
            body = GetComponent<CharacterBody>();
            var go = new GameObject("HJConstructorBeam");
            go.transform.SetParent(transform, false);
            beam = go.AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.numCapVertices = 4;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.sharedMaterial = BeamMaterial();
            beam.enabled = false;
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

        /// <summary>Build a robot at a spot: construct start, beam and loop while it digistructs, then construct end.</summary>
        public void Build(Vector3 spot, float duration)
        {
            StopAllCoroutines();
            StartCoroutine(BuildRoutine(spot, duration));
        }

        private IEnumerator BuildRoutine(Vector3 spot, float duration)
        {
            building = true;
            buildTimer = duration;
            beamTarget = spot;
            var p = Player();
            if (p) p.PlayAction("BuildStart", Mathf.Min(0.9f, duration * 0.3f));   // chains into BuildLoop
            HJSounds.Play("Mon_Constructor_Transform_Construct", transform, 0.9f);
            buildLoop = HJSounds.Loop("Mon_Constructor_Cnstrct", transform, 0.8f);
            yield return new WaitForSeconds(duration);
            building = false;
            HJSounds.Stop(ref buildLoop);
            HJSounds.Play("Mon_Constructor_Construct_End", transform, 1f);
            if (p && !lasering) p.PlayAction("BuildEnd");
        }

        /// <summary>Called each time the weld laser fires (every 0.5 s); keeps the beam and loop going while refreshed.</summary>
        public void Laser(Vector3 hitPoint)
        {
            laserTimer = 0.75f;
            beamTarget = hitPoint;
            if (lasering) return;
            lasering = true;
            var p = Player();
            if (p) p.PlayAction("LaserStart", 0.35f);   // chains into LaserLoop
            var audio = HJRobotAudio.Of(gameObject);
            if (audio) audio.Beam("Mon_Constructor_Laser_Loop", "Mon_Constructor_Laser_Stop", 0.75f);
        }

        private void Update()
        {
            if (lasering)
            {
                var audio = HJRobotAudio.Of(gameObject);
                if (audio) audio.Beam("Mon_Constructor_Laser_Loop", "Mon_Constructor_Laser_Stop", 0.75f);
                if ((laserTimer -= Time.deltaTime) <= 0f)
                {
                    lasering = false;
                    var p = Player();
                    if (p) p.PlayAction(building ? "BuildLoop" : "LaserEnd");
                }
            }
            if (building) buildTimer -= Time.deltaTime;

            bool show = (lasering || building) && body && body.healthComponent && body.healthComponent.alive;
            if (!beam) return;
            beam.enabled = show;
            if (!show) return;
            var color = lasering ? LaserColor : BuildColor;
            float width = lasering ? 0.3f : 0.18f;
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 40f);
            beam.startColor = color; beam.endColor = color;
            beam.startWidth = width * flicker; beam.endWidth = width * 0.6f * flicker;
            beam.SetPosition(0, Eye().position);
            beam.SetPosition(1, beamTarget);
        }

        /// <summary>The nearest live Constructor to a point, for a robot it is building.</summary>
        public static HJConstructorFx Nearest(Vector3 point, float range)
        {
            HJConstructorFx best = null; float bestD = range * range;
            foreach (var cb in CharacterBody.readOnlyInstancesList)
            {
                if (!cb) continue;
                var r = cb.GetComponent<Components.HJRobot>();
                if (!r || r.type != RobotType.Constructor) continue;
                float d = (cb.corePosition - point).sqrMagnitude;
                if (d < bestD) { var fx = cb.GetComponent<HJConstructorFx>(); if (fx) { best = fx; bestD = d; } }
            }
            return best;
        }
    }
}
