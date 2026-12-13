using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Special: moonshots a stationary Constructor onto the aim point for 20 s. It digistructs a loader or Surveyor
    /// every 4 s (5 total, up to 3 alive at once), ignoring the cap. From Clearance 4, a Badass Loader
    /// (Super Badass at Clearance 5) is moonshot in beside it.
    /// </summary>
    public class ConstructorDropAim : JackSkillState
    {
        public override void OnEnter()
        {
            base.OnEnter();
            if (!isAuthority) return;
            var point = AimPoint.Ground(GetAimRay(), Tuning.ConstructorRange);
            Barks.Say(BarkType.ConstructorDrop);
            outer.SetNextState(new ConstructorDropFire { position = point });
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }

    public class ConstructorDropFire : JackSkillState
    {
        public Vector3 position;
        private const float Duration = 0.4f;

        public override void OnEnter()
        {
            base.OnEnter();
            PlayGesture("ConstructorDrop", "ConstructorDrop.playbackRate", 1.2f);   // BL2 Attack_Flare
            if (NetworkServer.active) ArmyRegistry.ConstructorDrop(characterBody, position);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= Duration) outer.SetNextStateToMain();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(position);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            position = reader.ReadVector3();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
