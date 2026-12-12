using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HandsomeJack.Modules;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>Everything loaded from one .glb: a template model plus its animation clips.</summary>
    public class ModelLib
    {
        public string name;
        public GameObject template;
        public readonly Dictionary<string, HJClip> clips = new Dictionary<string, HJClip>();
        public readonly HashSet<string> upperBones = new HashSet<string>();
        public string footstepEvent;
    }

    /// <summary>
    /// Builds Jack's and the robots' models at load time straight from the .glb files in the plugin's "models" folder,
    /// so no Unity asset bundle is needed. Meshes, skins, textures and clips are converted from glTF (right-handed)
    /// to Unity (left-handed) by mirroring X.
    /// </summary>
    public static class RuntimeModels
    {
        public const string Folder = "models";
        private static readonly Dictionary<string, ModelLib> libs = new Dictionary<string, ModelLib>();
        private static GameObject holder;
        private static Dictionary<string, object> cueTable;

        public static void Init(string pluginDllPath)
        {
            PluginFiles.Init(pluginDllPath);
            var files = new List<string>(PluginFiles.WithExtension(".glb"));
            if (files.Count == 0)
            {
                HandsomeJackPlugin.Log.LogInfo("No .glb model files in the plugin folder. Using placeholder models.");
                return;
            }
            var cues = PluginFiles.Find("hj_cues.json");
            if (cues != null) cueTable = MiniJson.Parse(File.ReadAllText(cues)) as Dictionary<string, object>;

            holder = new GameObject("HJRuntimeModels");
            holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);

            foreach (var file in files)
            {
                var name = Path.GetFileNameWithoutExtension(file);
                try
                {
                    var lib = Build(name, Glb.Load(file));
                    libs[name] = lib;
                    HandsomeJackPlugin.Log.LogInfo($"Loaded model '{name}' ({lib.clips.Count} animations).");
                }
                catch (Exception e)
                {
                    HandsomeJackPlugin.Log.LogError($"Couldn't load model '{name}': {e}");
                }
            }
        }

        public static bool Has(string name) => libs.ContainsKey(name);
        public static ModelLib Get(string name) => name != null && libs.TryGetValue(name, out var l) ? l : null;

        /// <summary>A fresh, active copy of a model under the given parent (null if that model isn't loaded).</summary>
        public static GameObject Instantiate(string name, Transform parent)
        {
            var lib = Get(name);
            if (lib == null) return null;
            var go = UnityEngine.Object.Instantiate(lib.template, parent, false);
            go.name = name;
            go.SetActive(true);
            return go;
        }

        // ---------------- conversion helpers ----------------
        private static Vector3 P(float[] a, int i) => new Vector3(-a[i], a[i + 1], a[i + 2]);
        private static Quaternion Q(float[] a, int i) => new Quaternion(a[i], -a[i + 1], -a[i + 2], a[i + 3]);

        private static Matrix4x4 M(float[] a, int i)
        {
            var m = new Matrix4x4();
            for (int c = 0; c < 4; c++)
                for (int r = 0; r < 4; r++)
                    m[r, c] = a[i + c * 4 + r];
            // C * m * C with C = diag(-1, 1, 1, 1)
            for (int k = 0; k < 4; k++) { m[0, k] = -m[0, k]; m[k, 0] = -m[k, 0]; }
            return m;
        }

        private static float[] Nums(object node, string key)
        {
            var l = MiniJson.Arr(node, key);
            return l?.Select(o => (float)(double)o).ToArray();
        }

        // ---------------- build ----------------
        private static ModelLib Build(string name, Glb glb)
        {
            var lib = new ModelLib { name = name };
            var nodes = glb.List("nodes");
            var gos = new GameObject[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                var go = new GameObject(MiniJson.Str(n, "name") ?? ("node" + i));
                var t = Nums(n, "translation"); var r = Nums(n, "rotation"); var s = Nums(n, "scale");
                if (t != null) go.transform.localPosition = P(t, 0);
                if (r != null) go.transform.localRotation = Q(r, 0);
                if (s != null) go.transform.localScale = new Vector3(s[0], s[1], s[2]);
                gos[i] = go;
            }
            var hasParent = new bool[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var kids = MiniJson.Arr(nodes[i], "children");
                if (kids == null) continue;
                foreach (var k in kids)
                {
                    int c = (int)(double)k;
                    gos[c].transform.SetParent(gos[i].transform, false);
                    hasParent[c] = true;
                }
            }

            var roots = Enumerable.Range(0, nodes.Count).Where(i => !hasParent[i]).ToList();
            GameObject root;
            if (roots.Count == 1) root = gos[roots[0]];
            else
            {
                root = new GameObject(name);
                foreach (var i in roots) gos[i].transform.SetParent(root.transform, false);
            }
            root.name = name;
            root.transform.SetParent(holder.transform, false);

            var textures = new Dictionary<int, Texture2D>();
            var materials = glb.List("materials").Select((m, i) => MakeMaterial(glb, m, textures, name + "_" + i)).ToList();

            for (int i = 0; i < nodes.Count; i++)
            {
                int mesh = MiniJson.Int(nodes[i], "mesh");
                if (mesh < 0) continue;
                BuildMesh(glb, mesh, MiniJson.Int(nodes[i], "skin"), gos, gos[i], root.transform, materials);
            }

            // An optimisation only: if it ever fails, keep the model with its pieces as they were.
            try { MergeAttachments(root.transform); }
            catch (Exception e) { HandsomeJackPlugin.Log.LogWarning($"{name}: couldn't merge attachments, keeping them separate ({e.Message})."); }

            // Clips
            foreach (var a in glb.List("animations"))
            {
                var clip = BuildClip(glb, a, nodes);
                if (clip != null) lib.clips[clip.name] = clip;
            }

            // Upper-body mask: Jack's file lists it; for the robots it's everything above the hips' torso bone.
            var upper = MiniJson.Arr(MiniJson.Obj(glb.Json, "extras"), "upperMaskBones");
            if (upper != null) foreach (var u in upper) lib.upperBones.Add((string)u);
            else
            {
                var torso = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Torso");
                if (torso) foreach (var x in torso.GetComponentsInChildren<Transform>(true)) lib.upperBones.Add(x.name);
            }

            // Borderlands 2 robots aim with Aimoffset poses (down / centre / up, left / centre / right): turn them into
            // three-frame additive aim clips, the same shape as Jack's AimPitch / AimYaw.
            MakeAim(lib, "AimPitch", "AimCD", "AimCC", "AimCU");
            MakeAim(lib, "AimYaw", "AimLC", "AimCC", "AimRC");
            AttachCues(lib);
            var player = root.AddComponent<HJAnimPlayer>();
            player.modelKey = name;
            lib.template = root;
            return lib;
        }

        private static void MakeAim(ModelLib lib, string name, string a, string mid, string b)
        {
            if (lib.clips.ContainsKey(name)) return;
            if (!lib.clips.TryGetValue(a, out var ca) || !lib.clips.TryGetValue(mid, out var cm) || !lib.clips.TryGetValue(b, out var cb)) return;
            var src = new[] { ca, cm, cb };
            var clip = new HJClip { name = name, additive = true, upperMask = true, layer = name, frames = 3, fps = 2f, length = 1f };
            clip.bones = cm.bones;
            clip.rot = new Quaternion[cm.bones.Length][];
            clip.pos = new Vector3[cm.bones.Length][];
            for (int t = 0; t < cm.bones.Length; t++)
            {
                if (cm.rot[t] == null) continue;
                var r = new Quaternion[3];
                for (int k = 0; k < 3; k++)
                {
                    int ti = System.Array.IndexOf(src[k].bones, cm.bones[t]);
                    r[k] = ti >= 0 && src[k].rot[ti] != null ? src[k].rot[ti][0] : cm.rot[t][0];
                }
                clip.rot[t] = r;
            }
            lib.clips[name] = clip;
        }

        private static void AttachCues(ModelLib lib)
        {
            if (cueTable == null) return;
            if (!(MiniJson.Obj(cueTable, lib.name) is Dictionary<string, object> entry)) return;
            lib.footstepEvent = MiniJson.Str(entry, "footstep");
            var clips = MiniJson.Obj(entry, "clips");
            if (clips == null) return;
            foreach (var kv in clips)
            {
                if (!lib.clips.TryGetValue(kv.Key, out var clip) || !(kv.Value is List<object> list)) continue;
                foreach (var c in list)
                    if (c is List<object> pair && pair.Count == 2)
                        clip.cues.Add(new HJCue { time = (float)(double)pair[0], ev = (string)pair[1] });
                clip.cues.Sort((x, y) => x.time.CompareTo(y.time));
            }
        }

        private static Texture2D Tex(Glb glb, int textureIndex, bool linear, Dictionary<int, Texture2D> cache)
        {
            var texs = glb.List("textures");
            if (textureIndex < 0 || textureIndex >= texs.Count) return null;
            int img = MiniJson.Int(texs[textureIndex], "source");
            int key = img * 2 + (linear ? 1 : 0);
            if (cache.TryGetValue(key, out var t)) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = MiniJson.Str(glb.List("images")[img], "name") ?? "tex" + img };
            if (!ImageConversion.LoadImage(t, glb.ImageBytes(img), true)) HandsomeJackPlugin.Log.LogWarning("Couldn't decode texture " + t.name);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            cache[key] = t;
            return t;
        }

        private static Material MakeMaterial(Glb glb, object m, Dictionary<int, Texture2D> cache, string fallbackName)
        {
            var shader = JackAssets.HGStandard ? JackAssets.HGStandard : Shader.Find("Standard");
            var mat = new Material(shader) { name = MiniJson.Str(m, "name") ?? fallbackName };
            var pbr = MiniJson.Obj(m, "pbrMetallicRoughness");
            var albedo = Tex(glb, MiniJson.Int(MiniJson.Obj(pbr, "baseColorTexture"), "index"), false, cache);
            var normal = Tex(glb, MiniJson.Int(MiniJson.Obj(m, "normalTexture"), "index"), true, cache);
            mat.SetColor("_Color", Color.white);
            if (albedo) mat.SetTexture("_MainTex", albedo);
            if (normal)
            {
                if (mat.HasProperty("_NormalTex")) { mat.SetTexture("_NormalTex", normal); mat.SetFloat("_NormalStrength", 1f); }
                else if (mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_SpecularStrength")) mat.SetFloat("_SpecularStrength", 0.3f);
            if (mat.HasProperty("_SpecularExponent")) mat.SetFloat("_SpecularExponent", 6f);
            return mat;
        }

        private static void BuildMesh(Glb glb, int meshIndex, int skinIndex, GameObject[] gos, GameObject host, Transform root, List<Material> materials)
        {
            var meshJson = glb.List("meshes")[meshIndex];
            var prims = MiniJson.Arr(meshJson, "primitives");
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var subs = new List<int[]>(); var mats = new List<Material>();
            bool skinned = skinIndex >= 0;
            var cache = new Dictionary<int, int>(); // POSITION accessor -> vertex base, so primitives that share attributes share vertices

            foreach (var prim in prims)
            {
                var attrs = MiniJson.Obj(prim, "attributes");
                int posAcc = MiniJson.Int(attrs, "POSITION");
                if (!cache.TryGetValue(posAcc, out int baseV))
                {
                    baseV = verts.Count; cache[posAcc] = baseV;
                    var p = glb.Floats(posAcc);
                    int n = p.Length / 3;
                    for (int i = 0; i < n; i++) verts.Add(P(p, i * 3));
                    int na = MiniJson.Int(attrs, "NORMAL");
                    if (na >= 0) { var a = glb.Floats(na); for (int i = 0; i < n; i++) norms.Add(P(a, i * 3)); }
                    int ta = MiniJson.Int(attrs, "TEXCOORD_0");
                    if (ta >= 0) { var a = glb.Floats(ta); for (int i = 0; i < n; i++) uvs.Add(new Vector2(a[i * 2], 1f - a[i * 2 + 1])); }
                    if (skinned)
                    {
                        var j = glb.Ints(MiniJson.Int(attrs, "JOINTS_0"));
                        var w = glb.Floats(MiniJson.Int(attrs, "WEIGHTS_0"));
                        for (int i = 0; i < n; i++)
                        {
                            float s = w[i * 4] + w[i * 4 + 1] + w[i * 4 + 2] + w[i * 4 + 3];
                            if (s <= 0f) s = 1f;
                            weights.Add(new BoneWeight
                            {
                                boneIndex0 = j[i * 4], weight0 = w[i * 4] / s,
                                boneIndex1 = j[i * 4 + 1], weight1 = w[i * 4 + 1] / s,
                                boneIndex2 = j[i * 4 + 2], weight2 = w[i * 4 + 2] / s,
                                boneIndex3 = j[i * 4 + 3], weight3 = w[i * 4 + 3] / s
                            });
                        }
                    }
                }
                int ia = MiniJson.Int(prim, "indices");
                int[] idx = ia >= 0 ? glb.Ints(ia) : Enumerable.Range(0, glb.Floats(posAcc).Length / 3).ToArray();
                // Mirroring X flips handedness, so reverse the winding.
                for (int i = 0; i + 2 < idx.Length; i += 3)
                {
                    int a0 = idx[i] + baseV, a1 = idx[i + 1] + baseV, a2 = idx[i + 2] + baseV;
                    idx[i] = a0; idx[i + 1] = a2; idx[i + 2] = a1;
                }
                subs.Add(idx);
                int mi = MiniJson.Int(prim, "material");
                mats.Add(mi >= 0 && mi < materials.Count ? materials[mi] : materials.FirstOrDefault());
            }

            // One renderer per material. Risk of Rain 2's CharacterModel re-applies a single material to each renderer
            // every frame, so a second material slot on the same renderer (Jack's mask) would never draw.
            Transform[] joints = null; Matrix4x4[] binds = null; BoneWeight[] boneWeights = null;
            if (skinned)
            {
                var skin = glb.List("skins")[skinIndex];
                joints = MiniJson.Arr(skin, "joints").Select(o => gos[(int)(double)o].transform).ToArray();
                var ibm = glb.Floats(MiniJson.Int(skin, "inverseBindMatrices"));
                binds = new Matrix4x4[joints.Length];
                for (int i = 0; i < joints.Length; i++) binds[i] = M(ibm, i * 16);
                boneWeights = weights.ToArray();
            }
            string baseName = MiniJson.Str(meshJson, "name") ?? host.name;
            for (int k = 0; k < subs.Count; k++)
            {
                // Each renderer gets only the vertices its own triangles use. (Sharing the whole vertex list made every
                // renderer skin every vertex, so a robot with five materials did five times the skinning work.)
                var remap = new Dictionary<int, int>();
                var tri = subs[k];
                var subTris = new int[tri.Length];
                var sv = new List<Vector3>(); var sn = new List<Vector3>(); var su = new List<Vector2>(); var sw = new List<BoneWeight>();
                bool hasN = norms.Count == verts.Count, hasU = uvs.Count == verts.Count, hasW = skinned && boneWeights != null && boneWeights.Length == verts.Count;
                for (int t = 0; t < tri.Length; t++)
                {
                    int src = tri[t];
                    if (!remap.TryGetValue(src, out int dst))
                    {
                        dst = sv.Count; remap[src] = dst;
                        sv.Add(verts[src]);
                        if (hasN) sn.Add(norms[src]);
                        if (hasU) su.Add(uvs[src]);
                        if (hasW) sw.Add(boneWeights[src]);
                    }
                    subTris[t] = dst;
                }
                var mesh = new Mesh { name = subs.Count > 1 ? baseName + "_" + k : baseName };
                if (sv.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(sv);
                if (hasN) mesh.SetNormals(sn);
                if (hasU) mesh.SetUVs(0, su);
                mesh.subMeshCount = 1;
                mesh.SetTriangles(subTris, 0, false);
                if (!hasN) mesh.RecalculateNormals();
                if (hasU) mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var subWeights = hasW ? sw.ToArray() : boneWeights;

                var target = host;
                if (k > 0)
                {
                    target = new GameObject(host.name + "_" + (mats[k] ? mats[k].name : k.ToString()));
                    target.transform.SetParent(host.transform, false);
                }
                if (!skinned)
                {
                    target.AddComponent<MeshFilter>().sharedMesh = mesh;
                    target.AddComponent<MeshRenderer>().sharedMaterial = mats[k];
                    continue;
                }
                mesh.boneWeights = subWeights;
                mesh.bindposes = binds;
                var smr = target.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh;
                smr.bones = joints;
                smr.rootBone = root;
                smr.sharedMaterial = mats[k];
                smr.updateWhenOffscreen = false;
                var b = mesh.bounds;
                b.Expand(b.size.magnitude * 0.6f);
                smr.localBounds = b;
                // The robots are rigid machines: most of their vertices follow one bone. Skin with only as many bones as
                // the mesh really uses.
                int most = 1;
                if (subWeights != null)
                    foreach (var w in subWeights)
                    {
                        int n = (w.weight1 > 0.01f ? 1 : 0) + (w.weight2 > 0.01f ? 1 : 0) + (w.weight3 > 0.01f ? 1 : 0) + 1;
                        if (n > most) { most = n; if (most >= 4) break; }
                    }
                smr.quality = most <= 1 ? SkinQuality.Bone1 : most == 2 ? SkinQuality.Bone2 : SkinQuality.Bone4;
                smr.skinnedMotionVectors = false;
            }
        }

        /// <summary>
        /// The Borderlands 2 robots wear their armour, guns and pods as dozens of separate rigid pieces, each its own
        /// renderer hanging off a bone (a Super Badass Loader is 15 renderers). Every renderer costs a draw call and Risk of
        /// Rain 2's CharacterModel re-applies its material every frame, so with a big army that adds up. At load, the rigid
        /// pieces are baked into the robot's skin instead: one extra skinned renderer per material, each vertex locked
        /// fully to the bone its piece hung from, so they move exactly as before. The BUL riot shield stays separate
        /// (it breaks off on its own).
        /// </summary>
        private static void MergeAttachments(Transform root)
        {
            var body = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.sharedMesh && r.bones != null && r.bones.Length > 0);
            if (!body) return;
            var bones = body.bones;
            var binds = body.sharedMesh.bindposes;
            if (binds == null || binds.Length != bones.Length) return;
            var boneIndex = new Dictionary<Transform, int>();
            for (int i = 0; i < bones.Length; i++) if (bones[i] && !boneIndex.ContainsKey(bones[i])) boneIndex[bones[i]] = i;

            var pieces = root.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith("att_") && !r.name.StartsWith("att_HyperionBot_Shield") && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh)
                .ToList();
            foreach (var group in pieces.GroupBy(r => r.sharedMaterial))
            {
                var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>();
                var weights = new List<BoneWeight>(); var tris = new List<int>();
                var merged = new List<MeshRenderer>();
                foreach (var piece in group)
                {
                    int bi = -1;
                    for (var t = piece.transform.parent; t && t != root.parent; t = t.parent)
                        if (boneIndex.TryGetValue(t, out bi)) break;
                    if (bi < 0) continue;
                    var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
                    // piece space -> bone space (the model is in its rest pose while it's built) -> skin bind space
                    var toBind = binds[bi].inverse * (bones[bi].worldToLocalMatrix * piece.transform.localToWorldMatrix);
                    int baseV = verts.Count;
                    var pv = mesh.vertices; var pn = mesh.normals; var pu = mesh.uv;
                    for (int v = 0; v < pv.Length; v++)
                    {
                        verts.Add(toBind.MultiplyPoint3x4(pv[v]));
                        norms.Add(pn.Length == pv.Length ? toBind.MultiplyVector(pn[v]).normalized : Vector3.up);
                        uvs.Add(pu.Length == pv.Length ? pu[v] : Vector2.zero);
                        weights.Add(new BoneWeight { boneIndex0 = bi, weight0 = 1f });
                    }
                    // Same world positions as before; keep the faces pointing the same way if the piece was mirrored.
                    bool flip = piece.transform.localToWorldMatrix.determinant * body.transform.localToWorldMatrix.determinant < 0f;
                    var pt = mesh.triangles;
                    for (int t = 0; t + 2 < pt.Length; t += 3)
                    {
                        tris.Add(pt[t] + baseV);
                        tris.Add((flip ? pt[t + 2] : pt[t + 1]) + baseV);
                        tris.Add((flip ? pt[t + 1] : pt[t + 2]) + baseV);
                    }
                    merged.Add(piece);
                }
                if (merged.Count == 0) continue;
                var combined = new Mesh { name = root.name + "_Attachments_" + (group.Key ? group.Key.name : "x") };
                if (verts.Count > 65000) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                combined.SetVertices(verts); combined.SetNormals(norms); combined.SetUVs(0, uvs);
                combined.SetTriangles(tris, 0, false);
                combined.RecalculateTangents();
                combined.RecalculateBounds();
                combined.boneWeights = weights.ToArray();
                combined.bindposes = binds;
                var go = new GameObject(combined.name);
                go.transform.SetParent(body.transform.parent, false);
                go.transform.localPosition = body.transform.localPosition;
                go.transform.localRotation = body.transform.localRotation;
                go.transform.localScale = body.transform.localScale;
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = combined;
                smr.bones = bones;
                smr.rootBone = body.rootBone;
                smr.sharedMaterial = group.Key;
                smr.updateWhenOffscreen = false;
                smr.localBounds = body.localBounds;   // the body's (generous) bounds already cover its armour
                smr.quality = SkinQuality.Bone1;
                smr.skinnedMotionVectors = false;
                foreach (var piece in merged)
                {
                    var holder = piece.gameObject;
                    var filter = holder.GetComponent<MeshFilter>();
                    UnityEngine.Object.DestroyImmediate(piece);            // the renderer first (it needs the filter)
                    if (filter) UnityEngine.Object.DestroyImmediate(filter);
                }
            }
        }

        private static HJClip BuildClip(Glb glb, object anim, List<object> nodes)
        {
            var samplers = MiniJson.Arr(anim, "samplers");
            var channels = MiniJson.Arr(anim, "channels");
            if (samplers == null || channels == null) return null;
            var extras = MiniJson.Obj(anim, "extras");
            string clipName = MiniJson.Str(anim, "name") ?? "clip";
            var clip = new HJClip
            {
                name = clipName,
                // Jack's clips say whether they loop; the Borderlands 2 robot clips don't, so go by what they are.
                loop = extras != null ? MiniJson.Bool(extras, "loop") : LoopingByName(clipName),
                additive = MiniJson.Bool(extras, "additive"),
                upperMask = MiniJson.Str(extras, "mask") == "upper",
                layer = MiniJson.Str(extras, "layer") ?? "Body"
            };
            float maxT = 0f;
            var inputs = new Dictionary<int, float[]>();
            foreach (var s in samplers)
            {
                int ia = MiniJson.Int(s, "input");
                if (!inputs.ContainsKey(ia)) { var t = glb.Floats(ia); inputs[ia] = t; if (t.Length > 0) maxT = Mathf.Max(maxT, t[t.Length - 1]); }
            }
            clip.length = MiniJson.Float(extras, "length", maxT);
            if (clip.length <= 0f) clip.length = 1f / clip.fps;
            clip.frames = Mathf.Max(1, Mathf.RoundToInt(maxT * clip.fps) + 1);

            var names = new List<string>(); var rots = new List<Quaternion[]>(); var poss = new List<Vector3[]>();
            int Track(string bone)
            {
                int k = names.IndexOf(bone);
                if (k >= 0) return k;
                names.Add(bone); rots.Add(null); poss.Add(null);
                return names.Count - 1;
            }

            foreach (var ch in channels)
            {
                var target = MiniJson.Obj(ch, "target");
                string path = MiniJson.Str(target, "path");
                int node = MiniJson.Int(target, "node");
                if (node < 0 || (path != "rotation" && path != "translation")) continue;
                var s = samplers[MiniJson.Int(ch, "sampler")];
                var times = inputs[MiniJson.Int(s, "input")];
                var vals = glb.Floats(MiniJson.Int(s, "output"));
                int track = Track(MiniJson.Str(nodes[node], "name") ?? ("node" + node));
                if (path == "rotation")
                {
                    var outq = new Quaternion[clip.frames];
                    for (int f = 0; f < clip.frames; f++)
                    {
                        Locate(times, f / clip.fps, out int a, out int b, out float w);
                        outq[f] = Quaternion.Slerp(Q(vals, a * 4), Q(vals, b * 4), w);
                    }
                    rots[track] = outq;
                }
                else
                {
                    var outp = new Vector3[clip.frames];
                    for (int f = 0; f < clip.frames; f++)
                    {
                        Locate(times, f / clip.fps, out int a, out int b, out float w);
                        outp[f] = Vector3.Lerp(P(vals, a * 3), P(vals, b * 3), w);
                    }
                    poss[track] = outp;
                }
            }
            clip.bones = names.ToArray(); clip.rot = rots.ToArray(); clip.pos = poss.ToArray();
            return clip;
        }

        private static readonly HashSet<string> LoopNames = new HashSet<string>
        {
            "Idle", "Walk", "Run", "Sprint", "Move", "CombatIdle", "CombatMove", "InjuredIdle", "InjuredMove", "SiegeIdle", "AimCC",
            "CrawlIdle", "CrawlF", "CrawlB", "CrawlL", "CrawlR"
        };

        private static bool LoopingByName(string n) => LoopNames.Contains(n) || n.EndsWith("Loop");

        private static void Locate(float[] times, float t, out int a, out int b, out float w)
        {
            if (times.Length == 0) { a = b = 0; w = 0; return; }
            if (t <= times[0]) { a = b = 0; w = 0; return; }
            int n = times.Length;
            if (t >= times[n - 1]) { a = b = n - 1; w = 0; return; }
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (times[mid] <= t) lo = mid; else hi = mid; }
            a = lo; b = hi;
            float span = times[hi] - times[lo];
            w = span > 1e-6f ? (t - times[lo]) / span : 0f;
        }
    }
}
