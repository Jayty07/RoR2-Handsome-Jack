using HandsomeJack.Modules;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Army
{
    /// <summary>Vanilla effects used as placeholders until custom VFX exist. Every lookup is null-safe.</summary>
    internal static class HJEffects
    {
        private static GameObject moonshotWarning, moonshotImpact, explosion;
        private static bool loaded;

        public static GameObject MoonshotWarning { get { LoadAll(); return moonshotWarning; } }
        public static GameObject MoonshotImpact { get { LoadAll(); return moonshotImpact; } }
        public static GameObject Explosion { get { LoadAll(); return explosion; } }

        private static void LoadAll()
        {
            if (loaded) return;
            loaded = true;
            moonshotWarning = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/MeteorStrikePredictionEffect");
            moonshotImpact = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/ImpactEffects/MeteorStrikeImpact");
            explosion = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFX");
        }

        private static readonly System.Collections.Generic.Dictionary<string, GameObject> loadedPrefabs = new System.Collections.Generic.Dictionary<string, GameObject>();

        /// <summary>A game prefab by its legacy path, loaded once and kept (each load otherwise goes back to Addressables).</summary>
        public static GameObject Cached(string path)
        {
            if (loadedPrefabs.TryGetValue(path, out var go)) return go;
            go = LegacyResourcesAPI.Load<GameObject>(path);
            loadedPrefabs[path] = go;
            return go;
        }

        public static void Spawn(GameObject prefab, Vector3 position, float scale)
        {
            if (!prefab) return;
            EffectManager.SpawnEffect(prefab, new EffectData { origin = position, scale = scale, rotation = Quaternion.identity }, true);
        }
    }
}
