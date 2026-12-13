using EntityStates;
using HandsomeJack.Army;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Alt secondary: digistructs 3 Surveyors for 15 s. They repair robots, rebuild limbs and drop shock bombs.
    /// They count toward the cap, so only as many spawn as there are free slots.
    /// </summary>
    public class SurveyorSwarm : JackSkillState
    {
        private const float Duration = 0.3f;

        public override void OnEnter()
        {
            base.OnEnter();
            PlayGesture("SurveyorSwarm", "SurveyorSwarm.playbackRate", 0.8f);   // BL2 Taunt_Var2 opening
            if (NetworkServer.active) ArmyRegistry.SurveyorSwarm(characterBody);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= Duration) outer.SetNextStateToMain();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
