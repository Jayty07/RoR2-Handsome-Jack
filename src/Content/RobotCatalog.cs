using System.Linq;
using System;
using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Modules;
using RoR2;
using RoR2.CharacterAI;
using RoR2.Skills;
using UnityEngine;

namespace HandsomeJack.Content
{
    public enum RobotType { GunLoader, ExpLoader, WarLoader, BulLoader, IonLoader, Surveyor, DigiJack, BadassLoader, SuperBadassLoader, Constructor, BadassConstructor, Saturn, Turret, ConstructorTurret }

    public static class RobotTypes
    {
        public static bool IsConstructor(this RobotType t) => t == RobotType.Constructor || t == RobotType.BadassConstructor;
        public static bool IsTurret(this RobotType t) => t == RobotType.Turret || t == RobotType.ConstructorTurret;
        public static bool IsLoader(this RobotType t) => t != RobotType.Surveyor && t != RobotType.DigiJack && !t.IsConstructor() && !t.IsTurret();
    }

    internal class RobotDef
    {
        public RobotType type;
        public string token;
        public GameObject body;
        public GameObject master;
        public bool countsTowardCap;
        public int unlockClearance;
    }

    /// <summary>
    /// The ten units from the roster table. Each is a cloned vanilla body (placeholder look: tinted and rescaled)
    /// with the doc's stats, attacks and AI. If the asset bundle has "mdlHJ&lt;Name&gt;", that model replaces the placeholder.
    /// </summary>
    internal static class RobotCatalog
    {
        private static readonly Dictionary<RobotType, RobotDef> defs = new Dictionary<RobotType, RobotDef>();
        public static RobotDef Get(RobotType type) => defs.TryGetValue(type, out var d) ? d : null;

        private const string GolemBody = "Prefabs/CharacterBodies/GolemBody";
        private const string GolemMaster = "Prefabs/CharacterMasters/GolemMaster";

        private static readonly Color HyperionYellow = new Color(1f, 0.82f, 0.15f);

