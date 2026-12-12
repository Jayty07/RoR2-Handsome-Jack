using EntityStates;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// Self-Destruct Protocol on one robot: dash at the marked target (or the nearest enemy), then explode
    /// for 500% of the robot's damage in 7 m. Runs on the robot's "Body" state machine; server is the authority.
    /// </summary>
    public class RobotSelfDestructDash : BaseState
    {
        public CharacterBody target; // server only
        private bool exploded;
        private AudioSource suicideLoop;

        public override void OnExit()
        {
            Runtime.HJSounds.Stop(ref suicideLoop);
            if (fixedAge > 0.15f) Runtime.HJSounds.Play("Mon_EXP_Loader_Suicide_Explode", transform.position);
            base.OnExit();
        }

        public override void OnEnter()
        {
            base.OnEnter();
            // Borderlands 2's EXP Loader suicide run: start, then the beeping loop until it blows.
            Runtime.HJSounds.PlayOr("Mon_EXP_Loader_Suicide_Start", gameObject, "Play_commando_M2_grenade_beep");
            suicideLoop = Runtime.HJSounds.Loop("Mon_EXP_Loader_Suicide_Loop", transform, 0.9f);
            var player = Runtime.HJAnimPlayer.Find(gameObject);
            if (player && player.Ready) player.StopAction(0.1f);   // the sprint comes from locomotion, like an EXP Loader's charge
            else
            {
                var animator = GetModelAnimator();
                if (animator)
                {
                    int layer = animator.GetLayerIndex("Body");
                    if (layer >= 0 && animator.HasState(layer, Animator.StringToHash("ChargeLoop"))) PlayAnimation("Body", "ChargeLoop");
                }
            }
            if (NetworkServer.active && characterBody.master)
            {
                var ai = characterBody.master.GetComponent<BaseAI>();
                if (ai) ai.enabled = false;
            }
            if (!target) target = NearestEnemy();
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!isAuthority || exploded) return;

            if (!target || !target.healthComponent || !target.healthComponent.alive) target = NearestEnemy();
            Vector3 dir = target ? (target.corePosition - characterBody.corePosition) : characterDirection.forward;
            float distance = dir.magnitude;
            dir = dir.normalized;

            if (characterMotor)
            {
                var flat = new Vector3(dir.x, 0f, dir.z).normalized;
                characterMotor.rootMotion += flat * Tuning.SelfDestructDashSpeed * Time.fixedDeltaTime;
                if (characterDirection) characterDirection.forward = flat;
            }
            else if (rigidbody)
            {
                rigidbody.velocity = dir * Tuning.SelfDestructDashSpeed;
            }

            if ((target && distance <= Tuning.SelfDestructTriggerDistance) || fixedAge >= Tuning.SelfDestructMaxDash)
                Explode();
        }

        private void Explode()
        {
            exploded = true;
            new BlastAttack
            {
                attacker = gameObject,
                inflictor = gameObject,
                teamIndex = GetTeam(),
                position = characterBody.corePosition,
                radius = Tuning.SelfDestructRadius,
                baseDamage = damageStat * Tuning.SelfDestructDamage,
                baseForce = 2000f,
                crit = RollCrit(),
                procCoefficient = 1f,
                falloffModel = BlastAttack.FalloffModel.None,
                attackerFiltering = AttackerFiltering.NeverHitSelf,
                damageType = DamageType.Generic
            }.Fire();
            HJEffects.Spawn(HJEffects.Explosion, characterBody.corePosition, Tuning.SelfDestructRadius);
            if (healthComponent) healthComponent.Suicide();
        }

        private CharacterBody NearestEnemy()
        {
            var search = new BullseyeSearch
            {
                teamMaskFilter = TeamMask.GetEnemyTeams(GetTeam()),
                searchOrigin = characterBody.corePosition,
                searchDirection = Vector3.forward,
                maxDistanceFilter = 60f,
                maxAngleFilter = 360f,
                sortMode = BullseyeSearch.SortMode.Distance,
                filterByLoS = false
            };
            search.RefreshCandidates();
            foreach (var hb in HandsomeJack.Components.HJTargets.Valid(search.GetResults()))
                if (hb && hb.healthComponent && hb.healthComponent.alive) return hb.healthComponent.body;
            return null;
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
    }
}
