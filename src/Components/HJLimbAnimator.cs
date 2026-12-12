using System.Collections.Generic;
using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Shows a loader's lost limbs the way Borderlands 2 does (HitRegion_Arm_R / HitRegion_Leg_R and the Gore_Arm / Gore_Leg
    /// projectiles): the limb is blown off in a burst of sparks and flies away as a burning chunk (Part_Loader_Gib_Fire,
    /// 250 units/s, falls with physics, gone after 10 s), and the stump is left empty.
    ///   * Arm: the gun arm comes off at the shoulder joint (upper arm, forearm, hand and gun); the shoulder armour stays.
    ///   * Leg: the right leg comes off at the hip mount and the loader drops onto its torso, dragging itself along on the
    ///     leg it has left (BL2's Torso_L_Leg crawl).
    /// Surveyors rebuilding a limb bring it back (and a downed loader gets back up). Mirrors the Arm Lost / Leg Lost buffs,
    /// which are networked, so every client sees it; the flying chunks are local, as in Borderlands 2.
    /// </summary>
    public class HJLimbAnimator : MonoBehaviour
    {
        private const string ArmBone = "R_Upperarm", LegBone = "R_Thigh";
        private CharacterBody body;
        private Transform model;
        private bool armOff, legOff, first = true;
        private float timer;

        private void Start() => body = GetComponent<CharacterBody>();

        private Transform Bone(string n)
        {
            if (!model)
            {
                var ml = GetComponent<ModelLocator>();
                model = ml ? ml.modelTransform : null;
            }
            if (!model) return null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        private void Update()
        {
            if ((timer -= Time.deltaTime) > 0f || !body) return;
            timer = 0.1f;
            if (!body.healthComponent || !body.healthComponent.alive) return;
            bool arm = body.HasBuff(JackBuffs.ArmLost), leg = body.HasBuff(JackBuffs.LegLost);
            // Joining a game where a robot is already damaged: just hide the limbs, no explosion.
            bool quiet = first;
            first = false;
            if (arm != armOff) { armOff = arm; Set(ArmBone, arm, quiet); }
            if (leg != legOff)
            {
                legOff = leg;
                Set(LegBone, leg, quiet);
                var player = HJAnimPlayer.Find(gameObject);
                if (player && player.Ready)
                {
                    if (leg) player.StopAction(0.25f);            // drops onto its torso
                    else if (player.Has("Crawl")) player.PlayAction("Crawl", 0f, 0.15f);   // Getup_Crawl: back on its feet
                }
            }
        }

        private void Set(string boneName, bool off, bool quiet)
        {
            var bone = Bone(boneName);
            if (!bone) return;
            if (off)
            {
                if (bone.localScale.x < 0.01f) return;   // a model with no arm there (Super Badass Loader, Saturn)
                if (!quiet) BlowOff(bone);
                bone.localScale = Vector3.one * 0.0001f;
            }
            else
            {
                if (bone.localScale.x < 0.01f && bone.localScale.x > 0.0005f) return;   // armless by design: stays hidden
                bone.localScale = Vector3.one;
                if (!quiet) HJSounds.Play("Mon_Loader_Damage_Spark", bone.position, 0.8f);   // rebuilt
            }
        }

        /// <summary>The burst at the joint and the limb flying off as a burning chunk.</summary>
        private void BlowOff(Transform limb)
        {
            float size = Mathf.Max(0.5f, limb.lossyScale.x);
            var pop = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFXQuick");
            if (pop) EffectManager.SpawnEffect(pop, new EffectData { origin = limb.position, scale = 1.2f * size }, false);
            var spark = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
            if (spark) for (int i = 0; i < 4; i++) EffectManager.SpawnEffect(spark, new EffectData { origin = limb.position + Random.insideUnitSphere * 0.2f * size, scale = size, rotation = Random.rotation }, false);
            HJSounds.Play("Mon_Loader_Damage_Critical", limb.position, 1f);
            HJSounds.Play("Mon_Loader_Explosion", limb.position, 0.45f);
            var chunk = BuildChunk(limb);
            if (!chunk) return;
            var away = limb.position - (body ? body.corePosition : transform.position); away.y = 0f;
            var rb = chunk.GetComponent<Rigidbody>();
            rb.velocity = (away.sqrMagnitude > 0.001f ? away.normalized : Random.onUnitSphere) * 2.5f + Vector3.up * 3.5f;   // 250 units/s
            rb.angularVelocity = Random.insideUnitSphere * 6f;
        }

        /// <summary>
        /// Cuts the limb's geometry out of the robot's skin as it stands right now (every vertex skinned to the limb's
        /// bones, posed by those bones) and turns it into a loose physics chunk.
        /// </summary>
        private GameObject BuildChunk(Transform limb)
        {
            if (!model) return null;
            var limbBones = new HashSet<Transform>(limb.GetComponentsInChildren<Transform>(true));
            var root = new GameObject("HJLimbChunk");
            root.transform.SetPositionAndRotation(limb.position, limb.rotation);
            var worldToChunk = root.transform.worldToLocalMatrix;
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = smr.sharedMesh;
                if (!mesh || smr.bones == null) continue;
                var bones = smr.bones; var binds = mesh.bindposes; var weights = mesh.boneWeights;
                var verts = mesh.vertices; var normals = mesh.normals; var uvs = mesh.uv; var tris = mesh.triangles;
                if (weights.Length != verts.Length || binds.Length != bones.Length) continue;
                var remap = new Dictionary<int, int>();
                var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<int>();
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    bool inLimb = true;
                    for (int c = 0; c < 3 && inLimb; c++)
                    {
                        int bi = weights[tris[t + c]].boneIndex0;
                        inLimb = bi >= 0 && bi < bones.Length && bones[bi] && limbBones.Contains(bones[bi]);
                    }
                    if (!inLimb) continue;
                    for (int c = 0; c < 3; c++)
                    {
                        int src = tris[t + c];
                        if (!remap.TryGetValue(src, out int dst))
                        {
                            dst = nv.Count; remap[src] = dst;
                            int bi = weights[src].boneIndex0;
                            var m = worldToChunk * bones[bi].localToWorldMatrix * binds[bi];
                            var p = m.MultiplyPoint3x4(verts[src]);
                            nv.Add(p);
                            nn.Add(normals.Length == verts.Length ? m.MultiplyVector(normals[src]).normalized : Vector3.up);
                            nu.Add(uvs.Length == verts.Length ? uvs[src] : Vector2.zero);
                            if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                        }
                        nt.Add(dst);
                    }
                }
                if (nt.Count == 0) continue;
                var piece = new Mesh { name = "LimbChunk" };
                piece.SetVertices(nv); piece.SetNormals(nn); piece.SetUVs(0, nu); piece.SetTriangles(nt, 0);
                piece.RecalculateBounds();
                var go = new GameObject("Piece");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = piece;
                go.AddComponent<MeshRenderer>().sharedMaterial = smr.sharedMaterial;
                go.AddComponent<HJDestroyMesh>().mesh = piece;
            }
            if (!any) { Destroy(root); return null; }
            root.layer = LayerIndex.debris.intVal;
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center; box.size = Vector3.Max(bounds.size * 0.9f, Vector3.one * 0.05f);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 20f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Fire(root.transform, bounds.center, Mathf.Clamp(bounds.extents.magnitude, 0.2f, 2f));
            Destroy(root, 10f);   // MaxLifespan 10
            return root;
        }

        /// <summary>Part_Loader_Gib_Fire: the chunk burns as it flies (BL2's fire texture).</summary>
        private static void Fire(Transform at, Vector3 center, float size)
        {
            var go = new GameObject("GibFire");
            go.transform.SetParent(at, false);
            go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f * size, 0.9f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.3f, 0.05f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.3f;
            main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = 22f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.3f * size;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 0.6f), new GradientColorKey(new Color(0.25f, 0.06f, 0.02f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) }
            };
            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = HJMoonshotFx.Mat("Moonshot_Fire");
            if (m) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
    }

    /// <summary>Frees a mesh made at runtime when its object goes.</summary>
    public class HJDestroyMesh : MonoBehaviour
    {
        public Mesh mesh;
        private void OnDestroy() { if (mesh) Destroy(mesh); }
    }
}
