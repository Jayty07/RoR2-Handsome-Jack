using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using RoR2;
using RoR2.Skills;

namespace HandsomeJack.Hooks
{
    /// <summary>
    /// Borderlands 2 limb damage. Loaders lose a leg at 60% health (half speed, see the stat hook)
    /// and an arm at 30% (gun swapped for a melee swipe). Surveyors repair limbs. Server only.
    /// Visual limb removal needs real models (hide the limb bones); the gameplay works on placeholders.
    /// </summary>
    internal static class LimbSystem
    {
        public static void OnDamaged(CharacterBody victim)
        {
            if (!victim || !victim.healthComponent || !victim.healthComponent.alive) return;
            var robot = victim.GetComponent<HJRobot>();
            if (!robot || !robot.canLoseLimbs) return;

            float fraction = victim.healthComponent.combinedHealthFraction;
            if (fraction < Tuning.LegLossFraction && !victim.HasBuff(JackBuffs.LegLost))
                victim.AddBuff(JackBuffs.LegLost);
            if (fraction < Tuning.ArmLossFraction && !victim.HasBuff(JackBuffs.ArmLost))
            {
                victim.AddBuff(JackBuffs.ArmLost);
                var primary = victim.skillLocator ? victim.skillLocator.primary : null;
                if (primary) primary.SetSkillOverride(victim, JackSkills.ArmlessSwipe, GenericSkill.SkillOverridePriority.Replacement);
            }
        }

        /// <summary>Rebuilds the arm first (it costs the robot its gun), then the leg.</summary>
        public static void RepairOneLimb(CharacterBody body)
        {
            if (!body) return;
            if (body.HasBuff(JackBuffs.ArmLost))
            {
                body.RemoveBuff(JackBuffs.ArmLost);
                var primary = body.skillLocator ? body.skillLocator.primary : null;
                if (primary) primary.UnsetSkillOverride(body, JackSkills.ArmlessSwipe, GenericSkill.SkillOverridePriority.Replacement);
                return;
            }
            if (body.HasBuff(JackBuffs.LegLost)) body.RemoveBuff(JackBuffs.LegLost);
        }
    }
}
