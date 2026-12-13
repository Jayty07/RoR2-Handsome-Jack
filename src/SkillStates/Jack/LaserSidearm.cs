using EntityStates;
using EntityStates.Commando.CommandoWeapon;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using R2API;
using RoR2;
using UnityEngine;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Alt primary: continuous beam at 400% damage per second (100% every 0.25 s).
    /// Marks the target after 0.75 s of unbroken contact.
    /// </summary>
    public class LaserSidearm : JackSkillState
    {
        private float tickTimer;
        private CharacterBody contactTarget;
        private float contactTime;

        public override void OnEnter()
        {
            base.OnEnter();
            characterBody.SetAimTimer(2f);
            HoldAim(0.3f);   // the same locked-out arm as his pistol shots
            Util.PlaySound("Play_engi_R_walkingTurret_laser_start", gameObject);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            var ray = GetAimRay();
            StartAimMode(ray, 2f, false);
            HoldAim(0.3f);   // stays up while the beam fires, lowers 0.3 s after release

            if (isAuthority)
            {
                // Track how long the beam has stayed on the same enemy.
                var under = JackAim.EnemyUnderCrosshair(ray, Tuning.LaserRange, GetTeam());
                if (under && under == contactTarget) contactTime += Time.fixedDeltaTime;
                else { contactTarget = under; contactTime = 0f; }

                tickTimer -= Time.fixedDeltaTime;
                if (tickTimer <= 0f)
                {
                    tickTimer = Tuning.LaserTickInterval / attackSpeedStat;
                    Tick(ray, contactTarget && contactTime >= Tuning.LaserMarkContactTime);
                }

                if (!IsKeyDownAuthority()) outer.SetNextStateToMain();
            }
        }

        private void Tick(Ray ray, bool mark)
        {
            var bullet = new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = ray.origin,
                aimVector = ray.direction,
                minSpread = 0f,
                maxSpread = 0f,
                bulletCount = 1,
                damage = damageStat * Tuning.LaserTickDamage,
                damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.None,
                force = 0f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = RollCrit(),
                maxDistance = Tuning.LaserRange,
                muzzleName = "MuzzleRight",
                procCoefficient = 0.5f,
                radius = 0.3f,
                smartCollision = true,
                tracerEffectPrefab = FirePistol2.tracerEffectPrefab,
                hitEffectPrefab = FirePistol2.hitEffectPrefab
            };
            if (mark)
            {
                bullet.AddModdedDamageType(JackBuffs.MarkDamage);
                Barks.Say(BarkType.TargetMarked);
            }
            bullet.Fire();
        }

        public override void OnExit()
        {
            Util.PlaySound("Play_engi_R_walkingTurret_laser_end", gameObject);
            base.OnExit();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }
}
