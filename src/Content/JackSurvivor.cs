using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Modules;
using R2API;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Content
{
    /// <summary>
    /// Handsome Jack's survivor body. Starts from a Commando clone (placeholder look: Hyperion-yellow tint).
    /// If the asset bundle has an animated "mdlHandsomeJack", that model replaces the placeholder.
    /// </summary>
    internal static class JackSurvivor
    {
        public static GameObject Body;
        public static GameObject Display;
        public static SurvivorDef Survivor;

        public static readonly Color JackColor = new Color(1f, 0.82f, 0.15f);

        // ChildLocator names the skill states use -> bone names. Borderlands 2 Jack first (R_Weapon_Bone is his pistol
        // socket, Spine3 his chest), then the Borderlands 3 model's names as fallbacks.
        internal static readonly Dictionary<string, string> JackBones = new Dictionary<string, string>
        {
            { "MuzzleRight", "HJMuzzle_Gun_0_R|R_Weapon_Bone|R_Hand" },   // the end of his Hyperion pistol
            { "MuzzleLeft", "L_Weapon_Bone|L_Hand" },
            { "Head", "Head" },
            { "Chest", "Spine3|Spine2" },
            { "DecoySpawn", "Root" },
        };

        /// <summary>
        /// The model swap removes Commando's skin controller, and the loadout screen expects at least one skin per survivor
        /// (an empty list throws in LoadoutPanelController.Rebuild). Give Jack a default skin.
        /// </summary>
        private static void AddDefaultSkin()
        {
            var model = Body.GetComponent<ModelLocator>().modelTransform;
            var cm = model.GetComponent<CharacterModel>();
            var skin = Skins.CreateNewSkinDef(new SkinDefInfo
            {
                Name = "skinHandsomeJackDefault",
                NameToken = "HANDSOMEJACK_SKIN_DEFAULT",
                Icon = Skins.CreateSkinIcon(new Color(0.95f, 0.8f, 0.3f), new Color(0.15f, 0.25f, 0.45f), new Color(0.9f, 0.9f, 0.9f), new Color(0.3f, 0.2f, 0.15f)),
                RootObject = model.gameObject,
                RendererInfos = cm.baseRendererInfos,
                BaseSkins = new SkinDef[0],
                GameObjectActivations = new SkinDef.GameObjectActivation[0],
                MeshReplacements = new SkinDef.MeshReplacement[0],
                MinionSkinReplacements = new SkinDef.MinionSkinReplacement[0],
                ProjectileGhostReplacements = new SkinDef.ProjectileGhostReplacement[0]
            });
            var msc = model.GetComponent<ModelSkinController>();
            if (!msc) msc = model.gameObject.AddComponent<ModelSkinController>();
            msc.skins = new[] { skin };
        }

        public static void Init()
        {
            Body = Prefabs.Clone("Prefabs/CharacterBodies/CommandoBody", "HandsomeJackBody");
            var cb = Body.GetComponent<CharacterBody>();
            cb.baseNameToken = "HANDSOMEJACK_BODY_NAME";
            cb.subtitleNameToken = "HANDSOMEJACK_BODY_SUBTITLE";
            cb.bodyColor = JackColor;
            cb.baseMaxHealth = Tuning.JackBaseHealth;
            cb.levelMaxHealth = Tuning.JackLevelHealth;
            cb.baseDamage = Tuning.JackBaseDamage;
            cb.levelDamage = Tuning.JackLevelDamage;
            cb.baseRegen = Tuning.JackBaseRegen;
            cb.levelRegen = Tuning.JackLevelRegen;
            cb.baseArmor = 0f;
            cb.levelArmor = 0f;
            cb.baseMoveSpeed = Tuning.JackMoveSpeed;
            cb.sprintingSpeedMultiplier = Tuning.JackSprintMultiplier;
            cb.baseJumpCount = 1;
            Modules.JackIcons.Apply(Body, "HandsomeJack");

            Body.AddComponent<JackArmyController>();
            // R&D purchases travel to the server as entity states on their own machine.
            Prefabs.EnsureStateMachine(Body, "HJResearch");
            Body.AddComponent<Runtime.JackVoice>();

            if (ModelSwap.TrySwap(Body, "mdlHandsomeJack", 1.9f, 0.35f, JackBones, requireAnimator: true)) AddDefaultSkin();
            else Prefabs.Tint(Body, JackColor);

            // Skills
            var locator = Body.GetComponent<SkillLocator>();
            locator.passiveSkill.enabled = true;
            locator.passiveSkill.skillNameToken = "HANDSOMEJACK_PASSIVE_NAME";
            locator.passiveSkill.skillDescriptionToken = "HANDSOMEJACK_PASSIVE_DESCRIPTION";
            locator.passiveSkill.icon = JackSkills.PassiveIcon;
            Prefabs.SetFamily(Body, SkillSlot.Primary, JackSkills.Primary);
            Prefabs.SetFamily(Body, SkillSlot.Secondary, JackSkills.Secondary);
            Prefabs.SetFamily(Body, SkillSlot.Utility, JackSkills.Utility);
            Prefabs.SetFamily(Body, SkillSlot.Special, JackSkills.Special);

            ContentAddition.AddBody(Body);

            // Character select display
            if (Runtime.RuntimeModels.Has("mdlHandsomeJack"))
            {
                // Jack's real model on the character select screen (it digistructs in, then idles).
                var tmp = new GameObject("HandsomeJackDisplayTmp");
                Runtime.RuntimeModels.Instantiate("mdlHandsomeJack", tmp.transform);
                Display = PrefabAPI.InstantiateClone(tmp, "HandsomeJackDisplay", false);
                UnityEngine.Object.Destroy(tmp);
            }
            else
            {
                Display = Prefabs.Clone("Prefabs/CharacterDisplays/CommandoDisplay", "HandsomeJackDisplay", false);
                if (Display) Prefabs.Tint(Display, JackColor);
            }

            Survivor = ScriptableObject.CreateInstance<SurvivorDef>();
            ((ScriptableObject)Survivor).name = "HandsomeJack";
            Survivor.cachedName = "HandsomeJack";
            Survivor.bodyPrefab = Body;
            Survivor.displayPrefab = Display;
            Survivor.primaryColor = JackColor;
            Survivor.displayNameToken = "HANDSOMEJACK_BODY_NAME";
            Survivor.descriptionToken = "HANDSOMEJACK_DESCRIPTION";
            Survivor.outroFlavorToken = "HANDSOMEJACK_OUTRO_FLAVOR";
            Survivor.mainEndingEscapeFailureFlavorToken = "HANDSOMEJACK_OUTRO_FAILURE";
            Survivor.desiredSortPosition = 100f;
            ContentAddition.AddSurvivorDef(Survivor);
        }
    }
}
