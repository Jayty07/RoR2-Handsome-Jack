using EntityStates;
using EntityStates.Commando.CommandoWeapon;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using R2API;
using RoR2;
using UnityEngine;

namespace HandsomeJack.SkillStates.Jack
{
    /// <summary>
    /// Primary: 3-round burst at 3 x 120% damage. Each hit applies Marked for Termination for 4 s,
    /// and robots switch to the most recently marked enemy. The Digi-Jack decoy fires the same burst without marking.
    /// </summary>
    public class ExecutiveOrder : JackSkillState
    {
        private float duration, interval;
        private int fired;
        private bool isJack;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = Tuning.ExecutiveOrderDuration / attackSpeedStat;
            interval = Tuning.ExecutiveOrderInterval / attackSpeedStat;
            isJack = characterBody && characterBody.GetComponent<JackArmyController>();
            characterBody.SetAimTimer(2f);
            PlayGesture("ExecutiveOrder", "ExecutiveOrder.playbackRate", Mathf.Max(duration, 0.9f), fallbackState: "FirePistol, Right");   // BL2 Taunt_Var1 point
            Fire();
        }

        private void Fire()
        {
            fired++;
            var ray = GetAimRay();
            StartAimMode(ray, 2f, false);
            const string muzzle = "MuzzleRight"; // Jack fires one-handed; the clip has a recoil kick per shot
            Util.PlaySound("Play_commando_M1", gameObject);
            if (FirePistol2.muzzleEffectPrefab) EffectManager.SimpleMuzzleFlash(FirePistol2.muzzleEffectPrefab, gameObject, muzzle, false);

            if (!isAuthority) return;
            var bullet = new BulletAttack
            {
                owner = gameObject,
                weapon = gameObject,
                origin = ray.origin,
                aimVector = ray.direction,
                minSpread = 0f,
                maxSpread = characterBody.spreadBloomAngle,
                bulletCount = 1,
                damage = damageStat * Tuning.ExecutiveOrderDamage,
                damageColorIndex = DamageColorIndex.Default,
                damageType = DamageType.Generic,
                falloffModel = BulletAttack.FalloffModel.DefaultBullet,
                force = 100f,
                hitMask = LayerIndex.CommonMasks.bullet,
                isCrit = RollCrit(),
                maxDistance = Tuning.ExecutiveOrderRange,
                muzzleName = muzzle,
                procCoefficient = 1f,
                radius = 0.4f,
                smartCollision = true,
                tracerEffectPrefab = FirePistol2.tracerEffectPrefab,
                hitEffectPrefab = FirePistol2.hitEffectPrefab
            };
            if (isJack) bullet.AddModdedDamageType(JackBuffs.MarkDamage);
            bullet.Fire();
            characterBody.AddSpreadBloom(0.4f);

            if (isJack && fired == 1 && JackAim.EnemyUnderCrosshair(ray, Tuning.ExecutiveOrderRange, GetTeam()))
                Barks.Say(BarkType.TargetMarked);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (fired < Tuning.ExecutiveOrderBullets && fixedAge >= interval * fired) Fire();
            if (isAuthority && fired >= Tuning.ExecutiveOrderBullets && fixedAge >= duration) outer.SetNextStateToMain();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
    }

    internal static class JackAim
    {
        /// <summary>The enemy body under the crosshair, if any.</summary>
        public static CharacterBody EnemyUnderCrosshair(Ray ray, float range, TeamIndex myTeam)
        {
            int mask = LayerIndex.entityPrecise.mask | LayerIndex.world.mask;
            if (!Physics.Raycast(ray, out var hit, range, mask, QueryTriggerInteraction.Ignore)) return null;
            var hurtBox = hit.collider.GetComponent<HurtBox>();
            if (!hurtBox || !hurtBox.healthComponent) return null;
            var body = hurtBox.healthComponent.body;
            if (!body || !body.teamComponent || body.teamComponent.teamIndex == myTeam) return null;
            return body;
        }
    }
}
