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
        public static ConfigEntry<int> RobotCapLimit;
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
        public static ConfigEntry<KeyCode> ResearchKey;
        public static ConfigEntry<int> ResearchPerStage, ResearchPerBoss, ResearchPerElite, ResearchKillsPerPoint;
        public static ConfigEntry<bool> LoaderWheel, ResearchAtTerminals, ResearchPickups;
        private static ConfigFile file;
        public static void Save() { if (file != null) file.Save(); }

        private static HashSet<string> blacklist = new HashSet<string>();
        public static bool IsBlacklisted(string itemName) => blacklist.Contains(itemName);

        public static void Init(ConfigFile cfg)
        {
            file = cfg;
            DebugToolsUnlocked = cfg.Bind("Debug", "Debug Tools Unlocked", false, "Set when the Hyperion debug tools are unlocked on the character select screen.");
            DebugMenuKey = cfg.Bind("Debug", "Debug Menu Key", KeyCode.F7, "Opens the Hyperion debug tools during a run (once unlocked).");
            RobotCapLimit = cfg.Bind("Army", "Robot Cap Limit", 0,
                new ConfigDescription("Ceiling on Jack's robot cap, which starts at 5, gains 1 a stage up to 9 on stage 5, then 1 a loop. 0 = no ceiling; set it lower for big multiplayer lobbies.",
                    new AcceptableValueRange<int>(0, 99)));
            RobotDamageCoefficient = cfg.Bind("Army", "Robot Damage Coefficient", 0.6f,
                "Multiplier on every robot's base damage. This is the main knob for item-inheritance balance. Restart required.");
            InitialDeployment = cfg.Bind("Army", "Initial Deployment", true,
                "Drop free GUN Loaders (half the cap) next to Jack at the start of each stage.");
            ItemBlacklist = cfg.Bind("Army", "Robot Item Blacklist", "",
                "Comma-separated internal item names robots never inherit. Candidates to test first: Dagger (Ceremonial Dagger), ExplodeOnDeath (Will-o'-the-wisp).");

            LoadersCountAsPlayers = cfg.Bind("Army", "Loaders Count As Players", 1f,
                new ConfigDescription("Enemies spawn around loaders as well as players: when the game picks who its next enemies spawn near, each living loader counts as this many players. 1 = same chance as a player, 0.5 = half, 0 = enemies only spawn around players. Doesn't change how many enemies come. Surveyors and Constructors don't count.",
                    new AcceptableValueRange<float>(0f, 2f)));

            ResearchKey = cfg.Bind("Research and Development", "R&D Key", KeyCode.U, "Opens and closes the R&D screen during a run.");
            ResearchPerStage = cfg.Bind("Research and Development", "RP Per Stage", 4,
                new ConfigDescription("Research Points each Jack gets when the teleporter finishes charging.", new AcceptableValueRange<int>(0, 50)));
            ResearchPerBoss = cfg.Bind("Research and Development", "RP Per Boss", 2,
                new ConfigDescription("Research Points for a boss or champion killed by Jack or his robots.", new AcceptableValueRange<int>(0, 50)));
            ResearchPerElite = cfg.Bind("Research and Development", "RP Per Elite", 1,
                new ConfigDescription("Research Points for an elite killed by Jack's robots.", new AcceptableValueRange<int>(0, 50)));
            ResearchKillsPerPoint = cfg.Bind("Research and Development", "Robot Kills Per RP", 20,
                new ConfigDescription("Enemies Jack's robots must kill for 1 Research Point.", new AcceptableValueRange<int>(1, 1000)));
            ResearchAtTerminals = cfg.Bind("Research and Development", "Research At Terminals Only", true,
                "On: research only at a Hyperion R&D terminal (one appears near you each stage, and one by the teleporter once it's charged). The R&D key still opens the screen to browse and pick loaders. Off: research anywhere.");
            ResearchPickups = cfg.Bind("Research and Development", "RP Data Chips", true,
                "On: Research Points from kills drop as data chips you pick up. Off: they go straight into your balance. Teleporter RP is always given directly.");
            LoaderWheel = cfg.Bind("Research and Development", "Call Loader Wheel", true,
                "Hold Call Loader to open the loader wheel. Off: Call Loader always sends the loader picked in R&D.");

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
