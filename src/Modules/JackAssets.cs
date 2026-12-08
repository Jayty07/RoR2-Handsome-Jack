using System.IO;
using RoR2;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace HandsomeJack.Modules
{
    /// <summary>
    /// Loads the optional asset bundle with the real models. Without it, the mod runs on tinted vanilla placeholders.
    ///
    /// Bundle file: "handsomejack_assets", next to HandsomeJackMod.dll.
    /// Assets the code looks for (names from the design doc's naming conventions):
    ///   mdlHandsomeJack         - Jack's model prefab: SkinnedMeshRenderers + Animator (with a controller) on the root.
    ///   mdlHJGunLoader, mdlHJExpLoader, ... - robot model prefabs, same rules (optional, one per robot).
    /// Materials can use Unity's Standard shader in the editor; they are converted to Hopoo's HGStandard at load.
    /// </summary>
    internal static class JackAssets
    {
        public const string BundleName = "handsomejack_assets";
        public static AssetBundle Bundle { get; private set; }
        private static Shader hgStandard;

        public static void Init(string pluginDllPath)
        {
            var dir = System.IO.Path.GetDirectoryName(pluginDllPath);
            var path = System.IO.Path.Combine(dir ?? "", BundleName);
            if (!File.Exists(path))
            {
                HandsomeJackPlugin.Log.LogInfo($"No '{BundleName}' asset bundle found. Using placeholder models.");
                return;
            }
            Bundle = AssetBundle.LoadFromFile(path);
            if (!Bundle) HandsomeJackPlugin.Log.LogError($"Failed to load asset bundle at {path}.");
            else HandsomeJackPlugin.Log.LogInfo($"Loaded asset bundle '{BundleName}'.");
        }

        public static T Load<T>(string name) where T : Object
        {
            if (!Bundle || !Bundle.Contains(name)) return null;
            return Bundle.LoadAsset<T>(name);
        }

        public static Shader HGStandard
        {
            get
            {
                if (!hgStandard) hgStandard = Addressables.LoadAssetAsync<Shader>("RoR2/Base/Shaders/HGStandard.shader").WaitForCompletion();
                return hgStandard;
            }
        }

        /// <summary>Swap an editor material (Standard shader) for Hopoo's shader so lighting matches the game.</summary>
        public static Material ConvertMaterial(Material source)
        {
            if (!source || !HGStandard) return source;
            if (source.shader == HGStandard) return source;
            var mat = new Material(HGStandard) { name = source.name + "_HG" };
            if (source.HasProperty("_MainTex")) mat.SetTexture("_MainTex", source.GetTexture("_MainTex"));
            if (source.HasProperty("_Color")) mat.SetColor("_Color", source.GetColor("_Color"));
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap"))
            {
                mat.SetTexture("_NormalTex", source.GetTexture("_BumpMap"));
                mat.SetFloat("_NormalStrength", 1f);
            }
            if (source.HasProperty("_EmissionMap") && source.GetTexture("_EmissionMap"))
            {
                mat.SetTexture("_EmTex", source.GetTexture("_EmissionMap"));
                mat.SetColor("_EmColor", Color.white);
                mat.SetFloat("_EmPower", 1f);
            }
            return mat;
        }
    }
}
