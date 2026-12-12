using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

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
        public static ConfigEntry<float> SoundVolume;
        public static ConfigEntry<float> VoiceVolume;
        public static ConfigEntry<string> ItemBlacklist;
        public static ConfigEntry<float> LoadersCountAsPlayers;
        public static ConfigEntry<bool> DebugToolsUnlocked;
        public static ConfigEntry<KeyCode> DebugMenuKey;
        private static ConfigFile file;
        public static void Save() { if (file != null) file.Save(); }

        private static HashSet<string> blacklist = new HashSet<string>();
        public static bool IsBlacklisted(string itemName) => blacklist.Contains(itemName);

        public static void Init(ConfigFile cfg)
        {
            file = cfg;
            DebugToolsUnlocked = cfg.Bind("Debug", "Debug Tools Unlocked", false, "Set when the Hyperion debug tools are unlocked on the character select screen.");
            DebugMenuKey = cfg.Bind("Debug", "Debug Menu Key", KeyCode.F7, "Opens the Hyperion debug tools during a run (once unlocked).");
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

            LoadersCountAsPlayers = cfg.Bind("Army", "Loaders Count As Players", 1f,
                new ConfigDescription("Enemies spawn around loaders as well as players: when the game picks who its next enemies spawn near, each living loader counts as this many players. 1 = same chance as a player, 0.5 = half, 0 = enemies only spawn around players. Doesn't change how many enemies come. Surveyors and Constructors don't count.",
                    new AcceptableValueRange<float>(0f, 2f)));

            ReducedEffects = cfg.Bind("Presentation", "Reduced Effects", false,
                "Skip moonshot warning and impact effects to save performance.");
            ShowArmyHud = cfg.Bind("Presentation", "Show Army HUD", true,
                "Show the army counter and Clearance badge.");
            SoundVolume = cfg.Bind("Audio", "Robot Sound Volume", 0.8f,
                new ConfigDescription("Volume of the Borderlands 2 robot sounds (also scaled by the game's master and SFX volume).",
                    new AcceptableValueRange<float>(0f, 1f)));
            VoiceVolume = cfg.Bind("Audio", "Jack Voice Volume", 0.9f,
                new ConfigDescription("Volume of Handsome Jack's voice lines.", new AcceptableValueRange<float>(0f, 1f)));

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
