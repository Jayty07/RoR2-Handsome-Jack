using System.Collections.Generic;
using HandsomeJack.Components;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Modules
{
    internal enum BarkType { CallLoader, TargetMarked, ClearanceRaised, ConstructorDrop, SelfDestruct, RobotDestroyed, LowHealth, BossSpawn }

    /// <summary>
    /// Jack's voice barks. Plays a Wwise event (no-op until a soundbank exists) and, by default,
    /// shows the line as a local chat subtitle. Lines are original placeholders from the design doc.
    /// Client-local: only the player controlling Jack hears them.
    /// </summary>
    internal static class Barks
    {
        private struct Line { public float cooldown; public string text; public string sound; }

        private static readonly Dictionary<BarkType, Line> lines = new Dictionary<BarkType, Line>
        {
            { BarkType.CallLoader,      new Line { cooldown = 20f, text = "Delivery for whoever's about to die.", sound = "Play_HJ_VO_CallLoader" } },
            { BarkType.TargetMarked,    new Line { cooldown = 15f, text = "That one. Make it a learning experience.", sound = "Play_HJ_VO_TargetMarked" } },
            { BarkType.ClearanceRaised, new Line { cooldown = 0f,  text = "Congratulations, me. Promotion approved.", sound = "Play_HJ_VO_ClearanceRaised" } },
            { BarkType.ConstructorDrop, new Line { cooldown = 0f,  text = "Why hire people when I can build them?", sound = "Play_HJ_VO_ConstructorDrop" } },
            { BarkType.SelfDestruct,    new Line { cooldown = 0f,  text = "You were all excellent employees. Past tense.", sound = "Play_HJ_VO_SelfDestruct" } },
            { BarkType.RobotDestroyed,  new Line { cooldown = 30f, text = "Ugh. Put it on the expense report.", sound = "Play_HJ_VO_RobotDestroyed" } },
            { BarkType.LowHealth,       new Line { cooldown = 20f, text = "Hey! Robots! Your CEO is bleeding over here!", sound = "Play_HJ_VO_LowHealth" } },
            { BarkType.BossSpawn,       new Line { cooldown = 0f,  text = "Oh, it's big. Cute. Bring out the Badass.", sound = "Play_HJ_VO_BossSpawn" } },
        };

        private static readonly Dictionary<BarkType, float> lastPlayed = new Dictionary<BarkType, float>();
        public static float LastSelfDestructTime = -100f;

        public static void Say(BarkType type)
        {
            var body = LocalJackBody();
            if (!body) return;
            if (!lines.TryGetValue(type, out var line)) return;
            if (lastPlayed.TryGetValue(type, out var last) && Time.time - last < line.cooldown) return;
            lastPlayed[type] = Time.time;

            Util.PlaySound(line.sound, body.gameObject);
            if (JackConfig.BarkSubtitles.Value)
                Chat.AddMessage($"<color=#FFD24A>Handsome Jack:</color> {line.text}");
        }

        public static CharacterBody LocalJackBody()
        {
            var user = LocalUserManager.GetFirstLocalUser();
            var body = user != null ? user.cachedBody : null;
            return body && body.GetComponent<JackArmyController>() ? body : null;
        }
    }
}
