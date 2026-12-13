using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Utility: Jack turns invisible for 3 s and leaves a Digi-Jack decoy that taunts enemies within 25 m
    /// and fires a weak Executive Order. The decoy has half of Jack's health and lasts 8 s.
    /// </summary>
    public class DigiJack : JackSkillState
    {
        private const float Duration = 0.2f;

        public override void OnEnter()
        {
            base.OnEnter();
            if (isAuthority) Modules.Barks.Say(Modules.BarkType.Decoy);
            Util.PlaySound("Play_bandit2_shift_enter", gameObject);
            PlayGesture("DigiJack", "DigiJack.playbackRate", 1.6f);   // BL2 Attack_DualSplit (4 s there)
            if (NetworkServer.active)
            {
                characterBody.AddTimedBuff(RoR2Content.Buffs.Cloak, Tuning.DigiJackCloak);
                characterBody.AddTimedBuff(RoR2Content.Buffs.CloakSpeed, Tuning.DigiJackCloak);
                ArmyRegistry.DigiJackDecoy(characterBody);
            }
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= Duration) outer.SetNextStateToMain();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
