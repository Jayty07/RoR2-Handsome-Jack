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
