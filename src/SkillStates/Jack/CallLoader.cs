using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Secondary: fires a Moonbase shot from Helios at the aim point (max 40 m). The landing deals 300% damage
    /// in 6 m, then a loader from the current Clearance pool stands up. At the cap the oldest loader is recycled to make room.
    ///
    /// Two states: the aim state runs on Jack's client (it knows the crosshair) and hands the target point to
    /// CallLoaderFire, which is sent to the server with the point serialized.
    /// </summary>
    public class CallLoaderAim : JackSkillState
    {
        public override void OnEnter()
        {
            base.OnEnter();
            if (!isAuthority) return;
            var point = AimPoint.Ground(GetAimRay(), Tuning.CallLoaderRange);
            // At the cap the server recycles the oldest loader to make room, so the call always goes out.
            Barks.Say(BarkType.CallLoader);
            // A recycled loader isn't a loss: keep Jack from reacting to it as if it had been destroyed.
            if (ClientArmy.CapCount(characterBody.master) >= Tuning.RobotCap(Tuning.StageNumber)) Barks.LastSelfDestructTime = Time.time;
            outer.SetNextState(new CallLoaderFire { position = point, spawn = true });
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }

    public class CallLoaderFire : JackSkillState
    {
        public Vector3 position;
        public bool spawn;
        internal GenericSkill refundSlot; // authority only, not serialized

        private const float Duration = 0.3f;

        public override void OnEnter()
        {
            base.OnEnter();
            PlayGesture("CallLoader", "CallLoader.playbackRate", 0.7f);
            if (isAuthority && refundSlot && refundSlot.stock < refundSlot.maxStock) refundSlot.AddOneStock();
            if (NetworkServer.active && spawn) ArmyRegistry.CallLoader(characterBody, position);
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
            writer.Write(spawn);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            position = reader.ReadVector3();
            spawn = reader.ReadBoolean();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
