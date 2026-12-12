using EntityStates;
using HandsomeJack.Components;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// A Hyperion turret's burst (GD_BigLoaderTurret: BigLoaderTurret_WeaponType). Up to six shots, one every 0.15 s, each
    /// 35% damage with 1 degree of spread, from the end of the main gun's barrel; 2-3 s between bursts (the skill's
    /// cooldown). Fires only once the turret has swung its gun onto the target; Mon_Ultimate_Bunker_Turret_Shot.
    /// </summary>
    public class TurretBurst : RobotAttack
    {
        protected virtual int MinShots => 3;
        protected virtual int MaxShots => 6;
        protected virtual float Coefficient => 0.35f;
        protected virtual float Range => 80f;
        protected const float FireRate = 0.15f, Spread = 1f, MaxWait = 1.5f;

        private int shots, fired;
        private float next, waited;
        private static GameObject tracer, impact;

        public override void OnEnter()
        {
            base.OnEnter();
            shots = Random.Range(MinShots, MaxShots + 1);
            if (!tracer)
            {
                tracer = RocketVolley.SiegeTracer();   // Part_Hyperion_Tracer_Big
                impact = EntityStates.Commando.CommandoWeapon.FirePistol2.hitEffectPrefab;
            }
        }

        protected virtual void ShotSound() => Sound("Mon_Ultimate_Bunker_Turret_Shot", "Play_commando_M1", 0.75f);

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            var rig = HJTurretRig.Of(gameObject);
            if (fired == 0 && rig && !rig.OnTarget)
            {
                // Still swinging round: wait for the barrel to come on target (or give up).
                waited += Time.fixedDeltaTime;
                if (isAuthority && waited > MaxWait) outer.SetNextStateToMain();
                return;
            }
            if (fired < shots && fixedAge >= next)
            {
                next = fixedAge + FireRate / attackSpeedStat;
                fired++;
                Fire();
            }
            if (isAuthority && fired >= shots && fixedAge >= next) outer.SetNextStateToMain();
        }

        private void Fire()
        {
            ShotSound();
            if (!isAuthority) return;
            var ray = GetAimRay();
            var muzzle = HJMuzzles.Point(gameObject, "Gun", 0, characterBody.corePosition + ray.direction * 0.6f);
            // Converge on what the turret is looking at.
            var at = Physics.Raycast(ray, out var hit, Range, LayerIndex.world.mask | LayerIndex.entityPrecise.mask, QueryTriggerInteraction.Ignore)
                ? hit.point : ray.GetPoint(Range);
            var dir = at - muzzle;
            new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = muzzle,
                aimVector = dir.sqrMagnitude > 0.01f ? dir.normalized : ray.direction,
                minSpread = 0f,
                maxSpread = Spread,
                bulletCount = 1,
                damage = damageStat * Coefficient,
                damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.DefaultBullet,
                force = 120f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = RollCrit(),
                maxDistance = Range + 5f,
                procCoefficient = 0.5f,
                radius = 0.25f,
                smartCollision = true,
                tracerEffectPrefab = tracer,
                hitEffectPrefab = impact
            }.Fire();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }

    /// <summary>
    /// The Constructor's own turret (GD_ConstructorTurret: ConstructorTurret_WeaponType): bursts of 4-8 shots at 150%,
    /// 0.15 s apart, 0.5-1.5 s between bursts. Sounds as BL2 wires them: Mon_Loader_Eye_Attack_Fire with a
    /// Wep_SMG_Tediore_Shot_Release tail.
    /// </summary>
    public class ConstructorTurretBurst : TurretBurst
    {
        protected override int MinShots => 4;
        protected override int MaxShots => 8;
        protected override float Coefficient => 1.5f;

        protected override void ShotSound()
        {
            Sound("Mon_Loader_Eye_Attack_Fire", "Play_commando_M1", 0.7f);
            Sound("Wep_SMG_Tediore_Shot_Release", null, 0.5f);
        }
    }
}
