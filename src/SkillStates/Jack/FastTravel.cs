using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Alt utility: Jack swaps places with the robot nearest his crosshair, up to 80 m away.
    /// The robot gets a 1 s shield worth 20% of its max health.
    /// Jack's client moves Jack; the server moves the robot (FastTravelServer carries the robot id and destination).
    /// </summary>
    public class FastTravel : JackSkillState
    {
        private GenericSkill slot;

        public override void OnEnter()
        {
            base.OnEnter();
            if (isAuthority) Modules.Barks.Say(Modules.BarkType.Dodge);
            slot = activatorSkillSlot;
            if (!isAuthority) return;

            var robot = ClientArmy.NearestToCrosshair(characterBody.master, GetAimRay(), Tuning.FastTravelRange);
            if (!robot)
            {
                outer.SetNextState(new FastTravelServer { refundSlot = slot });
                return;
            }

            var jackOld = characterBody.footPosition;
            var robotPos = robot.footPosition;
            #pragma warning disable CS0618 // the replacement overload named in the warning is not public in this game version
            TeleportHelper.TeleportBody(characterBody, robotPos);
            #pragma warning restore CS0618
            Util.PlaySound("Play_huntress_shift_mini_blink", gameObject);
            var identity = robot.GetComponent<NetworkIdentity>();
            outer.SetNextState(new FastTravelServer
            {
                robotId = identity ? identity.netId : NetworkInstanceId.Invalid,
                destination = jackOld,
                hasRobot = identity
            });
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }

    public class FastTravelServer : JackSkillState
    {
        public NetworkInstanceId robotId;
        public Vector3 destination;
        public bool hasRobot;
        internal GenericSkill refundSlot; // authority only

        private const float Duration = 0.1f;

        public override void OnEnter()
        {
            base.OnEnter();
            if (hasRobot) PlayGesture("FastTravel", "FastTravel.playbackRate", 0.55f);   // BL2 Burrow_Enter
            if (isAuthority && refundSlot && refundSlot.stock < refundSlot.maxStock) refundSlot.AddOneStock();
            if (NetworkServer.active && hasRobot)
                ArmyRegistry.FastTravelSwap(Util.FindNetworkObject(robotId), destination);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= Duration) outer.SetNextStateToMain();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(hasRobot);
            writer.Write(robotId);
            writer.Write(destination);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            hasRobot = reader.ReadBoolean();
            robotId = reader.ReadNetworkId();
            destination = reader.ReadVector3();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
