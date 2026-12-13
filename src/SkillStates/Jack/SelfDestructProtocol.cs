using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Alt special: every robot dashes to the marked target (or the nearest enemy) and explodes for 500% of its
    /// own damage in 7 m. Each robot spent refunds one Call Loader charge, up to the maximum.
    /// </summary>
    public class SelfDestructProtocol : JackSkillState
    {
        private const float Duration = 0.4f;

        public override void OnEnter()
        {
            base.OnEnter();
            PlayGesture("SelfDestruct", "SelfDestruct.playbackRate", 1.2f);   // BL2 Smash_Button

            if (isAuthority)
            {
                int spent = ClientArmy.SelfDestructCount(characterBody.master);
                var secondary = skillLocator ? skillLocator.secondary : null;
                for (int i = 0; i < spent && secondary && secondary.stock < secondary.maxStock; i++)
                    secondary.AddOneStock();
                if (spent > 0)
                {
                    Barks.LastSelfDestructTime = Time.time;
                    Barks.Say(BarkType.SelfDestruct);
                }
            }
            if (NetworkServer.active) ArmyRegistry.SelfDestruct(characterBody);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= Duration) outer.SetNextStateToMain();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
