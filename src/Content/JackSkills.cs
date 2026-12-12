using EntityStates;
using HandsomeJack.Modules;
using J = HandsomeJack.SkillStates.Jack;
using R = HandsomeJack.SkillStates.Robots;
using RoR2;
using RoR2.Skills;
using UnityEngine;

namespace HandsomeJack.Content
{
    /// <summary>SkillDefs for Jack's eight skills and every robot attack.</summary>
    internal static class JackSkills
    {
        // Jack
        public static SkillDef ExecutiveOrder, LaserSidearm, CallLoader, SurveyorSwarm, DigiJack, FastTravel, ConstructorDrop, SelfDestruct;
        public static SkillFamily Primary, Secondary, Utility, Special;
        public static Sprite PassiveIcon;

        // Robots
        public static SkillDef IonSystemLink, IonArmShot, ExpPrime, LoaderGrenade, LoaderEyeBlast, LoaderBackPod, ExpLeap, SaturnGuns, SaturnStomp, SaturnMissiles, SaturnSurveyors, SiegeVolley, ConstructorLaser, ConstructorRockets, ConstructorNukes, ConstructorGroundBlast, TurretBurst, ConstructorTurretBurst;
        public static SkillDef RifleBurst, ExpExplode, RocketVolley, BulShotgun, IonBolt, Minigun, HeavySlam, SuperHeavySlam, WeldLaser, ArmlessSwipe;

