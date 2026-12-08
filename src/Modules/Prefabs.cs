using System;
using System.Linq;
using EntityStates;
using R2API;
using RoR2;
using RoR2.CharacterAI;
using RoR2.Skills;
using UnityEngine;

namespace HandsomeJack.Modules
{
    /// <summary>Helpers for cloning vanilla prefabs and wiring skills and AI onto them.</summary>
    internal static class Prefabs
    {
        public static GameObject Load(string path)
        {
            var go = LegacyResourcesAPI.Load<GameObject>(path);
            if (!go) HandsomeJackPlugin.Log.LogError($"Could not load vanilla prefab '{path}'.");
            return go;
        }

        public static GameObject Clone(string path, string newName, bool network = true)
        {
            var source = Load(path);
            return source ? PrefabAPI.InstantiateClone(source, newName, network) : null;
        }

        public static GameObject CloneMaster(string path, string newName, GameObject bodyPrefab)
        {
            var master = Clone(path, newName);
            if (!master) return null;
            master.GetComponent<CharacterMaster>().bodyPrefab = bodyPrefab;
            RemoveComponent<SetDontDestroyOnLoad>(master); // robots never carry over between stages
            return master;
        }

        public static void RemoveComponent<T>(GameObject go) where T : Component
        {
            foreach (var c in go.GetComponents<T>()) UnityEngine.Object.DestroyImmediate(c);
        }

        public static CharacterModel FindModel(GameObject go)
        {
            var locator = go.GetComponent<ModelLocator>();
            if (locator && locator.modelTransform) return locator.modelTransform.GetComponent<CharacterModel>();
            return go.GetComponentInChildren<CharacterModel>();
        }

        /// <summary>Placeholder look: tints every material of the model. Real models replace this.</summary>
        public static void Tint(GameObject go, Color color)
        {
            var model = FindModel(go);
            if (!model || model.baseRendererInfos == null) return;
            for (int i = 0; i < model.baseRendererInfos.Length; i++)
            {
                var mat = model.baseRendererInfos[i].defaultMaterial;
                if (!mat) continue;
                var copy = new Material(mat);
                if (copy.HasProperty("_Color")) copy.SetColor("_Color", color);
                model.baseRendererInfos[i].defaultMaterial = copy;
            }
        }

        public static void Scale(GameObject body, float scale)
        {
            var locator = body.GetComponent<ModelLocator>();
            if (locator && locator.modelTransform) locator.modelTransform.localScale *= scale;
        }

        public static EntityStateMachine EnsureStateMachine(GameObject body, string name)
        {
            foreach (var esm in body.GetComponents<EntityStateMachine>())
                if (esm.customName == name) return esm;

            var created = body.AddComponent<EntityStateMachine>();
            created.customName = name;
            created.initialStateType = new SerializableEntityStateType(typeof(Idle));
            created.mainStateType = new SerializableEntityStateType(typeof(Idle));

            var networker = body.GetComponent<NetworkStateMachine>();
            if (networker)
            {
                var list = (networker.stateMachines ?? Array.Empty<EntityStateMachine>()).ToList();
                list.Add(created);
                networker.stateMachines = list.ToArray();
            }
            return created;
        }

        // ---------- Skills ----------

        public static SkillDef Skill<T>(string token, string machine, Sprite icon, int stock = 1, float recharge = 0f,
            InterruptPriority priority = InterruptPriority.Skill, bool mustKeyPress = false, bool cancelSprint = true,
            bool combat = true, bool cooldownOnEnd = false, string[] keywords = null) where T : EntityState
        {
            var def = ScriptableObject.CreateInstance<SkillDef>();
            def.skillName = token;
            ((ScriptableObject)def).name = token;
            def.skillNameToken = token + "_NAME";
            def.skillDescriptionToken = token + "_DESCRIPTION";
            def.keywordTokens = keywords ?? Array.Empty<string>();
            def.icon = icon;
            def.activationState = new SerializableEntityStateType(typeof(T));
            def.activationStateMachineName = machine;
            def.baseMaxStock = stock;
            def.baseRechargeInterval = recharge;
            def.rechargeStock = 1;
            def.requiredStock = 1;
            def.stockToConsume = 1;
            def.beginSkillCooldownOnSkillEnd = cooldownOnEnd;
            def.canceledFromSprinting = false;
            def.cancelSprintingOnActivation = cancelSprint;
            def.fullRestockOnAssign = true;
            def.interruptPriority = priority;
            def.isCombatSkill = combat;
            def.mustKeyPress = mustKeyPress;
            ContentAddition.AddSkillDef(def);
            return def;
        }

