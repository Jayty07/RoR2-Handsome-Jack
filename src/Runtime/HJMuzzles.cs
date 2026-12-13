using System.Collections.Generic;
using System.Linq;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Firing points baked into the robot models: nodes named HJMuzzle_&lt;Kind&gt;_&lt;row&gt;_&lt;L|R&gt; sit at the ends of
    /// the gun barrels, rocket pods and tesla coils (placed from Borderlands 2's own geometry), riding the bone the
    /// piece is mounted on. Sorted by name, so barrels alternate left/right row by row.
    /// </summary>
    public class HJMuzzles : MonoBehaviour
    {
        private readonly Dictionary<string, Transform[]> cache = new Dictionary<string, Transform[]>();

        /// <summary>The body's muzzles of one kind ("Gun", "Pod", "Coil"), or an empty array if its model has none.</summary>
        public static Transform[] Get(GameObject bodyObject, string kind)
        {
            if (!bodyObject) return System.Array.Empty<Transform>();
            var ml = bodyObject.GetComponent<ModelLocator>();
            var model = ml ? ml.modelTransform : null;
            if (!model) return System.Array.Empty<Transform>();
            var m = model.GetComponent<HJMuzzles>();
            if (!m) m = model.gameObject.AddComponent<HJMuzzles>();
            if (!m.cache.TryGetValue(kind, out var list) || AnyGone(list))
            {
                string prefix = "HJMuzzle_" + kind + "_";
                list = model.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix))
                    .OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
                m.cache[kind] = list;
            }
            return list;
        }

        private static bool AnyGone(Transform[] list)
        {
            for (int i = 0; i < list.Length; i++) if (!list[i]) return true;
            return false;
        }

        /// <summary>The i-th muzzle of a kind (wrapping), or the fallback point if the model has none.</summary>
        public static Vector3 Point(GameObject bodyObject, string kind, int i, Vector3 fallback)
        {
            var list = Get(bodyObject, kind);
            return list.Length > 0 ? list[((i % list.Length) + list.Length) % list.Length].position : fallback;
        }

        /// <summary>Where the robot's eye is (the eye blast comes out of it), nudged out along the aim.</summary>
        public static Vector3 Eye(GameObject bodyObject, Vector3 aim, Vector3 fallback)
        {
            var ml = bodyObject ? bodyObject.GetComponent<ModelLocator>() : null;
            var cl = ml && ml.modelTransform ? ml.modelTransform.GetComponent<ChildLocator>() : null;
            var eye = cl ? cl.FindChild("Head") : null;
            if (!eye) return fallback;
            float size = Mathf.Max(1f, bodyObject.transform.localScale.x);
            return eye.position + aim.normalized * 0.35f * size;
        }
    }
}
