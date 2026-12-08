using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Target selection from the design doc, re-run every 0.5 s on the server:
    ///   1. More than 80 m from Jack -> teleport next to him.
    ///   2. Marked target within 60 m -> attack it.
    ///   3. Jack hit in the last 2 s -> attack whatever hit him.
    ///   4. Enemy within 40 m of Jack -> attack the nearest one.
    ///   5. Loaders only: nothing near Jack -> hunt the nearest enemy anywhere on the map (the leash is lifted while hunting).
    ///   6. Otherwise follow Jack (handled by the follow AI drivers).
    /// Sits on the robot's master next to BaseAI and overrides BaseAI's current enemy.
    /// </summary>
    public class HJRobotBrain : MonoBehaviour
    {
        public bool selectTargets = true;

        private CharacterMaster master;
        private BaseAI ai;
        private float timer;
        private AISkillDriver returnDriver;
        private bool searchedDriver;

        private void Awake()
        {
            master = GetComponent<CharacterMaster>();
            ai = GetComponent<BaseAI>();
        }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !ai || !ai.enabled) return;
            timer -= Time.fixedDeltaTime;
            if (timer > 0f) return;
            timer = Tuning.AiTick;
            Think();
        }

        private void Think()
        {
            var body = master.GetBody();
            if (!body) return;
            var robot = body.GetComponent<HJRobot>();
            if (robot && robot.selfDestructing) return;

            var ownerMaster = master.minionOwnership ? master.minionOwnership.ownerMaster : null;
            var leader = ownerMaster ? ownerMaster.GetBody() : null;
            if (!leader) return;

            bool stationary = robot && robot.stationary;
            if (!selectTargets) { Leash(body, leader, stationary, false); return; }

            var army = ArmyRegistry.Find(ownerMaster);
            CharacterBody target = null;

            // 2. Mark
            if (army != null && IsAlive(army.currentMark) && army.currentMark.HasBuff(JackBuffs.Mark)
                && Vector3.Distance(body.corePosition, army.currentMark.corePosition) <= Tuning.MarkFollowRange)
                target = army.currentMark;

            // 3. Defend Jack
            if (!target && army != null && IsAlive(army.lastAttacker) && Time.time - army.lastAttackedTime <= Tuning.DefendWindow)
                target = army.lastAttacker;

            // 4. Nearest enemy around Jack
            if (!target) target = NearestEnemyNear(leader, body);

            // 5. Loaders hunt: the nearest enemy anywhere on the map.
            bool hunting = false;
            if (!target && robot && robot.type.IsLoader())
            {
                target = NearestEnemy(body.corePosition, Tuning.HuntRadius, body);
                hunting = target;
            }

            // 1. Leash (skipped while hunting, so a loader can cross the map to a fight)
            if (Leash(body, leader, stationary, hunting)) return;

            // 6. Nothing to fight: clear the enemy so the follow drivers take over.
            ai.currentEnemy.gameObject = target ? target.gameObject : null;
            ai.targetRefreshTimer = Tuning.AiTick + 0.1f; // keep BaseAI from retargeting before our next tick
        }

        /// <summary>Teleports a robot back to Jack when it's too far and not hunting. Also lifts the walk-back-to-Jack
        /// driver while hunting. Returns true if it teleported.</summary>
        private bool Leash(CharacterBody body, CharacterBody leader, bool stationary, bool hunting)
        {
            if (!searchedDriver)
            {
                searchedDriver = true;
                foreach (var d in GetComponents<AISkillDriver>()) if (d.customName == "ReturnToLeader") returnDriver = d;
            }
            if (returnDriver) returnDriver.minDistance = hunting ? float.PositiveInfinity : Tuning.ReturnToLeaderDistance;
            if (stationary || hunting || Vector3.Distance(body.footPosition, leader.footPosition) <= Tuning.LeashTeleportDistance) return false;
            #pragma warning disable CS0618 // the replacement overload named in the warning is not public in this game version
            TeleportHelper.TeleportBody(body, AimPoint.Ring(leader.footPosition, 3f, 6f));
            #pragma warning restore CS0618
            return true;
        }

        private static CharacterBody NearestEnemy(Vector3 origin, float radius, CharacterBody self)
        {
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(self.teamComponent.teamIndex),
                searchOrigin = origin,
                searchDirection = Vector3.forward,
                maxDistanceFilter = radius,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = false,
                filterByDistinctEntity = true
            };
            search.RefreshCandidates();
            foreach (var hb in search.GetResults())
                if (hb && hb.healthComponent && hb.healthComponent.alive && hb.healthComponent.body) return hb.healthComponent.body;
            return null;
        }

        private static bool IsAlive(CharacterBody b) => b && b.healthComponent && b.healthComponent.alive;

        private static CharacterBody NearestEnemyNear(CharacterBody leader, CharacterBody self)
        {
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(self.teamComponent.teamIndex),
                searchOrigin = leader.corePosition,
                searchDirection = Vector3.forward,
                maxDistanceFilter = Tuning.NearbyEnemyRadius,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = false,
                filterByDistinctEntity = true
            };
            search.RefreshCandidates();

            HurtBox best = null;
            float bestDist = float.MaxValue;
            foreach (var hb in search.GetResults())
            {
                if (!hb || !hb.healthComponent || !hb.healthComponent.alive) continue;
                float d = (hb.transform.position - self.corePosition).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = hb; }
            }
            return best ? best.healthComponent.body : null;
        }
    }
}
