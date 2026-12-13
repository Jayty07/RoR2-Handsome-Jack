using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Content;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Army
{
    /// <summary>
    /// Finds a player's robots from networked bodies, so it works on clients as well as the host.
    /// Used by the HUD, the R&amp;D screen, Fast Travel targeting and Self-Destruct refunds.
    /// Walks the robot registry (not every body in the scene) and keeps the answer for the rest of the frame,
    /// since the HUD and R&amp;D screen ask several times a frame.
    /// </summary>
    internal static class ClientArmy
    {
        private static readonly List<CharacterBody> cache = new List<CharacterBody>();
        private static CharacterMaster cachedFor;
        private static int cachedFrame = -1;

        /// <summary>The owner's live robots. The list is shared and only valid until the next call for another owner.</summary>
        public static List<CharacterBody> Owned(CharacterMaster owner)
        {
            if (owner == cachedFor && cachedFrame == Time.frameCount && owner) return cache;
            cache.Clear();
            cachedFor = owner;
            cachedFrame = Time.frameCount;
            if (!owner) return cache;
            foreach (var robot in HJRobot.Instances)
            {
                var body = robot ? robot.body : null;
                if (!body) continue;
                var master = body.master;
                if (!master || !master.minionOwnership || master.minionOwnership.ownerMaster != owner) continue;
                if (!body.healthComponent || !body.healthComponent.alive) continue;
                cache.Add(body);
            }
            return cache;
        }

        public static int CapCount(CharacterMaster owner)
        {
            int n = 0;
            foreach (var b in Owned(owner))
                if (b.GetComponent<HJRobot>().countsTowardCap && !b.HasBuff(JackBuffs.ConstructorBuild)) n++;
            return n;
        }

        public static int SelfDestructCount(CharacterMaster owner)
        {
            int n = 0;
            foreach (var b in Owned(owner))
            {
                var t = b.GetComponent<HJRobot>().type;
                if (!t.IsConstructor() && t != RobotType.DigiJack) n++;
            }
            return n;
        }

        /// <summary>The robot nearest the crosshair direction, within range.</summary>
        public static CharacterBody NearestToCrosshair(CharacterMaster owner, Ray aim, float range)
        {
            CharacterBody best = null;
            float bestAngle = float.MaxValue;
            foreach (var body in Owned(owner))
            {
                if (body.GetComponent<HJRobot>().type == RobotType.DigiJack) continue;
                var to = body.corePosition - aim.origin;
                if (to.magnitude > range) continue;
                float angle = Vector3.Angle(aim.direction, to);
                if (angle < bestAngle) { bestAngle = angle; best = body; }
            }
            return best;
        }
    }
}