        public static void Init()
        {
            float k = JackConfig.RobotDamageCoefficient.Value;

            // ---- Loaders (Golem placeholder) ----
            Loader(RobotType.GunLoader, "GunLoader", hp: 160, dmg: 8 * k, speed: 2.5f, armor: 0, shield: 0, scale: 0.75f,
                tint: HyperionYellow, primary: JackSkills.RifleBurst, secondary: null, clearance: 1, limbs: true,
                attack: m => Attack(m, SkillSlot.Primary, 35f, AISkillDriver.MovementType.StrafeMovetarget));

            var exp = Loader(RobotType.ExpLoader, "ExpLoader", hp: 80, dmg: 10 * k, speed: 2.5f, armor: 0, shield: 0, scale: 0.6f,
                tint: new Color(1f, 0.35f, 0.2f), primary: JackSkills.ExpExplode, secondary: JackSkills.ExpLeap, clearance: 2, limbs: false,
                attack: m =>
                {
                    // Borderlands 2's EXP Loader (AIDef_LoaderEXP): explode within 386 units, prime itself (Signal_Suicide)
                    // once a target is near, leap at the target within 1024 units (45-degree arc), and sprint at it the
                    // rest of the time.
                    Attack(m, SkillSlot.Primary, 3.86f, AISkillDriver.MovementType.ChaseMoveTarget, sprint: true);
                    Prefabs.Driver(m, "Prime", d =>
                    {
                        d.skillSlot = SkillSlot.Utility; d.requireSkillReady = true;
                        d.minDistance = 3.86f; d.maxDistance = 20f;
                        d.movementType = AISkillDriver.MovementType.Stop;
                        d.selectionRequiresTargetLoS = true;
                    });
                    Prefabs.Driver(m, "Leap", d =>
                    {
                        d.skillSlot = SkillSlot.Secondary; d.requireSkillReady = true;
                        d.minDistance = 3.86f; d.maxDistance = 10.24f;
                        d.movementType = AISkillDriver.MovementType.ChaseMoveTarget; d.shouldSprint = true;
                        d.selectionRequiresTargetLoS = true;
                    });
                    Prefabs.Driver(m, "SuicideSprint", d =>
                    {
                        d.skillSlot = SkillSlot.None; d.minDistance = 3.86f;
                        d.movementType = AISkillDriver.MovementType.ChaseMoveTarget; d.shouldSprint = true;
                    });
                }, grenade: false);
            Prefabs.SetFamily(exp.body, SkillSlot.Utility, Prefabs.Family("HJExpLoaderPrime", JackSkills.ExpPrime));
            exp.body.AddComponent<HJExpLoaderFx>();

            // Borderlands 2's WAR Loader (AIDef_LoaderWAR): stomp up close, eye blast at mid range, siege-mode railgun from afar.
            var war = Loader(RobotType.WarLoader, "WarLoader", hp: 320, dmg: 14 * k, speed: 2.3f, armor: 10, shield: 0, scale: 0.95f,
                tint: new Color(0.55f, 0.6f, 0.65f), primary: JackSkills.RocketVolley, secondary: JackSkills.LoaderEyeBlast, clearance: 3, limbs: true,
                attack: m =>
                {
                    Stomp(m, SkillSlot.Utility);
                    Ranged(m, "Siege", SkillSlot.Primary, 10.24f, 40.96f);
                    Ranged(m, "EyeBlast", SkillSlot.Secondary, 5.12f, 30.72f);
                }, grenade: false);
            Prefabs.SetFamily(war.body, SkillSlot.Utility, Prefabs.Family("HJWarLoaderStomp", JackSkills.HeavySlam));

            var bul = Loader(RobotType.BulLoader, "BulLoader", hp: 500, dmg: 6 * k, speed: 2.4f, armor: 15, shield: 150, scale: 1.0f,
                tint: new Color(0.3f, 0.45f, 0.9f), primary: JackSkills.BulShotgun, secondary: null, clearance: 4, limbs: true,
                attack: m => Attack(m, SkillSlot.Primary, 15f, AISkillDriver.MovementType.ChaseMoveTarget));
            AddTaunt(bul.body, Tuning.BulTauntRadius, Tuning.BulTauntInterval);
            bul.body.AddComponent<HJBulShield>();   // Borderlands 2's riot shield

            // Borderlands 2's ION Loader (AIDef_LoaderION): punches up close (Melee_L/R within 256 units), raises its
            // system-link bubble at 768-4096 units, and otherwise fires shock balls from its arm on the move (512-2048)
            // or from its eye. No grenades: both its arms are tesla coils.
            var ion = Loader(RobotType.IonLoader, "IonLoader", hp: 220, dmg: 10 * k, speed: 2.0f, armor: 0, shield: 0, scale: 0.8f,
                tint: new Color(0.35f, 0.9f, 1f), primary: JackSkills.IonArmShot, secondary: JackSkills.LoaderEyeBlast, clearance: 5, limbs: true,
                attack: m =>
                {
                    Prefabs.Driver(m, "Melee", d =>
                    {
                        d.skillSlot = SkillSlot.Special; d.requireSkillReady = true;
                        d.maxDistance = 2.56f;
                        d.movementType = AISkillDriver.MovementType.ChaseMoveTarget;
                    });
                    Prefabs.Driver(m, "SystemLink", d =>
                    {
                        d.skillSlot = SkillSlot.Utility; d.requireSkillReady = true;
                        d.minDistance = 7.68f; d.maxDistance = 40.96f;
                        d.movementType = AISkillDriver.MovementType.Stop;
                        d.selectionRequiresTargetLoS = true;
                    });
                    Prefabs.Driver(m, "ArmShot", d =>
                    {
                        d.skillSlot = SkillSlot.Primary; d.requireSkillReady = true;
                        d.minDistance = 5.12f; d.maxDistance = 20.48f;
                        d.movementType = AISkillDriver.MovementType.StrafeMovetarget;
                        d.selectionRequiresTargetLoS = true;
                    });
                    Ranged(m, "EyeBlast", SkillSlot.Secondary, 2.56f, 30.72f);
                }, grenade: false);
            Prefabs.SetFamily(ion.body, SkillSlot.Utility, Prefabs.Family("HJIonLoaderSystemLink", JackSkills.IonSystemLink));
            Prefabs.SetFamily(ion.body, SkillSlot.Special, Prefabs.Family("HJIonLoaderMelee", JackSkills.ArmlessSwipe));
            ion.body.AddComponent<HJIonShield>();

            // ---- Heavies ----
            // Borderlands 2's Badass Loader (AIDef_LoaderBadass): stomp, eye blast, back-pod rockets and siege-mode railgun.
            var badass = Loader(RobotType.BadassLoader, "BadassLoader", hp: 1200, dmg: 20 * k, speed: 2.25f, armor: 20, shield: 0, scale: 1.4f,
                tint: new Color(0.9f, 0.55f, 0.1f), primary: JackSkills.LoaderEyeBlast, secondary: JackSkills.HeavySlam, clearance: 4, limbs: true,
                attack: m =>
                {
                    Stomp(m, SkillSlot.Secondary);
                    Siege(m);
                    Ranged(m, "BackPod", SkillSlot.Special, 11f, 40f);
                    Ranged(m, "EyeBlast", SkillSlot.Primary, 5.12f, 30.72f);
                }, countsTowardCap: false, grenade: false);
            Prefabs.SetFamily(badass.body, SkillSlot.Special, Prefabs.Family("HJBadassLoaderBackPod", JackSkills.LoaderBackPod));

            var superBadass = Loader(RobotType.SuperBadassLoader, "SuperBadassLoader", hp: 3000, dmg: 30 * k, speed: 2.15f, armor: 30, shield: 0, scale: 1.8f,
                tint: new Color(0.85f, 0.15f, 0.15f), primary: JackSkills.LoaderEyeBlast, secondary: JackSkills.SuperHeavySlam, clearance: 5, limbs: true,
                attack: m =>
                {
                    // Borderlands 2's Super Badass Loader (AIDef_LoaderSuperBadass): stomp, its own eye blast, and a six-barrel siege.
                    Stomp(m, SkillSlot.Secondary);
                    Siege(m);
                    Ranged(m, "EyeBlast", SkillSlot.Primary, 5.12f, 30.72f);
                }, countsTowardCap: false, grenade: false);
            // Badass and Super Badass Loaders plant into the same siege mode as the WAR Loader for their volley.
            foreach (var heavy in new[] { RobotType.BadassLoader, RobotType.SuperBadassLoader })
                Prefabs.SetFamily(defs[heavy].body, SkillSlot.Utility, Prefabs.Family("HJ" + heavy + "Siege", JackSkills.SiegeVolley));

            // Saturn (GD_LoaderUltimateBadass, "LoaderGiant"): the loader body at 5x scale with giant shoulder guns.
            // Secret: only rolls from the second loop on. Borderlands 2 ground speed 200 units/s.
            // Sized to his lore height: 40-50 ft (about 13.7 m standing).
            var saturn = Loader(RobotType.Saturn, "Saturn", hp: 9000, dmg: 40 * k, speed: 2.0f, armor: 40, shield: 0, scale: 6.4f,
                tint: new Color(0.25f, 0.25f, 0.3f), primary: JackSkills.SaturnGuns, secondary: JackSkills.SaturnStomp, clearance: 99, limbs: false,
                attack: m =>
                {
                    Stomp(m, SkillSlot.Secondary);
                    var stomp = m.GetComponents<AISkillDriver>().Last(); stomp.maxDistance = 13.2f;   // BL2: 1024 units for Saturn, scaled to his size
                    Ranged(m, "Missiles", SkillSlot.Utility, 20f, 40f);
                    Ranged(m, "Surveyors", SkillSlot.Special, 10.24f, 40.96f);
                    Ranged(m, "ArmGuns", SkillSlot.Primary, 10.24f, 40.96f);
                }, countsTowardCap: false, grenade: false);
            Prefabs.SetFamily(saturn.body, SkillSlot.Utility, Prefabs.Family("HJSaturnMissiles", JackSkills.SaturnMissiles));
            Prefabs.SetFamily(saturn.body, SkillSlot.Special, Prefabs.Family("HJSaturnSurveyors", JackSkills.SaturnSurveyors));
            saturn.body.AddComponent<HJSaturnController>();
            saturn.body.AddComponent<HJTurretHost>();   // his four gatlings are their own NPCs (GD_BigLoaderTurret)

            BuildSurveyor(k);
            BuildConstructor(k, RobotType.Constructor, "Constructor", "mdlHJConstructor", hp: 1500, dmg: 4 * k);
            // Borderlands 2's Badass Constructor: the same robot at twice the size, with red armour plating.
            BuildConstructor(k, RobotType.BadassConstructor, "BadassConstructor", "mdlHJBadassConstructor", hp: 4000, dmg: 6 * k);
            // BL2: BigLoaderTurret health x3, ConstructorTurret health x2 with a shield (Pool_Shields_Standard_EnemyUse).
            BuildTurret(RobotType.Turret, "Turret", "mdlHJTurret", hp: 450, dmg: 12 * k, shield: 0, primary: JackSkills.TurretBurst, range: 80f);
            BuildTurret(RobotType.ConstructorTurret, "ConstructorTurret", "mdlHJConstructorTurret", hp: 300, dmg: 8 * k, shield: 120, primary: JackSkills.ConstructorTurretBurst, range: 60f);
            BuildDigiJack();
        }

