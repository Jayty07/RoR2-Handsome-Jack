using BepInEx;
using BepInEx.Logging;
using HandsomeJack.Army;
using HandsomeJack.Content;
using HandsomeJack.Hooks;
using HandsomeJack.Modules;
using R2API;
using R2API.ContentManagement;

namespace HandsomeJack
{
    [BepInDependency(R2APIContentManager.PluginGUID)]
    [BepInDependency(PrefabAPI.PluginGUID)]
    [BepInDependency(LanguageAPI.PluginGUID)]
    [BepInDependency(RecalculateStatsAPI.PluginGUID)]
    [BepInDependency(DamageAPI.PluginGUID)]
    [BepInDependency(Skins.PluginGUID)]
    [BepInPlugin(GUID, Name, Version)]
    public class HandsomeJackPlugin : BaseUnityPlugin
    {
        public const string GUID = "com.handsomejack.survivor";
        public const string Name = "HandsomeJack";
        public const string Version = "0.3.1";

        internal static HandsomeJackPlugin Instance { get; private set; }
        internal static ManualLogSource Log { get; private set; }

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            JackConfig.Init(Config);
            JackAssets.Init(Info.Location);
            Runtime.RuntimeModels.Init(Info.Location);
            StartCoroutine(Runtime.HJSounds.LoadAll(Info.Location));
            JackBuffs.Init();
            SkillStateRegistry.Init();
            JackSkills.Init();
            RobotCatalog.Init();
            JackSurvivor.Init();
            Tokens.Init();
            GameHooks.Init();
            Research.HJResearch.Init();
            Army.HJDirectorScaling.Init();
            RoR2.RoR2Application.onFixedUpdate += Army.ArmyRegistry.CapWatch;
            HJRunner.Create();
            var debugTools = new UnityEngine.GameObject("HJDebugTools");
            DontDestroyOnLoad(debugTools);
            debugTools.AddComponent<Modules.HJDebugTools>();

            Log.LogInfo($"{Name} {Version} loaded. Hyperion thanks you for your business.");
        }
    }
}
