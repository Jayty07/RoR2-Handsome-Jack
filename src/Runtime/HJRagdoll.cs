using System.Collections.Generic;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Loader ragdolls, built from Borderlands 2's physics asset for the loader skeleton (Char_BattleDroid.PhAT.Phat_LWTLoader):
    ///   * the same 11 bodies, the hips, the torso (which carries the arms and head) and each leg's thigh mount, thigh,
    ///     knee, shin and foot, with BL2's relative masses (MassScale 80 hips/torso, 75 thigh mounts, 60 the rest);
    ///   * the same joints and limits (RB_ConstraintSetup): the torso swings 45 degrees on the hips and twists freely; hips
    ///     to thigh mount 45/45/45; thigh, knee and shin swing 30 x 45 and twist 45; the foot only 10 x 45 with 5 of twist.
    /// The collision shapes are fitted to the robot's own mesh (Borderlands 2's shapes were authored for a larger version of
    /// the skeleton and don't fit these models), so every loader variant, Saturn included, gets shapes that match it.
    ///
    /// When it starts follows Borderlands 2's death definitions: loaders with a death animation (bDeathAnimRagdoll) play part
    /// of it and then go limp, carrying on with the motion they had; WAR and Super Badass Loaders (no death animation)
    /// and Saturn drop straight into the ragdoll; the EXP Loader's legs (all that's left of it) stagger through their
    /// animation and then collapse. Runs on every client. Corpses are limited and cleared by the game's corpse settings.
    /// </summary>
    public class HJRagdoll : MonoBehaviour
    {
        private struct Joint { public string child, parent; public float swing1, swing2, twist; public bool twistFree; }
        private static readonly Dictionary<string, float> Mass = new Dictionary<string, float>
        {
            { "Hips", 80f }, { "Torso", 80f },
            { "L_ThighLimb", 75f }, { "L_Thigh", 60f }, { "L_Knee", 60f }, { "L_Shin", 60f }, { "L_Toe", 60f },
            { "R_ThighLimb", 75f }, { "R_Thigh", 60f }, { "R_Knee", 60f }, { "R_Shin", 60f }, { "R_Toe", 60f },
        };
        private static readonly Joint[] Joints =
        {
            new Joint { child = "Torso", parent = "Hips", swing1 = 45f, swing2 = 45f, twistFree = true },
            new Joint { child = "L_ThighLimb", parent = "Hips", swing1 = 45f, swing2 = 45f, twist = 45f },
            new Joint { child = "L_Thigh", parent = "L_ThighLimb", swing1 = 30f, swing2 = 45f, twist = 45f },
            new Joint { child = "L_Knee", parent = "L_Thigh", swing1 = 30f, swing2 = 45f, twist = 45f },
            new Joint { child = "L_Shin", parent = "L_Knee", swing1 = 30f, swing2 = 45f, twist = 45f },
            new Joint { child = "L_Toe", parent = "L_Shin", swing1 = 10f, swing2 = 45f, twist = 5f },
            new Joint { child = "R_ThighLimb", parent = "Hips", swing1 = 45f, swing2 = 45f, twist = 45f },
            new Joint { child = "R_Thigh", parent = "R_ThighLimb", swing1 = 30f, swing2 = 45f, twist = 45f },
            new Joint { child = "R_Knee", parent = "R_Thigh", swing1 = 30f, swing2 = 45f, twist = 45f },
            new Joint { child = "R_Shin", parent = "R_Knee", swing1 = 30f, swing2 = 45f, twist = 45f },
            new Joint { child = "R_Toe", parent = "R_Shin", swing1 = 10f, swing2 = 45f, twist = 5f },
        };
        private static readonly HashSet<string> BoxBodies = new HashSet<string> { "Hips", "Torso", "L_Toe", "R_Toe" };

        /// <summary>A collision shape in a body bone's own space, fitted once per model.</summary>
        private class Shape { public Vector3 center, size; public bool box; public int axis; }
        private static readonly Dictionary<string, Dictionary<string, Shape>> fitted = new Dictionary<string, Dictionary<string, Shape>>();

        private static readonly HashSet<string> warned = new HashSet<string>();
        private HJAnimPlayer player;
        private readonly Dictionary<string, Transform> bodyBones = new Dictionary<string, Transform>();
        private readonly Dictionary<Transform, Vector3> lastPos = new Dictionary<Transform, Vector3>();
        private readonly Dictionary<Transform, Vector3> velocity = new Dictionary<Transform, Vector3>();
        private float startAt = -1f, age;
        private bool legsOnly, started;
        private Vector3 push;
        public bool Active => started;

        /// <summary>Every client, when a loader dies: go limp after <paramref name="delay"/> s of death animation.</summary>
        public static HJRagdoll Begin(HJAnimPlayer player, float delay, bool legsOnly, Vector3 push)
        {
            if (!player) return null;
            var r = player.GetComponent<HJRagdoll>() ?? player.gameObject.AddComponent<HJRagdoll>();
            r.player = player;
            r.legsOnly = legsOnly;
            r.push = push;
            r.startAt = Time.time + Mathf.Max(0f, delay);
            r.KeepAsCorpse();   // from the moment it dies, so nothing removes the model before it falls
            return r;
        }

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (Mass.ContainsKey(t.name) && !bodyBones.ContainsKey(t.name)) bodyBones[t.name] = t;
        }

        private void LateUpdate()
        {
            // Track how the body bones move during the death animation so the ragdoll carries on with that motion.
            float dt = Time.deltaTime;
            if (!started && dt > 0.0001f)
                foreach (var b in bodyBones.Values)
                {
                    if (!b) continue;
                    if (lastPos.TryGetValue(b, out var p)) velocity[b] = Vector3.Lerp(velocity.TryGetValue(b, out var v) ? v : Vector3.zero, (b.position - p) / dt, 0.5f);
                    lastPos[b] = b.position;
                }
            if (!started && startAt >= 0f && Time.time >= startAt) Go();
            if (started && (age += dt) > 6f) Settle();
        }

        private void Go()
        {
            started = true;
            // Nobody's looking: skip the physics and leave the body in its death pose (it's still kept as a corpse).
            bool seen = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) if (r.isVisible) { seen = true; break; }
            if (!seen)
            {
                // Robots with no death animation of their own (WAR, Super Badass, Saturn) fall with the shared one.
                if (player && player.CurrentAction == null) player.PlayAction(player.Has("Death") ? "Death" : "Death2", 0f, 0.08f, hold: true);
                KeepAsCorpse();
                enabled = false;
                return;
            }
            var shapes = Fit();
            if (shapes == null)
            {
                if (warned.Add(player ? player.modelKey : name))
                    HandsomeJackPlugin.Log.LogWarning($"{name}: no ragdoll (couldn't fit collision shapes to the mesh); it keeps its death pose.");
                return;
            }
            if (player) player.Ragdolled = true;   // stop animating the bones: physics has them now
            KeepAsCorpse();

            var bodies = new Dictionary<string, Rigidbody>();
            var colliders = new List<Collider>();
            int layer = LayerIndex.ragdoll.intVal;
            float scale = Mathf.Max(0.3f, transform.lossyScale.x);
            foreach (var kv in bodyBones)
            {
                if (legsOnly && kv.Key == "Torso") continue;
                if (!shapes.TryGetValue(kv.Key, out var s)) continue;
                var bone = kv.Value;
                if (bone.lossyScale.x < 0.01f * scale) continue;   // a leg that's been shot off
                bone.gameObject.layer = layer;
                Collider c;
                if (s.box)
                {
                    var box = bone.gameObject.AddComponent<BoxCollider>();
                    box.center = s.center; box.size = s.size;
                    c = box;
                }
                else
                {
                    var cap = bone.gameObject.AddComponent<CapsuleCollider>();
                    cap.center = s.center; cap.direction = s.axis;
                    float len = s.size[s.axis];
                    float r = 0f;
                    for (int a = 0; a < 3; a++) if (a != s.axis) r = Mathf.Max(r, s.size[a] * 0.5f);
                    cap.radius = r * 0.85f;
                    cap.height = Mathf.Max(len, cap.radius * 2f);
                    c = cap;
                }
                colliders.Add(c);
                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = Mass[kv.Key] / 10f * scale;
                rb.drag = 0.05f; rb.angularDrag = 0.6f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 8; rb.solverVelocityIterations = 2;
                var v = velocity.TryGetValue(bone, out var vel) ? vel : Vector3.zero;
                if (v.sqrMagnitude > 400f) v = v.normalized * 20f;
                rb.velocity = v + push;
                bodies[kv.Key] = rb;
            }
            // A robot's own pieces don't bump into each other; the joints hold them together.
            for (int i = 0; i < colliders.Count; i++)
                for (int k = i + 1; k < colliders.Count; k++) Physics.IgnoreCollision(colliders[i], colliders[k], true);

            foreach (var j in Joints)
            {
                if (!bodies.TryGetValue(j.child, out var child) || !bodies.TryGetValue(j.parent, out var parent)) continue;
                var cj = child.gameObject.AddComponent<CharacterJoint>();
                cj.connectedBody = parent;
                cj.anchor = Vector3.zero;
                cj.axis = Vector3.forward;       // the bone's length (Borderlands 2's bone X axis)
                cj.swingAxis = Vector3.up;
                float twist = j.twistFree ? 177f : j.twist;
                cj.lowTwistLimit = new SoftJointLimit { limit = -twist };
                cj.highTwistLimit = new SoftJointLimit { limit = twist };
                cj.swing1Limit = new SoftJointLimit { limit = j.swing1 };
                cj.swing2Limit = new SoftJointLimit { limit = j.swing2 };
                cj.enableProjection = true;      // keeps big robots from stretching apart at the joints
                cj.projectionDistance = 0.05f * scale;
                cj.enablePreprocessing = false;
            }
        }

        /// <summary>
        /// Hands the body over to the game's own corpse rules, so ragdolls follow the player's settings: the corpse limit
        /// (corpses_max) and how old ones are cleared (corpses_disposal: right away, or once out of sight). The model is
        /// kept when the robot's body is removed, and the game clears it like any other corpse.
        /// </summary>
        private void KeepAsCorpse()
        {
            var cm = GetComponent<CharacterModel>();
            var ml = cm && cm.body ? cm.body.GetComponent<ModelLocator>() : null;
            if (ml) ml.preserveModel = true;
            if (!GetComponent<Corpse>()) gameObject.AddComponent<Corpse>();
        }

        /// <summary>Once it's lain still a while, freeze it so corpses cost nothing: its bodies stop simulating.</summary>
        private void Settle()
        {
            var rbs = GetComponentsInChildren<Rigidbody>();
            foreach (var rb in rbs) if (rb.velocity.sqrMagnitude > 0.25f) { age = 4f; return; }   // still tumbling: check again in 2 s
            foreach (var rb in rbs) rb.isKinematic = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            enabled = false;
        }

        /// <summary>
        /// Fits a box (hips, torso, feet) or capsule (leg pieces) around the mesh each body carries: every vertex goes to
        /// the body bone it's skinned to most, or that bone's nearest body ancestor (the arms and head ride on the torso).
        /// Done in each body bone's own bind-pose space, once per model.
        /// </summary>
        private Dictionary<string, Shape> Fit()
        {
            string key = player ? player.modelKey : name;
            if (fitted.TryGetValue(key, out var cached)) return cached;
            var pts = new Dictionary<string, List<Vector3>>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (!mesh || smr.bones == null || smr.bones.Length == 0) continue;
                var bones = smr.bones;
                var binds = mesh.bindposes;
                var verts = mesh.vertices;
                var weights = mesh.boneWeights;
                if (weights == null || weights.Length != verts.Length) continue;
                // For each skin bone, which body it belongs to and that body's bind pose (if the body bone is skinned).
                var bodyOf = new string[bones.Length];
                var bodyIndex = new int[bones.Length];
                for (int b = 0; b < bones.Length; b++)
                {
                    bodyIndex[b] = -1;
                    for (var t = bones[b]; t && t != transform; t = t.parent)
                        if (Mass.ContainsKey(t.name)) { bodyOf[b] = t.name; break; }
                    if (bodyOf[b] != null) bodyIndex[b] = System.Array.FindIndex(bones, x => x && x.name == bodyOf[b]);
                }
                for (int v = 0; v < verts.Length; v++)
                {
                    int bi = weights[v].boneIndex0;
                    if (bi < 0 || bi >= bones.Length || bodyOf[bi] == null) continue;
                    var body = bodyOf[bi];
                    Vector3 local;
                    int idx = bodyIndex[bi];
                    if (idx >= 0 && idx < binds.Length) local = binds[idx].MultiplyPoint3x4(verts[v]);
                    else
                    {
                        // The body bone isn't in the skin: go through the bone's own bind pose and the rest pose.
                        var inBone = binds[bi].MultiplyPoint3x4(verts[v]);
                        local = bodyBones.TryGetValue(body, out var bt) && bt ? bt.InverseTransformPoint(bones[bi].TransformPoint(inBone)) : inBone;
                    }
                    if (!pts.TryGetValue(body, out var list)) pts[body] = list = new List<Vector3>();
                    list.Add(local);
                }
            }
            // Rigid attachments (shoulder guns, armour, pods) ride on whichever body they hang from.
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                string body = null; Transform bt = null;
                for (var t = mf.transform; t && t != transform; t = t.parent)
                    if (Mass.ContainsKey(t.name)) { body = t.name; bt = t; break; }
                if (body == null) continue;
                if (!pts.TryGetValue(body, out var list)) pts[body] = list = new List<Vector3>();
                var verts = mesh.vertices;
                int step = Mathf.Max(1, verts.Length / 2000);
                for (int v = 0; v < verts.Length; v += step) list.Add(bt.InverseTransformPoint(mf.transform.TransformPoint(verts[v])));
            }
            if (pts.Count == 0) { fitted[key] = null; return null; }

            var shapes = new Dictionary<string, Shape>();
            foreach (var kv in pts)
            {
                if (kv.Value.Count < 8) continue;
                Vector3 lo = Vector3.zero, hi = Vector3.zero;
                for (int a = 0; a < 3; a++)
                {
                    var vals = new List<float>(kv.Value.Count);
                    foreach (var p in kv.Value) vals.Add(p[a]);
                    vals.Sort();
                    lo[a] = vals[(int)(vals.Count * 0.02f)];          // trim stray vertices
                    hi[a] = vals[(int)(vals.Count * 0.98f) - 1];
                }
                var size = hi - lo;
                int axis = 0;
                for (int a = 1; a < 3; a++) if (size[a] > size[axis]) axis = a;
                bool box = BoxBodies.Contains(kv.Key);
                shapes[kv.Key] = new Shape { center = (lo + hi) * 0.5f, size = Vector3.Max(size * (box ? 0.92f : 1f), Vector3.one * 0.02f), box = box, axis = axis };
            }
            fitted[key] = shapes;
            return shapes;
        }
    }
}
