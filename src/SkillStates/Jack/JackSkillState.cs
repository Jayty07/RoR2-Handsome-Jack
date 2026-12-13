using EntityStates;
using UnityEngine;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Base for Jack's skills. Plays a state on Jack's "Gesture, Override" layer when the model's controller has it
    /// (the real model built with HandsomeJackAnimationBuilder), and otherwise falls back to a Commando animation so the
    /// placeholder and the Digi-Jack decoy don't spam missing-state warnings.
    /// </summary>
    public abstract class JackSkillState : BaseSkillState
    {
        public const string GestureLayer = "Gesture, Override";

        private Runtime.HJAnimPlayer animPlayer;
        private bool animPlayerSearched;

        protected Runtime.HJAnimPlayer AnimPlayer
        {
            get
            {
                if (!animPlayerSearched) { animPlayerSearched = true; animPlayer = Runtime.HJAnimPlayer.Find(gameObject); }
                return animPlayer;
            }
        }

        /// <summary>Raise the pistol onto the aim point (or keep it there) for at least this long.</summary>
        protected void HoldAim(float seconds, string fallbackState = "FirePistol, Right")
        {
            var player = AnimPlayer;
            if (player && player.Ready && player.CanAim) { player.HoldAim(seconds); return; }
            if (player && player.Ready) return;
            if (fallbackState != null) PlayGesture("Shoot", fallbackState: fallbackState);
        }

        /// <summary>Kick the pistol up for a shot.</summary>
        protected void Recoil(float degrees)
        {
            var player = AnimPlayer;
            if (player) player.Kick(degrees);
        }

        protected void PlayGesture(string state, string rateParam = null, float duration = 0f,
            string fallbackLayer = "Gesture, Additive", string fallbackState = "ThrowGrenade")
        {
            var player = Runtime.HJAnimPlayer.Find(gameObject);
            if (player && player.Ready)
            {
                if (player.Has(state)) player.PlayGesture(state, rateParam != null ? duration : 0f);
                return;
            }
            var animator = GetModelAnimator();
            if (!animator) return;
            int layer = animator.GetLayerIndex(GestureLayer);
            if (layer >= 0 && animator.HasState(layer, Animator.StringToHash(state)))
            {
                if (rateParam != null && duration > 0f) PlayAnimation(GestureLayer, state, rateParam, duration);
                else PlayAnimation(GestureLayer, state);
                return;
            }
            if (fallbackState == null) return;
            int fl = animator.GetLayerIndex(fallbackLayer);
            if (fl >= 0 && animator.HasState(fl, Animator.StringToHash(fallbackState))) PlayAnimation(fallbackLayer, fallbackState);
        }
    }
}
