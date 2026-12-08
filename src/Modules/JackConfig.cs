using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace HandsomeJack.Modules
{
    /// <summary>Config options listed in the design doc (Balance and performance budget).</summary>
    internal static class JackConfig
    {
        public static ConfigEntry<int> MaxRobotCap;
        public static ConfigEntry<int> ConstructorLiveBuilds;
        public static ConfigEntry<float> RobotDamageCoefficient;
        public static ConfigEntry<bool> InitialDeployment;
        public static ConfigEntry<bool> ReducedEffects;
        public static ConfigEntry<bool> ShowArmyHud;
        public static ConfigEntry<bool> BarkSubtitles;
        public static ConfigEntry<string> ItemBlacklist;

        private static HashSet<string> blacklist = new HashSet<string>();
        public static bool IsBlacklisted(string itemName) => blacklist.Contains(itemName);

        public static void Init(ConfigFile cfg)
        {
            MaxRobotCap = cfg.Bind("Army", "Max Robot Cap", 12,
                new ConfigDescription("Hard cap on robots that count toward Jack's cap. The design target is 12; lower it for big multiplayer lobbies.",
                    new AcceptableValueRange<int>(1, 12)));
            ConstructorLiveBuilds = cfg.Bind("Army", "Constructor Live Builds", 3,
                new ConfigDescription("How many Constructor builds can be alive at once. Lower to 2 if lobbies lag.",
                    new AcceptableValueRange<int>(1, 5)));
            RobotDamageCoefficient = cfg.Bind("Army", "Robot Damage Coefficient", 0.6f,
                "Multiplier on every robot's base damage. This is the main knob for item-inheritance balance. Restart required.");
            InitialDeployment = cfg.Bind("Army", "Initial Deployment", true,
                "Drop free GUN Loaders (half the cap) next to Jack at the start of each stage.");
            ItemBlacklist = cfg.Bind("Army", "Robot Item Blacklist", "",
                "Comma-separated internal item names robots never inherit. Candidates to test first: Dagger (Ceremonial Dagger), ExplodeOnDeath (Will-o'-the-wisp).");

            ReducedEffects = cfg.Bind("Presentation", "Reduced Effects", false,
                "Skip moonshot warning and impact effects to save performance.");
            ShowArmyHud = cfg.Bind("Presentation", "Show Army HUD", true,
                "Show the army counter and Clearance badge.");
            BarkSubtitles = cfg.Bind("Presentation", "Bark Subtitles", true,
                "Show Jack's voice barks as chat subtitles until voice audio is added.");

            ParseBlacklist();
            ItemBlacklist.SettingChanged += (_, __) => ParseBlacklist();
        }

        private static void ParseBlacklist()
        {
            blacklist = new HashSet<string>(
                (ItemBlacklist.Value ?? "")
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0),
                StringComparer.OrdinalIgnoreCase);
        }
    }
}
