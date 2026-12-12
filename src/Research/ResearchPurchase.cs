using EntityStates;
using RoR2;
using UnityEngine.Networking;

namespace HandsomeJack.Research
{
    /// <summary>
    /// A purchase request from the R&amp;D screen. Set on Jack's "HJResearch" state machine by the player who controls
    /// him; the state (with the node serialized) reaches the server, which checks and applies it. One frame long.
    /// </summary>
    public class ResearchPurchase : EntityState
    {
        public byte node;

        public override void OnEnter()
        {
            base.OnEnter();
            if (NetworkServer.active && characterBody) HJResearch.ServerBuy(characterBody.master, (Node)node);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge > 0.1f) outer.SetNextStateToMain();
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(node);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            node = reader.ReadByte();
        }

        /// <summary>Client: ask the server to research a node for the local Jack.</summary>
        public static void Request(CharacterBody jack, Node n)
        {
            var esm = jack ? EntityStateMachine.FindByCustomName(jack.gameObject, "HJResearch") : null;
            if (!esm) return;
            esm.SetNextState(new ResearchPurchase { node = (byte)n });
        }
    }
}
