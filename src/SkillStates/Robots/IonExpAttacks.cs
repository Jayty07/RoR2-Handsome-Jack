using EntityStates;
using HandsomeJack.Components;
using HandsomeJack.Runtime;
using RoR2;
using RoR2.Projectile;
using UnityEngine;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// The ION Loader's system link (AIDef_LoaderION Action_AttackLoop_9, range 768-4096 units): Anim_LoaderION_Start
    /// (Signal_SystemLink_Start: it spins its upper body and raises its arms, Ak_Play_Mon_Loader_Signal_01), then
    /// Anim_LoaderION_Loop 20 times at double speed with the bubble up, then Anim_LoaderION_Stop (Signal_02). It stands
    /// its ground the whole time. Being stunned or frozen, or the bubble soaking too much, cuts it short.
    /// </summary>
    public class IonSystemLink : RobotAttack
    {
        public const int Loops = 20;
        private float startLen, loopLen, stopLen, upUntil, exitAt;
        private bool raised, stopping;
        private HJIonShield shield;

        public override void OnEnter()
        {
            base.OnEnter();
            var player = HJAnimPlayer.Find(gameObject);
            startLen = player && player.Has("SystemLinkStart") ? player.Length("SystemLinkStart") : 1.9f;
            loopLen = (player && player.Has("SystemLinkLoop") ? player.Length("SystemLinkLoop") : 1.6f) / 2f;   // PlayRate 2
            stopLen = player && player.Has("SystemLinkStop") ? player.Length("SystemLinkStop") : 1.8f;
            upUntil = startLen + loopLen * Loops;
            exitAt = upUntil + stopLen;
            shield = GetComponent<HJIonShield>();
            PlayRobotAnim("SystemLinkStart");
            Sound("Mon_Loader_Signal_01");
            if (shield) shield.SpinUp();
            Plant();
        }

        private void Plant()
        {
            if (characterMotor)
            {
                characterMotor.walkSpeedPenaltyCoefficient = 0f;
                characterMotor.moveDirection = Vector3.zero;
            }
            if (inputBank) inputBank.moveVector = Vector3.zero;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            Plant();
            if (!raised && fixedAge >= startLen)
            {
                raised = true;
                var player = HJAnimPlayer.Find(gameObject);
                if (player && player.Ready && player.Has("SystemLinkLoop")) player.PlayAction("SystemLinkLoop", loopLen, 0.1f);
                if (shield) shield.Raise();
            }
            if (raised && !stopping && (fixedAge >= upUntil || (isAuthority && shield && shield.Broken)))
            {
                if (isAuthority && fixedAge < upUntil) exitAt = fixedAge + stopLen;   // broke early: wind down now
                BeginStop();
            }
            if (isAuthority && fixedAge >= exitAt) outer.SetNextStateToMain();
        }

        private void BeginStop()
        {
            stopping = true;
            if (shield) shield.Lower();
            PlayRobotAnim("SystemLinkStop");
            Sound("Mon_Loader_Signal_02");
        }

        public override void OnExit()
        {
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            if (shield) shield.Lower();
            if (!stopping) EndRobotAnim("SystemLinkStop");
            base.OnExit();
        }

        // Borderlands 2: a stun or knockback drops the bubble. Anything that can freeze or stun it ends the link.
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Pain;
    }

    /// <summary>
    /// The ION Loader's arm shot (Action_AnimAttack_152, 512-2048 units, fired on the move): a crackling shock ball from
    /// its right arm (Projectile_Loader_EyeBlast at 4000 units/s), with Ak_Play_Mon_Loader_ION_Shock_Fire.
    /// </summary>
    public class IonArmShot : RobotAttack
    {
        private float duration;
        private bool fired;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = 0.8f / attackSpeedStat;
            var p = HJAnimPlayer.Find(gameObject);
            if (p) p.MarkCombat();
            PlayRobotAnim("LaserLoop");
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!fired && fixedAge >= duration * 0.35f)
            {
                fired = true;
                Sound("Mon_Loader_ION_Shock_Fire", "Play_mage_m1_shoot");
                if (isAuthority && LoaderProjectiles.EyeBlast)
                {
                    var ray = GetAimRay();
                    // Out of the tip of one of its tesla-coil arms (ElectricalCoil), aimed where the AI is looking.
                    var muzzle = FindModelChild("Muzzle");
                    var from = HandsomeJack.Runtime.HJMuzzles.Point(gameObject, "Coil", Random.Range(0, 2),
                        muzzle ? muzzle.position : characterBody.corePosition + ray.direction);
                    var dir = ray.GetPoint(30f) - from;
                    ProjectileManager.instance.FireProjectile(new FireProjectileInfo
                    {
                        projectilePrefab = LoaderProjectiles.EyeBlast,
                        position = from,
                        rotation = Util.QuaternionSafeLookRotation(dir.sqrMagnitude > 0.01f ? dir : ray.direction),
                        owner = gameObject,
                        damage = damageStat * 1.6f,
                        force = 800f,
                        crit = RollCrit(),
                        useSpeedOverride = true,
                        speedOverride = 40f
                    });
                }
            }
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            EndRobotAnim("LaserStop");
            base.OnExit();
        }
    }

    /// <summary>
    /// The EXP Loader priming itself (Anim_LoaderEXP_SelfDestructLegs: Signal_Suicide at 0.75 speed). It stops, throws its
    /// arms down and its core lights; from then on it's a bomb, eye red and beeping, sprinting at its target.
    /// </summary>
    public class ExpPrime : RobotAttack
    {
        private float duration;

        public override void OnEnter()
        {
            base.OnEnter();
            var player = HJAnimPlayer.Find(gameObject);
            duration = (player && player.Has("SignalSuicide") ? player.Length("SignalSuicide") : 1.13f) / 0.75f;
            PlayRobotAnim("SignalSuicide", duration);
            var fx = GetComponent<HJExpLoaderFx>();
            if (fx) fx.Prime();
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 0.1f;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }

        public override void OnExit()
        {
            if (characterMotor) characterMotor.walkSpeedPenaltyCoefficient = 1f;
            base.OnExit();
        }

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Pain;
    }
}