        public static void Init()
        {
            // Commando's icons stand in until Jack's skill icons are drawn.
            var commando = Prefabs.Load("Prefabs/CharacterBodies/CommandoBody");
            var loc = commando ? commando.GetComponent<SkillLocator>() : null;
            Sprite icon(SkillSlot slot, int variant)
            {
                if (!loc) return null;
                switch (slot)
                {
                    case SkillSlot.Primary: return Prefabs.IconOf(loc.primary, variant);
                    case SkillSlot.Secondary: return Prefabs.IconOf(loc.secondary, variant);
                    case SkillSlot.Utility: return Prefabs.IconOf(loc.utility, variant);
                    default: return Prefabs.IconOf(loc.special, variant);
                }
            }
            PassiveIcon = loc ? loc.passiveSkill.icon : null;

            ExecutiveOrder = Prefabs.Skill<J.ExecutiveOrder>("HANDSOMEJACK_PRIMARY_EXECUTIVEORDER", "Weapon", icon(SkillSlot.Primary, 0),
                priority: InterruptPriority.Any, cancelSprint: true, keywords: new[] { "HANDSOMEJACK_KEYWORD_MARK" });
            LaserSidearm = Prefabs.Skill<J.LaserSidearm>("HANDSOMEJACK_PRIMARY_LASERSIDEARM", "Weapon", icon(SkillSlot.Primary, 1),
                priority: InterruptPriority.Any, keywords: new[] { "HANDSOMEJACK_KEYWORD_MARK" });

            CallLoader = Prefabs.Skill<J.CallLoaderAim>("HANDSOMEJACK_SECONDARY_CALLLOADER", "Weapon", icon(SkillSlot.Secondary, 0),
                stock: Tuning.CallLoaderCharges, recharge: Tuning.CallLoaderRecharge, mustKeyPress: true, keywords: new[] { "HANDSOMEJACK_KEYWORD_MOONSHOT" });
            SurveyorSwarm = Prefabs.Skill<J.SurveyorSwarm>("HANDSOMEJACK_SECONDARY_SURVEYORSWARM", "Weapon", icon(SkillSlot.Secondary, 1),
                stock: 1, recharge: Tuning.SurveyorSwarmCooldown, mustKeyPress: true);

            DigiJack = Prefabs.Skill<J.DigiJack>("HANDSOMEJACK_UTILITY_DIGIJACK", "Weapon", icon(SkillSlot.Utility, 0),
                stock: 1, recharge: Tuning.DigiJackCooldown, priority: InterruptPriority.PrioritySkill, mustKeyPress: true, cancelSprint: false, combat: false);
            FastTravel = Prefabs.Skill<J.FastTravel>("HANDSOMEJACK_UTILITY_FASTTRAVEL", "Weapon", icon(SkillSlot.Utility, 1),
                stock: Tuning.FastTravelCharges, recharge: Tuning.FastTravelRecharge, priority: InterruptPriority.PrioritySkill, mustKeyPress: true, cancelSprint: false, combat: false);

            ConstructorDrop = Prefabs.Skill<J.ConstructorDropAim>("HANDSOMEJACK_SPECIAL_CONSTRUCTORDROP", "Weapon", icon(SkillSlot.Special, 0),
                stock: 1, recharge: Tuning.ConstructorCooldown, mustKeyPress: true, keywords: new[] { "HANDSOMEJACK_KEYWORD_MOONSHOT" });
            SelfDestruct = Prefabs.Skill<J.SelfDestructProtocol>("HANDSOMEJACK_SPECIAL_SELFDESTRUCT", "Weapon", icon(SkillSlot.Special, 1),
                stock: 1, recharge: Tuning.SelfDestructCooldown, mustKeyPress: true);

            Primary = Prefabs.Family("HJPrimaryFamily", ExecutiveOrder, LaserSidearm);
            Secondary = Prefabs.Family("HJSecondaryFamily", CallLoader, SurveyorSwarm);
            Utility = Prefabs.Family("HJUtilityFamily", DigiJack, FastTravel);
            Special = Prefabs.Family("HJSpecialFamily", ConstructorDrop, SelfDestruct);

            // Robot attacks. Recharge values pace how often the AI fires.
            RifleBurst = Robot<R.RifleBurst>("HJROBOT_RIFLEBURST", 1.0f);
            ExpExplode = Robot<R.ExpExplode>("HJROBOT_EXPEXPLODE", 0f);
            RocketVolley = Robot<R.RocketVolley>("HJROBOT_ROCKETVOLLEY", 6f);    // the siege sequence itself is ~8-9 s
            BulShotgun = Robot<R.BulShotgun>("HJROBOT_BULSHOTGUN", 1.2f);
            IonBolt = Robot<R.IonBolt>("HJROBOT_IONBOLT", 1.5f);
            Minigun = Robot<R.Minigun>("HJROBOT_MINIGUN", 0.5f);
            HeavySlam = Robot<R.HeavySlam>("HJROBOT_HEAVYSLAM", 5f);
            SuperHeavySlam = Robot<R.SuperHeavySlam>("HJROBOT_SUPERHEAVYSLAM", 5f);
            WeldLaser = Robot<R.WeldLaser>("HJROBOT_WELDLASER", 0.25f);
            R.ConstructorProjectiles.Init();
            Army.HJMoonshotFx.Init();
            Army.HJLoaderFx.Init();
            LoaderGrenade = Robot<R.LoaderGrenade>("HJROBOT_LOADERGRENADE", 14f);
            R.LoaderProjectiles.Init();
            LoaderEyeBlast = Robot<R.LoaderEyeBlast>("HJROBOT_LOADEREYEBLAST", 3f);
            LoaderBackPod = Robot<R.LoaderBackPod>("HJROBOT_LOADERBACKPOD", 10f);
            ExpLeap = Robot<R.ExpLeap>("HJROBOT_EXPLEAP", 4f);
            ExpPrime = Robot<R.ExpPrime>("HJROBOT_EXPPRIME", 9999f);          // once: from then on it's a live bomb
            IonSystemLink = Robot<R.IonSystemLink>("HJROBOT_IONSYSTEMLINK", 10f); // the link itself runs ~20 s
            IonArmShot = Robot<R.IonArmShot>("HJROBOT_IONARMSHOT", 2f);
            SaturnGuns = Robot<R.SaturnGuns>("HJROBOT_SATURNGUNS", 8f);
            SaturnStomp = Robot<R.SaturnStomp>("HJROBOT_SATURNSTOMP", 6f);
            SaturnMissiles = Robot<R.SaturnMissiles>("HJROBOT_SATURNMISSILES", 14f);
            SaturnSurveyors = Robot<R.SaturnSurveyors>("HJROBOT_SATURNSURVEYORS", 20f);
            ConstructorLaser = Robot<R.ConstructorLaser>("HJROBOT_CONSTRUCTORLASER", 2f);
            ConstructorRockets = Robot<R.ConstructorRockets>("HJROBOT_CONSTRUCTORROCKETS", 9f);
            ConstructorNukes = Robot<R.ConstructorNukes>("HJROBOT_CONSTRUCTORNUKES", 50f); // the launch sequence alone is 24-34 s
            ConstructorGroundBlast = Robot<R.ConstructorGroundBlast>("HJROBOT_CONSTRUCTORGROUNDBLAST", 6f);
            SiegeVolley = Robot<R.RocketVolley>("HJROBOT_SIEGEVOLLEY", 9f);
            ArmlessSwipe = Robot<R.ArmlessSwipe>("HJROBOT_ARMLESSSWIPE", 1.5f);
            TurretBurst = Robot<R.TurretBurst>("HJROBOT_TURRETBURST", 2.5f);                       // BigLoaderTurret: AIBurstDelay 2-3 s
            ConstructorTurretBurst = Robot<R.ConstructorTurretBurst>("HJROBOT_CONSTRUCTORTURRETBURST", 1f);   // ConstructorTurret: 0.5-1.5 s
        }

        private static SkillDef Robot<T>(string token, float recharge) where T : EntityState
        {
            return Prefabs.Skill<T>(token, "Weapon", null, stock: 1, recharge: recharge, priority: InterruptPriority.Skill, cancelSprint: false);
        }
    }
}
