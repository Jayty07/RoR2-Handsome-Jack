using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Jack's robots don't body-block: players (and anything else) walk straight through them instead of getting stuck.
    /// Character motors ignore trigger colliders, so the robot's body capsule becomes a trigger; the robot's own motor
    /// also stops treating other characters as solid, so robots don't shove into the player either.
    /// Hurtboxes are separate colliders, so the robots can still be shot, targeted and hit.
    /// </summary>
    public class HJNoBodyCollision : MonoBehaviour
    {
        private void Start()
        {
            foreach (var c in GetComponents<CapsuleCollider>()) c.isTrigger = true;

            var motor = GetComponent<CharacterMotor>();
            if (motor && motor.Motor)
            {
                int bodyLayer = LayerMask.NameToLayer("Body");
                if (bodyLayer >= 0) motor.Motor.CollidableLayers &= ~(1 << bodyLayer);
                motor.Motor.CollidableLayers &= ~(1 << gameObject.layer);
            }
        }
    }
}
