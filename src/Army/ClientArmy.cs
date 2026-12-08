using System.Collections.Generic;
using System.Linq;
using HandsomeJack.Components;
using HandsomeJack.Content;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Army
{
    /// <summary>
    /// Finds a player's robots from networked bodies, so it works on clients as well as the host.
    /// Used by the HUD, Fast Travel targeting and Self-Destruct refunds.
    /// </summary>
    internal static class ClientArmy
    {
        public static IEnumerable<CharacterBody> Owned(CharacterMaster owner)
        {
            if (!owner) yield break;
            foreach (var body in CharacterBody.readOnlyInstancesList)
            {
                if (!body || !body.GetComponent<HJRobot>()) continue;
                var master = body.master;
                if (!master || !master.minionOwnership || master.minionOwnership.ownerMaster != owner) continue;
                if (!body.healthComponent || !body.healthComponent.alive) continue;
                yield return body;
            }
        }

        public static int CapCount(CharacterMaster owner) =>
            Owned(owner).Count(b => b.GetComponent<HJRobot>().countsTowardCap && !b.HasBuff(JackBuffs.ConstructorBuild));

        public static int SelfDestructCount(CharacterMaster owner) =>
            Owned(owner).Count(b =>
            {
                var t = b.GetComponent<HJRobot>().type;
                return t != RobotType.Constructor && t != RobotType.DigiJack;
            });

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