        public static GenericSkill GetOrAddSkill(GameObject body, SkillSlot slot)
        {
            var locator = body.GetComponent<SkillLocator>();
            GenericSkill existing = null;
            switch (slot)
            {
                case SkillSlot.Primary: existing = locator.primary; break;
                case SkillSlot.Secondary: existing = locator.secondary; break;
                case SkillSlot.Utility: existing = locator.utility; break;
                case SkillSlot.Special: existing = locator.special; break;
            }
            if (existing) return existing;

            var created = body.AddComponent<GenericSkill>();
            created.skillName = slot.ToString();
            switch (slot)
            {
                case SkillSlot.Primary: locator.primary = created; break;
                case SkillSlot.Secondary: locator.secondary = created; break;
                case SkillSlot.Utility: locator.utility = created; break;
                case SkillSlot.Special: locator.special = created; break;
            }
            return created;
        }

        public static SkillFamily Family(string name, params SkillDef[] defs)
        {
            var family = ScriptableObject.CreateInstance<SkillFamily>();
            ((ScriptableObject)family).name = name;
            family.variants = defs.Select(d => new SkillFamily.Variant
            {
                skillDef = d,
                viewableNode = new ViewablesCatalog.Node(d.skillNameToken, false, null)
            }).ToArray();
            ContentAddition.AddSkillFamily(family);
            return family;
        }

        public static void SetFamily(GameObject body, SkillSlot slot, SkillFamily family)
        {
            var skill = GetOrAddSkill(body, slot);
            skill._skillFamily = family; // publicized field
        }

        public static Sprite IconOf(GenericSkill skill, int variant = 0)
        {
            if (!skill || !skill.skillFamily || skill.skillFamily.variants == null) return null;
            if (variant >= skill.skillFamily.variants.Length) variant = 0;
            var def = skill.skillFamily.variants[variant].skillDef;
            return def ? def.icon : null;
        }

        // ---------- AI ----------

        public static void ClearDrivers(GameObject master)
        {
            foreach (var d in master.GetComponents<AISkillDriver>()) UnityEngine.Object.DestroyImmediate(d);
        }

        public static AISkillDriver Driver(GameObject master, string name, Action<AISkillDriver> configure)
        {
            var d = master.AddComponent<AISkillDriver>();
            d.customName = name;
            d.skillSlot = SkillSlot.None;
            d.requireSkillReady = false;
            d.requireEquipmentReady = false;
            d.moveTargetType = AISkillDriver.TargetType.CurrentEnemy;
            d.minDistance = 0f;
            d.maxDistance = float.PositiveInfinity;
            d.minUserHealthFraction = float.NegativeInfinity;
            d.maxUserHealthFraction = float.PositiveInfinity;
            d.minTargetHealthFraction = float.NegativeInfinity;
            d.maxTargetHealthFraction = float.PositiveInfinity;
            d.selectionRequiresTargetLoS = false;
            d.activationRequiresTargetLoS = false;
            d.activationRequiresAimConfirmation = false;
            d.movementType = AISkillDriver.MovementType.ChaseMoveTarget;
            d.aimType = AISkillDriver.AimType.AtCurrentEnemy;
            d.moveInputScale = 1f;
            d.ignoreNodeGraph = false;
            d.shouldSprint = false;
            d.buttonPressType = AISkillDriver.ButtonPressType.Hold;
            d.driverUpdateTimerOverride = -1f;
            d.noRepeat = false;
            configure?.Invoke(d);
            return d;
        }

        /// <summary>Leash and follow drivers shared by every walking robot. Added before and after the attack drivers.</summary>
        public static void LeashDriver(GameObject master)
        {
            Driver(master, "ReturnToLeader", d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.CurrentLeader;
                d.minDistance = Tuning.ReturnToLeaderDistance;
                d.shouldSprint = true;
                d.aimType = AISkillDriver.AimType.MoveDirection;
                d.ignoreNodeGraph = false;
            });
        }

        public static void FollowDrivers(GameObject master)
        {
            Driver(master, "ChaseEnemy", d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.CurrentEnemy;
                d.maxDistance = float.PositiveInfinity; // the brain decides how far a robot may go for a target
                d.shouldSprint = true;
            });
            Driver(master, "FollowLeader", d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.CurrentLeader;
                d.minDistance = Tuning.FollowDistance;
                d.aimType = AISkillDriver.AimType.MoveDirection;
            });
            Driver(master, "HoldNearLeader", d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.CurrentLeader;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.aimType = AISkillDriver.AimType.MoveDirection;
            });
        }

        public static void FastAim(GameObject master)
        {
            var ai = master.GetComponent<BaseAI>();
            if (!ai) return;
            ai.fullVision = true;
            ai.neverRetaliateFriendlies = true;
            ai.aimVectorDampTime = 0.05f;
            ai.aimVectorMaxSpeed = 360f;
        }
    }
}
