using HandsomeJack.Army;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using R2API;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Hooks
{
    /// <summary>All game event subscriptions. Uses public events only (no IL or On. hooks).</summary>
    internal static class GameHooks
    {
        public static void Init()
        {
            RecalculateStatsAPI.GetStatCoefficients += OnStatCoefficients;
            GlobalEventManager.onServerDamageDealt += OnServerDamageDealt;
            GlobalEventManager.onCharacterDeathGlobal += OnCharacterDeath;
            CharacterBody.onBodyStartGlobal += OnBodyStart;
            Stage.onServerStageBegin += _ => ArmyRegistry.OnStageBegin();
            Run.onRunDestroyGlobal += _ => ArmyRegistry.Clear();
            TeleporterInteraction.onTeleporterBeginChargingGlobal += _ => Barks.Say(BarkType.BossSpawn);
        }

        private static void OnStatCoefficients(CharacterBody body, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (!body) return;

            // Clearance bonus on robots: damage, and two-thirds of that as health.
            if (body.GetComponent<HJRobot>())
            {
                int stage = Tuning.StageNumber;
                args.damageMultAdd += Tuning.DamageBonus(stage);
                args.healthMultAdd += Tuning.HealthBonus(stage);
            }
            if (body.HasBuff(JackBuffs.ChainOfCommand)) args.attackSpeedMultAdd += Tuning.ChainOfCommandAttackSpeed;
            if (body.HasBuff(JackBuffs.LegLost)) args.moveSpeedReductionMultAdd += 1f; // half speed
            if (body.HasBuff(JackBuffs.FastTravelShield)) args.baseShieldAdd += body.maxHealth * Tuning.FastTravelShieldFraction;
        }

        private static void OnServerDamageDealt(DamageReport report)
        {
            if (report == null || report.damageInfo == null) return;
            var victim = report.victimBody;
            if (!victim) return;

            // Marked for Termination
            if (report.damageInfo.HasModdedDamageType(JackBuffs.MarkDamage))
            {
                victim.AddTimedBuff(JackBuffs.Mark, Tuning.MarkDuration);
                var army = ArmyRegistry.GetOrCreate(report.attackerMaster);
                if (army != null) army.currentMark = victim;
            }

            // Jack was hit: robots defend him for 2 s.
            if (victim.GetComponent<JackArmyController>() && report.attackerBody && report.attackerBody != victim)
            {
                var army = ArmyRegistry.Find(victim.master);
                if (army != null)
                {
                    army.lastAttacker = report.attackerBody;
                    army.lastAttackedTime = Time.time;
                }
            }

            LimbSystem.OnDamaged(victim);
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (report == null || !report.victimBody) return;
            if (report.victimBody.GetComponent<JackArmyController>() && report.victimMaster)
                ArmyRegistry.OnJackDied(report.victimMaster);
        }

        private static void OnBodyStart(CharacterBody body)
        {
            if (!NetworkServer.active || !body || !body.master) return;
            if (!body.GetComponent<JackArmyController>()) return;
            var army = ArmyRegistry.GetOrCreate(body.master);
            if (army == null || army.lastDeployStage == Stage.instance) return; // once per stage, not on revives
            army.lastDeployStage = Stage.instance;
            if (JackConfig.InitialDeployment.Value)
                HJRunner.Delay(Tuning.InitialDeploymentDelay, () => ArmyRegistry.InitialDeployment(army));
        }
    }
}