        // ---------- Builders ----------

        private static RobotDef Loader(RobotType type, string name, float hp, float dmg, float speed, float armor, float shield,
            float scale, Color tint, SkillDef primary, SkillDef secondary, int clearance, bool limbs, Action<GameObject> attack,
            bool countsTowardCap = true, bool grenade = true)
        {
            var body = Prefabs.Clone(GolemBody, "HJ" + name + "Body");
            SetupBody(body, type, name, hp, dmg, speed, armor, shield, limbs, stationary: false);
            // Our own death state: the Golem's removes the model, which left nothing to ragdoll.
            var death = body.GetComponent<CharacterDeathBehavior>();
            if (death) death.deathState = new EntityStates.SerializableEntityStateType(typeof(SkillStates.Robots.RobotDeath));
            var hb = HurtBox(name, 2.6f * scale, 0.6f * scale);
            if (!ModelSwap.TrySwap(body, "mdlHJ" + name, hb.h, hb.r, LoaderBones, requireAnimator: true))
            {
                Prefabs.Scale(body, scale);
                Prefabs.Tint(body, tint);
            }
            if (limbs) body.AddComponent<HJLimbAnimator>();
            var turn = body.GetComponent<CharacterDirection>();
            if (turn) turn.turnSpeed = 540f;

            Prefabs.EnsureStateMachine(body, "Weapon");
            Prefabs.SetFamily(body, SkillSlot.Primary, Prefabs.Family("HJ" + name + "Primary", primary));
            if (secondary) Prefabs.SetFamily(body, SkillSlot.Secondary, Prefabs.Family("HJ" + name + "Secondary", secondary));
            if (grenade) Prefabs.SetFamily(body, SkillSlot.Special, Prefabs.Family("HJ" + name + "Grenade", JackSkills.LoaderGrenade));

            var master = Prefabs.CloneMaster(GolemMaster, "HJ" + name + "Master", body);
            Prefabs.ClearDrivers(master);
            Prefabs.FastAim(master);
            master.AddComponent<HJRobotBrain>();
            Prefabs.LeashDriver(master);
            // Walks under a friendly ION Loader's bubble while it's up (switched on by HJRobotBrain).
            if (type != RobotType.ExpLoader && type != RobotType.IonLoader && type != RobotType.Saturn) Prefabs.Driver(master, HJRobotBrain.FormationDriverName, d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.Custom;
                d.minDistance = 0f; d.maxDistance = -1f;   // off until a bubble goes up
                d.movementType = AISkillDriver.MovementType.ChaseMoveTarget;
                d.aimType = AISkillDriver.AimType.AtCurrentEnemy;
                d.ignoreNodeGraph = false;
            });
            // Every regular Loader lobs the occasional grenade (long cooldown, mid range, needs a clear line).
            if (grenade) Prefabs.Driver(master, "Grenade", d =>
            {
                d.skillSlot = SkillSlot.Special; d.requireSkillReady = true;
                d.minDistance = 8f; d.maxDistance = 35f;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.selectionRequiresTargetLoS = true;
            });
            attack(master);
            Prefabs.FollowDrivers(master);

