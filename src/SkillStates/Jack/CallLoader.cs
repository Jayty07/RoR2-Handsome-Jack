using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using HandsomeJack.Research;
using HandsomeJack.UI;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Secondary: fires a Moonbase shot from Helios at the aim point (max 40 m). The landing deals 300% damage
    /// in 6 m, then the loader picked from the Call Loader roster stands up (Surprise Me rolls the Clearance pool).
    /// Each loader type has its own cooldown; the skill itself only has a short lockout between calls.
    ///
    /// Tap: calls the picked loader. Hold: opens the loader wheel; release over a loader to pick it and call it,
    /// or in the middle to cancel. At the cap the oldest loader is recycled to make room.
    ///
    /// Two states: the aim state runs on Jack's client (it knows the crosshair and the wheel) and hands the target point
    /// and the pick to CallLoaderFire, which is sent to the server with both serialized.
    /// </summary>
    public class CallLoaderAim : JackSkillState
    {
        private const float HoldTime = 0.22f, WheelTimeout = 12f;
        private Vector3 point;
        private bool wheel, done;

        public override void OnEnter()
        {
            base.OnEnter();
            if (!isAuthority) return;
            point = AimPoint.Ground(GetAimRay(), Tuning.CallLoaderRange);
            LoaderRoster.Validate(characterBody.master);
            if (!JackConfig.LoaderWheel.Value) Fire(LoaderRoster.Selected);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!isAuthority || done) return;
            bool held = LoaderWheel.ButtonHeld(characterBody, inputBank && inputBank.skill2.down);
            if (!wheel)
            {
                if (!held) { Fire(LoaderRoster.Selected); return; }
                if (fixedAge >= HoldTime) { wheel = true; LoaderWheel.Open(characterBody); }
                return;
            }
            if (!LoaderWheel.IsOpen) { Cancel(); return; }   // closed some other way (Escape, R&D opened)
            if (!held || fixedAge > WheelTimeout)
            {
                var pick = LoaderWheel.Close();
                if (pick.HasValue)
                {
                    LoaderRoster.Selected = pick.Value;
                    Fire(pick.Value);
                }
                else Cancel();
            }
        }

        private void Fire(RosterEntry entry)
        {
            done = true;
            var master = characterBody.master;
            if (!LoaderRoster.Unlocked(master, entry) || !LoaderRoster.Ready(entry))
            {
                LoaderWheel.Deny(entry);
                Cancel();
                return;
            }
            LoaderRoster.Used(characterBody, entry);
            // At the cap the server recycles the oldest loader to make room, so the call always goes out.
            Barks.Say(BarkType.CallLoader);
            // A recycled loader isn't a loss: keep Jack from reacting to it as if it had been destroyed.
            if (entry != RosterEntry.Saturn && ClientArmy.CapCount(master) >= HJResearch.Cap(master)) Barks.LastSelfDestructTime = Time.time;
            outer.SetNextState(new CallLoaderFire { position = point, spawn = true, entry = entry });
        }

        /// <summary>Nothing called: give the charge back.</summary>
        private void Cancel()
        {
            done = true;
            var slot = activatorSkillSlot ? activatorSkillSlot : skillLocator ? skillLocator.secondary : null;
            if (slot && slot.stock < slot.maxStock) slot.AddOneStock();
            outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            if (wheel && LoaderWheel.IsOpen) LoaderWheel.Close();
            base.OnExit();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }

    public class CallLoaderFire : JackSkillState
    {
        public Vector3 position;
        public bool spawn;
        public RosterEntry entry;
        internal GenericSkill refundSlot; // authority only, not serialized

        private const float Duration = 0.3f;

        public override void OnEnter()
        {
            base.OnEnter();
            PlayGesture("CallLoader", "CallLoader.playbackRate", 0.9f);   // BL2 Attack_Grenade, a left-handed lob
            if (isAuthority && refundSlot && refundSlot.stock < refundSlot.maxStock) refundSlot.AddOneStock();
            if (NetworkServer.active && spawn && LoaderRoster.ServerAllow(characterBody, entry))
                ArmyRegistry.CallLoader(characterBody, position, entry);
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
            writer.Write((byte)entry);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            position = reader.ReadVector3();
            spawn = reader.ReadBoolean();
            entry = (RosterEntry)reader.ReadByte();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }
}
