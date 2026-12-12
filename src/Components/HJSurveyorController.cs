using HandsomeJack.Army;
using HandsomeJack.Hooks;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Repair Surveyor behavior from Borderlands 2: repairs the most damaged robot nearby for 4% of its max health
    /// per second, digistructs lost limbs back on, and now and then drops a shock bomb. Server only.
    /// </summary>
    public class HJSurveyorController : MonoBehaviour
    {
        private CharacterBody body;
        private float repairTimer, bombTimer;

        private void Awake() => body = GetComponent<CharacterBody>();

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !body || !body.master || !body.healthComponent || !body.healthComponent.alive) return;
            var owner = body.master.minionOwnership ? body.master.minionOwnership.ownerMaster : null;
            var army = ArmyRegistry.Find(owner);
            if (army == null) return;

            float dt = Time.fixedDeltaTime;
            repairTimer -= dt;
            bombTimer -= dt;

            if (repairTimer <= 0f)
            {
                repairTimer = 1f;
                Repair(army);
            }
            if (bombTimer <= 0f)
            {
                bombTimer = Tuning.SurveyorBombInterval;
                ShockBomb();
            }
        }

        private void Repair(JackArmy army)
        {
            CharacterBody worst = null;
            float worstFraction = 1f;
            float range2 = Tuning.SurveyorRepairRange * Tuning.SurveyorRepairRange;
            foreach (var r in army.robots)
            {
                var b = r.Body;
                if (!b || b == body || !b.healthComponent || !b.healthComponent.alive) continue;
                if ((b.corePosition - body.corePosition).sqrMagnitude > range2) continue;
                bool limbless = b.HasBuff(Content.JackBuffs.LegLost) || b.HasBuff(Content.JackBuffs.ArmLost);
                float f = b.healthComponent.combinedHealthFraction - (limbless ? 1f : 0f); // limb repairs come first
                if (f < worstFraction) { worstFraction = f; worst = b; }
            }
            if (!worst) return;

            worst.healthComponent.Heal(worst.healthComponent.fullHealth * Tuning.SurveyorRepairFraction, default(ProcChainMask), true);
            // AIDef_ProbeRepair: repair beam start, the "repairing" chirp now and then, and the Repair animation.
            Runtime.HJSounds.Play("Mon_Probe_Repair_Beam_Start", transform, 0.7f);
            if (Random.value < 0.25f) Runtime.HJSounds.Play("Mon_Probe_Vox_Repair", transform, 0.8f);
            var player = Runtime.HJAnimPlayer.Find(gameObject);
            if (player && player.Ready) player.PlayAction("Repair", 0.9f);
            LimbSystem.RepairOneLimb(worst);
        }

        private void ShockBomb()
        {
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(body.teamComponent.teamIndex),
                searchOrigin = body.corePosition,
                searchDirection = Vector3.down,
                maxDistanceFilter = Tuning.SurveyorBombRange,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = true
            };
            search.RefreshCandidates();
            HurtBox target = null;
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults())) { target = hb; break; }
            if (!target) return;

            new BlastAttack
            {
                attacker = gameObject,
                inflictor = gameObject,
                teamIndex = body.teamComponent.teamIndex,
                position = target.transform.position,
                radius = Tuning.SurveyorBombRadius,
                baseDamage = body.damage * Tuning.SurveyorBombDamage,
                baseForce = 0f,
                crit = body.RollCrit(),
                procCoefficient = 0.5f,
                falloffModel = BlastAttack.FalloffModel.None,
                attackerFiltering = AttackerFiltering.NeverHitSelf,
                damageType = DamageType.Shock5s
            }.Fire();
            HJEffects.Spawn(HJEffects.Explosion, target.transform.position, Tuning.SurveyorBombRadius);
            Runtime.HJSounds.Play("Mon_Probe_Swoop_Blast", target.transform.position);
        }
    }
}