            return Register(type, name, body, master, countsTowardCap, clearance);
        }

        private static void BuildSurveyor(float k)
        {
            var body = Prefabs.Clone("Prefabs/CharacterBodies/Drone2Body", "HJSurveyorBody");
            SetupBody(body, RobotType.Surveyor, "Surveyor", hp: 60, dmg: 2 * k, speed: 16f, armor: 0, shield: 0, limbs: false, stationary: false);
            var hb = HurtBox("Surveyor", 0.8f, 0.4f);
            if (!ModelSwap.TrySwap(body, "mdlHJSurveyor", hb.h, hb.r, SurveyorBones, requireAnimator: true))
                Prefabs.Tint(body, HyperionYellow);
            body.AddComponent<HJSurveyorController>();

            var master = Prefabs.CloneMaster("Prefabs/CharacterMasters/Drone2Master", "HJSurveyorMaster", body);
            // Replace the healing drone's AI: Surveyors stay near Jack; HJSurveyorController does the repairs.
            Prefabs.ClearDrivers(master);
            Prefabs.FastAim(master);
            master.AddComponent<HJRobotBrain>().selectTargets = false;
            // HJSurveyorController flies it where BL2's probe AI would (repair spots, sweeps, dives) through this one;
            // off (maxDistance -1) while it's just keeping formation.
            Prefabs.Driver(master, HJSurveyorController.ManeuverDriverName, d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.Custom;
                d.minDistance = 0f; d.maxDistance = -1f;
                d.movementType = AISkillDriver.MovementType.ChaseMoveTarget;
                d.aimType = AISkillDriver.AimType.MoveDirection;
                d.ignoreNodeGraph = true;
                d.shouldSprint = true;
            });
            Prefabs.Driver(master, "FollowLeader", d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.CurrentLeader;
                d.minDistance = 12f;
                d.aimType = AISkillDriver.AimType.MoveDirection;
                d.shouldSprint = true;
            });
            Prefabs.Driver(master, "Hover", d =>
            {
                d.moveTargetType = AISkillDriver.TargetType.CurrentLeader;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.aimType = AISkillDriver.AimType.MoveDirection;
            });
            Register(RobotType.Surveyor, "Surveyor", body, master, true, 1);
        }

        private static void BuildConstructor(float k, RobotType type, string name, string model, float hp, float dmg)
        {
            var body = Prefabs.Clone("Prefabs/CharacterBodies/EngiTurretBody", "HJ" + name + "Body");
            SetupBody(body, type, name, hp: hp, dmg: dmg, speed: 0f, armor: 20, shield: 0, limbs: false, stationary: true);
            var hb = HurtBox(name, 4f, 1.5f);
            if (!ModelSwap.TrySwap(body, model, hb.h, hb.r, ConstructorBones, requireAnimator: true))
            {
                Prefabs.Scale(body, 1.8f);
                Prefabs.Tint(body, HyperionYellow);
            }
            Prefabs.EnsureStateMachine(body, "Weapon");
            // Borderlands 2's Constructor attacks (AIDef_Constructor / AIDef_BadassConstructor).
            Prefabs.SetFamily(body, SkillSlot.Primary, Prefabs.Family("HJ" + name + "Primary", JackSkills.ConstructorLaser));
            Prefabs.SetFamily(body, SkillSlot.Secondary, Prefabs.Family("HJ" + name + "Secondary", JackSkills.ConstructorRockets));
            Prefabs.SetFamily(body, SkillSlot.Utility, Prefabs.Family("HJ" + name + "Utility", JackSkills.ConstructorNukes));
            Prefabs.SetFamily(body, SkillSlot.Special, Prefabs.Family("HJ" + name + "Special", JackSkills.ConstructorGroundBlast));
            body.AddComponent<HJConstructorController>();
            body.AddComponent<Runtime.HJConstructorFx>();
            if (type == RobotType.BadassConstructor) body.AddComponent<HJTurretHost>().rebuild = true;   // SpawnTurret_L/R: PopDef_BigLoaderTurret
            float size = type == RobotType.BadassConstructor ? 2f : 1f;

            var master = Prefabs.CloneMaster("Prefabs/CharacterMasters/EngiTurretMaster", "HJ" + name + "Master", body);
            Prefabs.RemoveComponent<Deployable>(master);
            Prefabs.RemoveComponent<Deployable>(body);
            Prefabs.ClearDrivers(master);
            Prefabs.FastAim(master);
            master.AddComponent<HJRobotBrain>();
            // Order matters: the first driver that fits is used. Ground blast up close (BL2 range limit 1024 units),
            // then nukes, then mortar rockets, then the laser.
            Prefabs.Driver(master, "GroundBlast", d =>
            {
                d.skillSlot = SkillSlot.Special; d.requireSkillReady = true;
                d.maxDistance = 10f * (size > 1f ? 1.25f : 1f);
                d.movementType = AISkillDriver.MovementType.Stop;
            });
            Prefabs.Driver(master, "Nukes", d =>
            {
                d.skillSlot = SkillSlot.Utility; d.requireSkillReady = true;
                d.minDistance = 16f; d.maxDistance = 80f;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.selectionRequiresTargetLoS = true;
            });
            Prefabs.Driver(master, "Rockets", d =>
            {
                d.skillSlot = SkillSlot.Secondary; d.requireSkillReady = true;
                d.maxDistance = 60f;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.selectionRequiresTargetLoS = true;
            });
            Prefabs.Driver(master, "Laser", d =>
            {
                d.skillSlot = SkillSlot.Primary;
                d.maxDistance = 40f;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.selectionRequiresTargetLoS = true;
            });
            Prefabs.Driver(master, "Idle", d => { d.movementType = AISkillDriver.MovementType.Stop; d.moveTargetType = AISkillDriver.TargetType.CurrentLeader; });
            Register(type, name, body, master, false, 1);
        }

        /// <summary>
        /// Borderlands 2's Hyperion turrets as their own NPCs (Skel_HyperionTurret_Gun on a stationary body):
        /// Turret = GD_BigLoaderTurret, bolted onto Saturn and the Badass Constructor (HJTurretMount); ConstructorTurret =
        /// GD_ConstructorTurret, which a Constructor builds on the ground beside it (on its HyperionAutoTurretBase stand,
        /// with a shield). They turn and tilt to aim (HJTurretRig) and fire from the end of the barrel.
        /// </summary>
        private static void BuildTurret(RobotType type, string name, string model, float hp, float dmg, float shield, SkillDef primary, float range)
        {
            var body = Prefabs.Clone("Prefabs/CharacterBodies/EngiTurretBody", "HJ" + name + "Body");
            SetupBody(body, type, name, hp: hp, dmg: dmg, speed: 0f, armor: 20, shield: shield, limbs: false, stationary: true);
            var hb = HurtBox(name, 1.6f, 0.6f);
            if (!ModelSwap.TrySwap(body, model, hb.h, hb.r, TurretBones, requireAnimator: true))
            {
                Prefabs.Scale(body, 0.8f);
                Prefabs.Tint(body, HyperionYellow);
            }
            // The gun turns on its post (HJTurretRig); the body itself never turns.
            var dir = body.GetComponent<CharacterDirection>();
            if (dir) { dir.turnSpeed = 0f; dir.enabled = false; }
            body.AddComponent<HJTurretRig>();
            body.AddComponent<HJTurretMount>();
            Prefabs.EnsureStateMachine(body, "Weapon");
            Prefabs.SetFamily(body, SkillSlot.Primary, Prefabs.Family("HJ" + name + "Primary", primary));

            var master = Prefabs.CloneMaster("Prefabs/CharacterMasters/EngiTurretMaster", "HJ" + name + "Master", body);
            Prefabs.RemoveComponent<Deployable>(master);
            Prefabs.RemoveComponent<Deployable>(body);
            Prefabs.ClearDrivers(master);
            Prefabs.FastAim(master);
            master.AddComponent<HJRobotBrain>();
            Prefabs.Driver(master, "Shoot", d =>
            {
                d.skillSlot = SkillSlot.Primary; d.requireSkillReady = true;
                d.maxDistance = range;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.selectionRequiresTargetLoS = true;
            });
            // Between bursts it keeps its gun on the target.
            Prefabs.Driver(master, "Track", d =>
            {
                d.maxDistance = range;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.aimType = AISkillDriver.AimType.AtCurrentEnemy;
            });
            Prefabs.Driver(master, "Idle", d => { d.movementType = AISkillDriver.MovementType.Stop; d.moveTargetType = AISkillDriver.TargetType.CurrentLeader; });
            Register(type, name, body, master, false, 99);
        }

        private static void BuildDigiJack()
        {
            var body = Prefabs.Clone("Prefabs/CharacterBodies/CommandoBody", "HJDigiJackBody");
            var cb = body.GetComponent<CharacterBody>();
            cb.baseNameToken = "HANDSOMEJACK_DIGIJACK_NAME";
            cb.baseMaxHealth = Tuning.JackBaseHealth * 0.5f;
            cb.levelMaxHealth = Tuning.JackLevelHealth * 0.5f;
            cb.baseDamage = Tuning.JackBaseDamage * 0.5f;
            cb.levelDamage = Tuning.JackLevelDamage * 0.5f;
            cb.baseRegen = 0f;
            cb.levelRegen = 0f;
            cb.bodyFlags |= CharacterBody.BodyFlags.Mechanical | CharacterBody.BodyFlags.IgnoreFallDamage;   // jump jets: they land hard on purpose
            // The Commando body's death sound is the survivor death sound: that's for Jack himself, not his decoy.
            var sfx = body.GetComponent<SfxLocator>();
            if (sfx) sfx.deathSound = "";
            body.AddComponent<HJNoBodyCollision>();
            var robot = body.AddComponent<HJRobot>();
            robot.type = RobotType.DigiJack;
            robot.countsTowardCap = false;
            robot.canLoseLimbs = false;
            // Jack's own model, tinted digital cyan (the Commando placeholder if the model files aren't installed).
            ModelSwap.TrySwap(body, "mdlHandsomeJack", 1.9f, 0.35f, JackSurvivor.JackBones, requireAnimator: true);
            Prefabs.Tint(body, new Color(0.3f, 0.9f, 1f));
            body.AddComponent<Runtime.HJRobotAudio>();
            Prefabs.SetFamily(body, SkillSlot.Primary, JackSkills.Primary);
            AddTaunt(body, Tuning.DigiJackTauntRadius, Tuning.DecoyTauntInterval);

            var master = Prefabs.CloneMaster("Prefabs/CharacterMasters/CommandoMonsterMaster", "HJDigiJackMaster", body);
            Prefabs.ClearDrivers(master);
            Prefabs.FastAim(master);
            master.AddComponent<HJRobotBrain>();
            Prefabs.Driver(master, "Shoot", d =>
            {
                d.skillSlot = SkillSlot.Primary;
                d.maxDistance = 40f;
                d.movementType = AISkillDriver.MovementType.StrafeMovetarget;
                d.selectionRequiresTargetLoS = true;
            });
            Prefabs.Driver(master, "Hold", d => { d.movementType = AISkillDriver.MovementType.Stop; d.moveTargetType = AISkillDriver.TargetType.CurrentLeader; });
            Register(RobotType.DigiJack, "DigiJack", body, master, false, 1);
        }

        // ---------- Shared ----------

        /// <summary>
        /// The robots are built on vanilla bodies (Stone Golem, Engineer turret, healing drone), which bring their own Wwise
        /// sounds: idle/alive loops, barks, landing and death sounds. Those played under the Borderlands 2 audio (the low
        /// groan from the loaders was the Golem's), so everything but fall damage is cleared; Borderlands 2 sounds replace them.
        /// </summary>
        private static void ClearVanillaSounds(GameObject body)
        {
            var sfx = body.GetComponent<SfxLocator>();
            if (sfx)
                foreach (var f in typeof(SfxLocator).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    if (f.FieldType == typeof(string) && f.Name != "fallDamageSound") f.SetValue(sfx, "");
            foreach (var c in body.GetComponentsInChildren<Component>(true))
                if (c && (c.GetType().Name == "AkEvent" || c.GetType().Name == "AkAmbient")) UnityEngine.Object.DestroyImmediate(c);
        }

        private static void SetupBody(GameObject body, RobotType type, string name, float hp, float dmg, float speed,
            float armor, float shield, bool limbs, bool stationary)
        {
            var cb = body.GetComponent<CharacterBody>();
            cb.baseNameToken = "HANDSOMEJACK_ROBOT_" + name.ToUpperInvariant() + "_NAME";
            hp *= Tuning.RobotStatScale;    // every robot: health and damage scaled together
            dmg *= Tuning.RobotStatScale;
            cb.baseMaxHealth = hp;
            cb.levelMaxHealth = hp * 0.3f;
            cb.baseDamage = dmg;
            cb.levelDamage = dmg * 0.2f;
            cb.baseMaxShield = shield;
            cb.levelMaxShield = shield * 0.3f;
            cb.baseArmor = armor;
            cb.baseRegen = 0f;
            cb.levelRegen = 0f;
            if (speed > 0f) cb.baseMoveSpeed = speed;
            // Loaders are cloned from the Stone Golem, which walks by root motion: its animator moves the body and the
            // AI's move input is ignored. Our models have no Unity animator, so with this on the robots never move.
            cb.rootMotionInMainState = false;
            // Borderlands 2 loaders sprint at about 2.4x their run (4.8 vs 2.0 m/s in their own animations).
            // Only the EXP Loader sprints (Borderlands 2's suicide sprint: the shared loader sprint stance, 3x).
            cb.sprintingSpeedMultiplier = type == RobotType.ExpLoader ? 3f : 1f;
            var dir = body.GetComponent<CharacterDirection>();
            if (dir) dir.driveFromRootRotation = false;
            cb.bodyFlags |= CharacterBody.BodyFlags.Mechanical | CharacterBody.BodyFlags.IgnoreFallDamage;   // jump jets: they land hard on purpose // lets drone items such as Spare Drone Parts apply (verify in game)

            Prefabs.RemoveComponent<DeathRewards>(body); // allies shouldn't drop gold or exp
            ClearVanillaSounds(body);
            body.AddComponent<HJDamageSparks>();
            body.AddComponent<HJIonCover>();   // a friendly ION Loader's bubble protects it

            body.AddComponent<HJNoBodyCollision>(); // players walk through robots instead of getting stuck
            var robot = body.AddComponent<HJRobot>();
            robot.type = type;
            robot.canLoseLimbs = limbs;
            robot.stationary = stationary;
            body.AddComponent<Runtime.HJRobotAudio>();
        }

        private static RobotDef Register(RobotType type, string name, GameObject body, GameObject master, bool counts, int clearance)
        {
            var robot = body.GetComponent<HJRobot>();
            if (robot) robot.countsTowardCap = counts;
            JackIcons.Apply(body, name);
            R2API.ContentAddition.AddBody(body);
            R2API.ContentAddition.AddMaster(master);
            var def = new RobotDef { type = type, token = name, body = body, master = master, countsTowardCap = counts, unlockClearance = clearance };
            defs[type] = def;
            return def;
        }

        private static void Attack(GameObject master, SkillSlot slot, float range, AISkillDriver.MovementType move, bool sprint = false, bool requireReady = false)
        {
            Prefabs.Driver(master, "Attack" + slot + range, d =>
            {
                d.skillSlot = slot;
                d.requireSkillReady = requireReady;
                d.maxDistance = range;
                d.movementType = move;
                d.shouldSprint = sprint;
                d.selectionRequiresTargetLoS = true;
                d.activationRequiresAimConfirmation = slot == SkillSlot.Primary && range > 10f;
            });
        }

        /// <summary>Siege volley when it's ready and the target is at range (Borderlands 2 heavies plant and fire).</summary>
        /// <summary>Borderlands 2's loader stomp: anything within 512 units.</summary>
        private static void Stomp(GameObject master, SkillSlot slot)
        {
            Prefabs.Driver(master, "Stomp", d =>
            {
                d.skillSlot = slot; d.requireSkillReady = true;
                d.maxDistance = 5.12f;
                d.movementType = AISkillDriver.MovementType.ChaseMoveTarget;
            });
        }

        /// <summary>A ranged attack used within Borderlands 2's range limits, strafing while it waits.</summary>
        private static void Ranged(GameObject master, string name, SkillSlot slot, float min, float max)
        {
            Prefabs.Driver(master, name, d =>
            {
                d.skillSlot = slot; d.requireSkillReady = true;
                d.minDistance = min; d.maxDistance = max;
                d.movementType = AISkillDriver.MovementType.StrafeMovetarget;
                d.selectionRequiresTargetLoS = true;
                d.activationRequiresAimConfirmation = true;
            });
        }

        private static void Siege(GameObject master)
        {
            Prefabs.Driver(master, "Siege", d =>
            {
                d.skillSlot = SkillSlot.Utility;
                d.requireSkillReady = true;
                d.minDistance = 10.24f;   // Borderlands 2: 1024-4096 units
                d.maxDistance = 40.96f;
                d.movementType = AISkillDriver.MovementType.Stop;
                d.selectionRequiresTargetLoS = true;
            });
        }

        private static void AddTaunt(GameObject body, float radius, float interval)
        {
            var taunt = body.AddComponent<HJTauntPulse>();
            taunt.radius = radius;
            taunt.interval = interval;
        }

        // ChildLocator names the mod uses -> bone names in the Borderlands 2 skeletons (from the UModel export).
        private static readonly Dictionary<string, string> LoaderBones = new Dictionary<string, string>
        {
            { "Muzzle", "R_Weapon_Bone" }, { "Head", "Eye" }, { "Chest", "Torso" }
        };
        private static readonly Dictionary<string, string> SurveyorBones = new Dictionary<string, string>
        {
            { "Muzzle", "Eye" }, { "Head", "Eye" }, { "Chest", "UpperHull" }
        };
        private static readonly Dictionary<string, string> TurretBones = new Dictionary<string, string>
        {
            { "Muzzle", "MainGun" }, { "Head", "TurretCover" }, { "Chest", "TurretPitch02" }
        };
        private static readonly Dictionary<string, string> ConstructorBones = new Dictionary<string, string>
        {
            { "Muzzle", "Eye" }, { "Head", "Dome" }, { "Chest", "Body" }
        };

        // Hurtbox height and radius (metres) matched to the converted Borderlands 2 models.
        private static readonly Dictionary<string, (float h, float r)> ModelHurtBoxes = new Dictionary<string, (float, float)>
        {
            { "GunLoader", (2.1f, 0.55f) }, { "ExpLoader", (2.1f, 0.55f) }, { "WarLoader", (2.65f, 0.7f) }, { "BulLoader", (2.3f, 0.6f) },
            { "IonLoader", (2.1f, 0.55f) }, { "BadassLoader", (2.75f, 0.75f) }, { "SuperBadassLoader", (3.15f, 0.85f) }, { "Saturn", (13.5f, 3.5f) },
            { "Surveyor", (0.6f, 0.7f) }, { "Constructor", (4.5f, 1.6f) }, { "BadassConstructor", (9f, 3.2f) },
            { "Turret", (1.7f, 0.65f) }, { "ConstructorTurret", (1.5f, 0.85f) },
        };
        private static (float h, float r) HurtBox(string name, float h, float r) =>
            ModelHurtBoxes.TryGetValue(name, out var v) ? v : (h, r);
    }
}
