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
    ///   1. Too far from Jack and nothing to fight -> walk back to him (robots never teleport to him).
    ///   2. Marked target within 60 m -> attack it.
    ///   3. Jack hit in the last 2 s -> attack whatever hit him.
    ///   4. Enemy within 40 m of Jack -> attack the nearest one.
    ///   5. Loaders only: nothing near Jack -> hunt the nearest enemy anywhere on the map (the leash is lifted while hunting).
    ///   6. Otherwise follow Jack (handled by the follow AI drivers).
    /// Sits on the robot's master next to BaseAI and overrides BaseAI's current enemy.
    /// Also Borderlands 2's ION formation (Anim_LoaderION_Start's Behavior_LeaderCommand ELT_Formation): while a friendly
    /// ION Loader has its bubble up nearby, other loaders (not EXP or ION Loaders) walk in under it.
    /// </summary>
    public class HJRobotBrain : MonoBehaviour
    {
        public bool selectTargets = true;
        public const string FormationDriverName = "IonFormation";
        public const float FormationRange = 25f;
        private AISkillDriver formationDriver;

        private CharacterMaster master;
        private BaseAI ai;
        private float timer;
        private AISkillDriver returnDriver;
        private bool searchedDriver;

        private void Awake()
        {
            master = GetComponent<CharacterMaster>();
            ai = GetComponent<BaseAI>();
            timer = Random.value * Tuning.AiTick;   // spread the robots' target searches across ticks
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
            // The Bazaar Between Time: nothing to fight, and the Newt must never be shot. Keep BaseAI from picking him too.
            if (HJTargets.PeacefulStage || (ai.currentEnemy.characterBody && HJTargets.IsNewt(ai.currentEnemy.characterBody)))
            {
                ai.currentEnemy.gameObject = null;
                ai.targetRefreshTimer = Tuning.AiTick + 0.1f;
                if (HJTargets.PeacefulStage) { Leash(body, leader, stationary, false); return; }
            }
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
            Formation(body);
            JumpJets(body, robot, target, leader);
            ai.targetRefreshTimer = Tuning.AiTick + 0.1f; // keep BaseAI from retargeting before our next tick
        }

        /// <summary>Lifts the walk-back-to-Jack driver while hunting. Robots no longer teleport, so this never returns true.</summary>
        private bool Leash(CharacterBody body, CharacterBody leader, bool stationary, bool hunting)
        {
            if (!searchedDriver)
            {
                searchedDriver = true;
                foreach (var d in GetComponents<AISkillDriver>()) if (d.customName == "ReturnToLeader") returnDriver = d;
            }
            if (!formationDriver) foreach (var d in GetComponents<AISkillDriver>()) if (d.customName == FormationDriverName) formationDriver = d;
            if (returnDriver) returnDriver.minDistance = hunting ? float.PositiveInfinity : Tuning.ReturnToLeaderDistance;
            // Robots no longer teleport to Jack when he gets far away; they walk back to him when there's nothing to fight.
            return false;
        }

        private float nextJump;

        /// <summary>
        /// Borderlands 2's jump jets: a loader that can't get at its target (up on a ledge it can't see over, or far away)
        /// or has fallen far behind Jack hops there. EXP Loaders, which have to reach their target to blow, always go.
        /// </summary>
        private void JumpJets(CharacterBody body, HJRobot robot, CharacterBody target, CharacterBody leader)
        {
            if (!robot) return;
            Vector3 goal;
            if (target)
            {
                var d = target.footPosition - body.footPosition;
                bool far = new Vector2(d.x, d.z).magnitude > 40f;
                bool above = d.y > 3.5f;
                bool blind = Physics.Linecast(body.corePosition + Vector3.up, target.corePosition, LayerIndex.world.mask, QueryTriggerInteraction.Ignore);
                if (!(far || (above && (blind || robot.type == RobotType.ExpLoader)))) return;
                goal = target.footPosition;
            }
            else if (leader) goal = leader.footPosition;
            else return;
            SkillStates.Robots.JumpJetPlanner.Consider(body, goal, ref nextJump);
        }

        /// <summary>Points the formation driver at the nearest friendly ION bubble within range that this robot isn't under yet.</summary>
        private void Formation(CharacterBody body)
        {
            if (!formationDriver) return;
            HJIonShield best = null; float bestD = FormationRange;
            var team = body.teamComponent ? body.teamComponent.teamIndex : TeamIndex.None;
            foreach (var s in HJIonShield.Active)
            {
                if (!s || !s.Up || s.Broken || s.Team != team || s.gameObject == body.gameObject) continue;
                float d = Vector3.Distance(s.Center, body.corePosition);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best)
            {
                ai.customTarget.gameObject = best.gameObject;
                formationDriver.minDistance = HJIonShield.BaseRadius * 0.55f;   // close enough once well inside
                formationDriver.maxDistance = FormationRange;
            }
            else
            {
                ai.customTarget.gameObject = null;
                formationDriver.minDistance = 0f;
                formationDriver.maxDistance = -1f;
            }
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
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults()))
                if (hb && hb.healthComponent && hb.healthComponent.alive && hb.healthComponent.body) return hb.healthComponent.body;
            return null;
        }

        private static bool IsAlive(CharacterBody b) => b && b.healthComponent && b.healthComponent.alive && HJTargets.Allowed(b);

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
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults()))
            {
                if (!hb || !hb.healthComponent || !hb.healthComponent.alive) continue;
                float d = (hb.transform.position - self.corePosition).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = hb; }
            }
            return best ? best.healthComponent.body : null;
        }
    }
}
