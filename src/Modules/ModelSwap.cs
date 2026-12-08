using System.Collections.Generic;
using System.Linq;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Modules
{
    /// <summary>
    /// Replaces a cloned vanilla body's model with a model prefab from the asset bundle.
    /// The prefab only needs SkinnedMeshRenderers and an Animator with a controller; this sets up the rest
    /// (CharacterModel, HurtBoxGroup, ChildLocator) at load time.
    /// </summary>
    internal static class ModelSwap
    {
        /// <param name="childBones">ChildLocator name -> bone name inside the model. Several candidates can be given as "A|B"; the first found wins.</param>
        public static bool TrySwap(GameObject body, string modelName, float hurtBoxHeight, float hurtBoxRadius,
            Dictionary<string, string> childBones, bool requireAnimator)
        {
            // Prefer models loaded straight from the .glb files (no Unity needed); fall back to an asset bundle.
            bool runtime = Runtime.RuntimeModels.Has(modelName);
            var prefab = runtime ? null : JackAssets.Load<GameObject>(modelName);
            if (!runtime && !prefab) return false;

            if (!runtime)
            {
                var prefabAnimator = prefab.GetComponentInChildren<Animator>();
                if (requireAnimator && (!prefabAnimator || !prefabAnimator.runtimeAnimatorController))
                {
                    HandsomeJackPlugin.Log.LogWarning($"'{modelName}' has no Animator controller yet, so it would T-pose. Keeping the placeholder until it's animated.");
                    return false;
                }
            }

            var locator = body.GetComponent<ModelLocator>();
            if (!locator || !locator.modelTransform) return false;
            var oldModel = locator.modelTransform;
            var parent = locator.modelBaseTransform ? locator.modelBaseTransform : oldModel.parent;

            var model = runtime ? Runtime.RuntimeModels.Instantiate(modelName, parent) : Object.Instantiate(prefab, parent, false);
            model.name = modelName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // Stand the model's feet on the bottom of the body's collision capsule (that's where the motor keeps the
            // ground). The vanilla model base the placeholder used is offset for the vanilla mesh, which left robots floating.
            var bodyCapsule = body.GetComponent<CapsuleCollider>();
            if (bodyCapsule && body.GetComponent<CharacterMotor>())
            {
                var footWorld = body.transform.TransformPoint(bodyCapsule.center + Vector3.down * (bodyCapsule.height * 0.5f));
                var local = parent.InverseTransformPoint(footWorld);
                model.transform.localPosition = new Vector3(0f, local.y, 0f);
                if (runtime) model.AddComponent<Components.HJGroundModel>().body = body.GetComponent<CharacterBody>();
            }
            var animator = model.GetComponent<Animator>();

            // Renderers -> CharacterModel
            var characterModel = model.GetComponent<CharacterModel>();
            if (!characterModel) characterModel = model.AddComponent<CharacterModel>();
            characterModel.body = body.GetComponent<CharacterBody>();
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            characterModel.baseRendererInfos = renderers.Select(r =>
            {
                if (!runtime) r.sharedMaterials = r.sharedMaterials.Select(JackAssets.ConvertMaterial).ToArray();
                return new CharacterModel.RendererInfo
                {
                    renderer = r,
                    defaultMaterial = r.sharedMaterial,
                    defaultShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
                    ignoreOverlays = false
                };
            }).ToArray();
            characterModel.baseLightInfos = new CharacterModel.LightInfo[0];
            characterModel.autoPopulateLightInfos = true;
            characterModel.itemDisplayRuleSet = null; // item displays need a rule set built for this model (doc step 8)

            // ChildLocator from bone names
            var childLocator = model.GetComponent<ChildLocator>();
            if (!childLocator) childLocator = model.AddComponent<ChildLocator>();
            var all = model.GetComponentsInChildren<Transform>(true);
            var pairs = new List<ChildLocator.NameTransformPair>();
            foreach (var kv in childBones)
            {
                Transform bone = null;
                foreach (var candidate in kv.Value.Split('|'))
                {
                    bone = all.FirstOrDefault(t => t.name == candidate);
                    if (bone != null) break;
                }
                if (bone) pairs.Add(new ChildLocator.NameTransformPair { name = kv.Key, transform = bone });
                else HandsomeJackPlugin.Log.LogWarning($"'{modelName}': bone '{kv.Value}' for child '{kv.Key}' not found.");
            }
            childLocator.transformPairs = pairs.ToArray();

            // One capsule hurtbox on the model root
            var hurtGo = new GameObject("MainHurtBox");
            hurtGo.transform.SetParent(model.transform, false);
            hurtGo.transform.localPosition = new Vector3(0f, hurtBoxHeight * 0.5f, 0f);
            hurtGo.layer = LayerIndex.entityPrecise.intVal;
            var capsule = hurtGo.AddComponent<CapsuleCollider>();
            capsule.height = hurtBoxHeight;
            capsule.radius = hurtBoxRadius;
            capsule.isTrigger = false;
            var hurtBox = hurtGo.AddComponent<HurtBox>();
            hurtBox.isBullseye = true;
            hurtBox.healthComponent = body.GetComponent<HealthComponent>();
            hurtBox.damageModifier = HurtBox.DamageModifier.Normal;
            var group = model.GetComponent<HurtBoxGroup>();
            if (!group) group = model.AddComponent<HurtBoxGroup>();
            hurtBox.hurtBoxGroup = group;
            hurtBox.hurtBoxGroup.hurtBoxes = new[] { hurtBox };
            hurtBox.hurtBoxGroup.mainHurtBox = hurtBox;
            hurtBox.hurtBoxGroup.bullseyeCount = 1;
            hurtBox.indexInGroup = 0;

            // Aim layers: carry over the placeholder's AimAnimator (it drives aimPitchCycle / aimYawCycle).
            var oldAim = oldModel.GetComponent<AimAnimator>();
            if (!runtime && oldAim && !model.GetComponent<AimAnimator>())
            {
                var newAim = model.AddComponent<AimAnimator>();
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(oldAim), newAim);
            }
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            // Point the body at the new model and remove the placeholder
            locator.modelTransform = model.transform;
            var body0 = body.GetComponent<CharacterBody>();
            if (body0)
            {
                var head = childLocator.FindChild("Head");
                if (head) body0.aimOriginTransform = head;
            }
            Object.DestroyImmediate(oldModel.gameObject);

            HandsomeJackPlugin.Log.LogInfo($"Swapped in model '{modelName}'.");
            return true;
        }
    }
}
