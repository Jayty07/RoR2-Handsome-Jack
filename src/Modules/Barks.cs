using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Modules
{
    internal enum BarkType { CallLoader, TargetMarked, ClearanceRaised, ConstructorDrop, SelfDestruct, RobotDestroyed, LowHealth, BossSpawn, Pain, Death, Dodge, Decoy, Spawn, PainCrit, ShieldBroken }

    /// <summary>
    /// Jack's voice barks, using his real Borderlands 2 lines (his boss-fight combat barks, "bot support" call-ins,
    /// pain and death lines, and the New-U respawn line). Each event picks one of its takes at random, like the game.
    /// Nothing is written to chat. Client-local: only the player controlling Jack hears them.
    /// </summary>
    internal static class Barks
    {
        private struct Line { public float cooldown; public string[] events; }

        private static readonly Dictionary<BarkType, Line> lines = new Dictionary<BarkType, Line>
        {
            { BarkType.CallLoader,      new Line { cooldown = 14f, events = new[] { "VOBD_Jack_Command_Bot_Support" } } },
            { BarkType.TargetMarked,    new Line { cooldown = 18f, events = new[] { "VOBD_Jack_HUM_Start_Taunt" } } },
            { BarkType.ClearanceRaised, new Line { cooldown = 0f,  events = new[] { "VOBD_Jack_Start_Shield_Taunt", "VOBD_Jack_HUM_Start_Taunt" } } },
            { BarkType.ConstructorDrop, new Line { cooldown = 0f,  events = new[] { "VOBD_Jack_Start_Toss_Turret" } } },
            { BarkType.SelfDestruct,    new Line { cooldown = 0f,  events = new[] { "VOBD_Jack_HUM_Start_Throw" } } },
            { BarkType.RobotDestroyed,  new Line { cooldown = 30f, events = new[] { "VOBD_Jack_HUM_React_Lost_Shield" } } },
            { BarkType.LowHealth,       new Line { cooldown = 20f, events = new[] { "VOBD_Jack_HUM_React_Injured_Start", "VOBD_Jack_HUM_React_Injured" } } },
            { BarkType.BossSpawn,       new Line { cooldown = 0f,  events = new[] { "VOBD_Jack_HUM_React_Askill_Generic", "VOBD_Jack_HUM_Start_Taunt" } } },
            { BarkType.Pain,            new Line { cooldown = 6f,  events = new[] { "VOBD_Jack_GEN_React_Pain" } } },
            { BarkType.Death,           new Line { cooldown = 0f,  events = new[] { "VOBD_Jack_GEN_React_Death" } } },
            { BarkType.Dodge,           new Line { cooldown = 8f,  events = new[] { "VOBD_Jack_GEN_Start_Dodge" } } },
            { BarkType.Decoy,           new Line { cooldown = 10f, events = new[] { "VOBD_Jack_Start_Cloak", "VOBD_Jack_Start_Uncloak" } } },
            { BarkType.Spawn,           new Line { cooldown = 0f,  events = new[] { "VOCT_Jack_Respawn_New_You" } } },
            { BarkType.PainCrit,        new Line { cooldown = 8f,  events = new[] { "VOBD_Jack_GEN_React_Pain_Crit" } } },
            { BarkType.ShieldBroken,    new Line { cooldown = 15f, events = new[] { "VOBD_Jack_Start_Shield_Down" } } },
        };

        private static readonly Dictionary<BarkType, float> lastPlayed = new Dictionary<BarkType, float>();
        private static float lastAny = -100f;
        public static float LastSelfDestructTime = -100f;

        public static void Say(BarkType type)
        {
            var body = LocalJackBody();
            if (!body) return;
            Say(type, body);
        }

        public static void Say(BarkType type, CharacterBody body)
        {
            if (!body || !lines.TryGetValue(type, out var line)) return;
            float now = Time.time;
            if (lastPlayed.TryGetValue(type, out var last) && now - last < line.cooldown) return;
            if (type != BarkType.Death && now - lastAny < 1.5f) return;   // don't talk over himself
            var ev = line.events[Random.Range(0, line.events.Length)];
            if (!HJSounds.Has(ev)) ev = System.Array.Find(line.events, HJSounds.Has);
            if (ev == null) return;
            float vol = JackConfig.VoiceVolume != null ? JackConfig.VoiceVolume.Value : 0.9f;
            if (HJSounds.Play(ev, body.transform, vol))
            {
                lastPlayed[type] = now;
                lastAny = now;
            }
        }

        public static CharacterBody LocalJackBody()
        {
            var user = LocalUserManager.GetFirstLocalUser();
            var body = user != null ? user.cachedBody : null;
            return body && body.GetComponent<JackArmyController>() ? body : null;
        }
    }
}
