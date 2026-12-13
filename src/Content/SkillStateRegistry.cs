using HandsomeJack.SkillStates.Jack;
using HandsomeJack.SkillStates.Robots;
using R2API;

namespace HandsomeJack.Content
{
    /// <summary>Every entity state must be registered so it can be sent over the network.</summary>
    internal static class SkillStateRegistry
    {
        public static void Init()
        {
            // Jack
            ContentAddition.AddEntityState<ExecutiveOrder>(out _);
            ContentAddition.AddEntityState<LaserSidearm>(out _);
            ContentAddition.AddEntityState<CallLoaderAim>(out _);
            ContentAddition.AddEntityState<CallLoaderFire>(out _);
            ContentAddition.AddEntityState<HandsomeJack.SkillStates.Robots.RobotDeath>(out _);
            ContentAddition.AddEntityState<HandsomeJack.Research.ResearchPurchase>(out _);
            ContentAddition.AddEntityState<SurveyorSwarm>(out _);
            ContentAddition.AddEntityState<DigiJack>(out _);
            ContentAddition.AddEntityState<FastTravel>(out _);
            ContentAddition.AddEntityState<FastTravelServer>(out _);
            ContentAddition.AddEntityState<ConstructorDropAim>(out _);
            ContentAddition.AddEntityState<ConstructorDropFire>(out _);
            ContentAddition.AddEntityState<SelfDestructProtocol>(out _);

            // Robots
            ContentAddition.AddEntityState<RobotArrival>(out _);
            ContentAddition.AddEntityState<RobotSelfDestructDash>(out _);
            ContentAddition.AddEntityState<RifleBurst>(out _);
            ContentAddition.AddEntityState<ExpExplode>(out _);
            ContentAddition.AddEntityState<RocketVolley>(out _);
            ContentAddition.AddEntityState<BulShotgun>(out _);
            ContentAddition.AddEntityState<IonBolt>(out _);
            ContentAddition.AddEntityState<Minigun>(out _);
            ContentAddition.AddEntityState<HeavySlam>(out _);
            ContentAddition.AddEntityState<SuperHeavySlam>(out _);
            ContentAddition.AddEntityState<WeldLaser>(out _);
            ContentAddition.AddEntityState<ConstructorLaser>(out _);
            ContentAddition.AddEntityState<LoaderGrenade>(out _);
            ContentAddition.AddEntityState<LoaderEyeBlast>(out _);
            ContentAddition.AddEntityState<LoaderBackPod>(out _);
            ContentAddition.AddEntityState<ExpLeap>(out _);
            ContentAddition.AddEntityState<SaturnGuns>(out _);
            ContentAddition.AddEntityState<SaturnStomp>(out _);
            ContentAddition.AddEntityState<SaturnMissiles>(out _);
            ContentAddition.AddEntityState<SaturnSurveyors>(out _);
            ContentAddition.AddEntityState<ConstructorRockets>(out _);
            ContentAddition.AddEntityState<ConstructorNukes>(out _);
            ContentAddition.AddEntityState<ConstructorGroundBlast>(out _);
            ContentAddition.AddEntityState<ArmlessSwipe>(out _);
            ContentAddition.AddEntityState<IonSystemLink>(out _);
            ContentAddition.AddEntityState<IonArmShot>(out _);
            ContentAddition.AddEntityState<ExpPrime>(out _);
            ContentAddition.AddEntityState<RobotJumpJet>(out _);
            ContentAddition.AddEntityState<TurretBurst>(out _);
            ContentAddition.AddEntityState<ConstructorTurretBurst>(out _);
        }
    }
}
