using RoR2;
using UnityEngine;

namespace HandsomeJack.Modules
{
    /// <summary>
    /// Every number from the design doc, in one place. Values are first-pass playtest numbers.
    /// </summary>
    internal static class Tuning
    {
        // ---- Jack base stats (Base stats and survivor identity) ----
        public const float JackBaseHealth = 100f, JackLevelHealth = 30f;
        public const float JackBaseDamage = 10f, JackLevelDamage = 2f;
        public const float JackBaseRegen = 1f, JackLevelRegen = 0.2f;
        public const float JackMoveSpeed = 7f, JackSprintMultiplier = 1.45f;
        public const float SaturnChance = 0.04f;   // per Call Loader, from the second loop on

        // ---- Passive: Hyperion Clearance ----
        public const float ChainOfCommandRadius = 30f, ChainOfCommandAttackSpeed = 0.15f;
        public const float InitialDeploymentDelay = 0.75f;

        // ---- Executive Order (primary) ----
        public const int ExecutiveOrderBullets = 3;
        public const float ExecutiveOrderDamage = 1.2f, ExecutiveOrderInterval = 0.1f, ExecutiveOrderDuration = 0.45f, ExecutiveOrderRange = 200f;
        public const float MarkDuration = 4f, MarkFollowRange = 60f;

        // ---- Hyperion Laser Sidearm (alt primary) ----
        public const float LaserTickInterval = 0.25f, LaserTickDamage = 1f, LaserRange = 60f, LaserMarkContactTime = 0.75f;

        // ---- Call Loader (secondary) ----
        public const int CallLoaderCharges = 1;
        public const float CallLoaderRecharge = 1f, CallLoaderRange = 40f;

        // ---- Moonbase shots and digistruct (How robots arrive) ----
        public const float MoonshotDamage = 3f, MoonshotRadius = 6f, MoonshotWarning = 1.8f, MoonshotStandUp = 1.75f;  // long enough for BL2's unfold animation  // MoonshotWarning: the fall from the sky
        /// <summary>How much longer than the clip itself every Loader (Saturn included) takes to settle into siege mode.</summary>
        public const float SiegeEntryScale = 1.25f;

        /// <summary>Scales every robot's base health and damage (and their per-level gains).</summary>
        public const float RobotStatScale = 0.75f;

        public const float ConstructorDigistructTime = 3f, QuickDigistructTime = 0.4f;

        // ---- Surveyor Swarm (alt secondary) ----
        public const int SurveyorSwarmCount = 3;
        public const float SurveyorSwarmCooldown = 14f, SurveyorLifetime = 15f, SurveyorRepairFraction = 0.04f, SurveyorRepairRange = 20f;
        public const float SurveyorBombInterval = 6f, SurveyorBombDamage = 1.5f, SurveyorBombRadius = 4f, SurveyorBombRange = 15f;

        // ---- Digi-Jack (utility) ----
        public const float DigiJackCooldown = 12f, DigiJackCloak = 3f, DigiJackTauntRadius = 25f, DigiJackLifetime = 8f;

        // ---- Fast Travel (alt utility) ----
        public const int FastTravelCharges = 3;
        public const float FastTravelRecharge = 6f, FastTravelRange = 80f, FastTravelShieldFraction = 0.2f, FastTravelShieldDuration = 1f;

        // ---- Constructor Drop (special) ----
        public const float ConstructorCooldown = 120f, ConstructorLifetime = 90f, // cooldown outlasts the Constructor
            ConstructorBuildInterval = 6f, ConstructorFirstBuild = 1.2f;
        public const int ConstructorBuilds = 6, BadassConstructorBuilds = 12, BadassConstructorPerCycle = 3, ConstructorMaxSurveyors = 2, BadassConstructorMaxSurveyors = 4,
            ConstructorHeavyClearance = 4;
        public const float ConstructorRange = 40f, ConstructorSurveyorChance = 0.3f; // chance per build cycle of a bonus Surveyor

        // ---- Self-Destruct Protocol (alt special) ----
        public const float SelfDestructCooldown = 30f, SelfDestructDamage = 5f, SelfDestructRadius = 7f;
        public const float SelfDestructDashSpeed = 30f, SelfDestructMaxDash = 2.5f, SelfDestructTriggerDistance = 3f;

        // ---- Robot AI (Minion AI, command behavior and item inheritance) ----
        public const float AiTick = 0.5f, LeashTeleportDistance = 80f, ReturnToLeaderDistance = 60f;
        public const float DefendWindow = 2f, NearbyEnemyRadius = 40f, FollowDistance = 20f, HuntRadius = 1000f; // loaders hunt anywhere on the map
        public const float PowerDownDelay = 5f;

        // ---- Limb damage (Borderlands 2 rules) ----
        public const float LegLossFraction = 0.6f, ArmLossFraction = 0.3f;

        // ---- Taunts ----
        public const float BulTauntRadius = 15f, BulTauntInterval = 8f, DecoyTauntInterval = 1f;

        // ---- Army progression system ----
        // Stage n = stages cleared + 1. Index 0 is stage 1.
        private static readonly float[] damageBonusByStage = { 0f, 0.15f, 0.30f, 0.50f, 0.75f };
        public const float LoopDamageBonusPerStage = 0.15f;

        /// <summary>Current stage number, 1-based. Uses the run's stage-clear count, which is synced to clients.</summary>
        public static int StageNumber => Run.instance ? Run.instance.stageClearCount + 1 : 1;

        /// <summary>Set from the debug tools (host only); 0 = follow the stage.</summary>
        public static int DebugClearance;
        public static int Clearance(int stage) => DebugClearance > 0 ? DebugClearance : Mathf.Clamp(stage, 1, 5);
        /// <summary>Loops completed: one per full loop of five stages cleared (stage 6 is Loop 1, stage 11 is Loop 2, ...).
        /// The same count the run uses (Run.loopClearCount), so Saturn becomes possible exactly when Loop 1 shows.</summary>
        public static int Loop(int stage) => Mathf.Max(0, (stage - 1) / 5);

        /// <summary>Jack's robot cap: 5 on stage 1, one more each stage up to 9 on stage 5, then one more each loop
        /// (10 on Loop 1, 11 on Loop 2, ...). The config can set a ceiling (0 = none).</summary>
        public static int RobotCap(int stage)
        {
            stage = Mathf.Max(stage, 1);
            int cap = stage <= 5 ? 4 + stage : 9 + Loop(stage);
            int limit = JackConfig.RobotCapLimit != null ? JackConfig.RobotCapLimit.Value : 0;
            return limit > 0 ? Mathf.Min(cap, limit) : cap;
        }

        public static float DamageBonus(int stage)
        {
            if (stage <= damageBonusByStage.Length) return damageBonusByStage[Mathf.Max(stage, 1) - 1];
            return damageBonusByStage[damageBonusByStage.Length - 1] + LoopDamageBonusPerStage * (stage - damageBonusByStage.Length);
        }

        public static float HealthBonus(int stage) => DamageBonus(stage) * (2f / 3f);
    }
}
