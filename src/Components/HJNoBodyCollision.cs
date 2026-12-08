using System.Collections.Generic;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Jack's robots don't body-block players: character motors ignore trigger colliders, so the robot's body capsule is
    /// a trigger and its own motor doesn't treat characters as solid. Players walk straight through robots.
    ///
    /// Robots still keep out of each other's space so they don't stack up: every physics tick each robot steps out of any
    /// other robot it overlaps (its share of the overlap, by root motion). A robot that can't move (planted in siege
    /// mode, or a Constructor) is an obstacle the others slide around. Hurtboxes are separate colliders, so robots can still
    /// be shot, targeted and hit.
    /// </summary>
    public class HJNoBodyCollision : MonoBehaviour
    {
        private static readonly List<HJNoBodyCollision> all = new List<HJNoBodyCollision>();

        private CharacterBody body;
        private CharacterMotor motor;
        private HJRobot robot;

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        private void Start()
        {
            body = GetComponent<CharacterBody>();
            motor = GetComponent<CharacterMotor>();
            robot = GetComponent<HJRobot>();
            foreach (var c in GetComponents<CapsuleCollider>()) c.isTrigger = true;
            if (motor && motor.Motor)
            {
                int bodyLayer = LayerMask.NameToLayer("Body");
                if (bodyLayer >= 0) motor.Motor.CollidableLayers &= ~(1 << bodyLayer);
                motor.Motor.CollidableLayers &= ~(1 << gameObject.layer);
            }
        }

        private bool Alive => body && body.healthComponent && body.healthComponent.alive;
        private bool Immovable => !motor || (robot && robot.stationary) || motor.walkSpeedPenaltyCoefficient <= 0f;
        private float Radius => body ? Mathf.Max(0.3f, body.radius) : 0.5f;

        private void FixedUpdate()
        {
            if (!Alive || Immovable || !body.hasEffectiveAuthority) return;
            var me = body.footPosition;
            var push = Vector3.zero;
            foreach (var other in all)
            {
                if (other == this || !other || !other.Alive) continue;
                var them = other.body.footPosition;
                var d = me - them;
                if (Mathf.Abs(d.y) > Mathf.Max(Radius, other.Radius) * 3f) continue; // different floor
                d.y = 0f;
                float min = Radius + other.Radius;
                float dist = d.magnitude;
                if (dist >= min) continue;
                if (dist < 0.01f) { d = Quaternion.Euler(0f, (GetInstanceID() * 37) % 360, 0f) * Vector3.forward; dist = 0.01f; }
                float share = other.Immovable ? 1f : 0.5f;
                push += d / dist * (min - dist) * share;
            }
            if (push.sqrMagnitude > 0f) motor.rootMotion += Vector3.ClampMagnitude(push, 0.5f);
        }
    }
}
