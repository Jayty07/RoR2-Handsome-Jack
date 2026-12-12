using System.Collections.Generic;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Army
{
    /// <summary>
    /// Counts Jack's loaders as players for enemy spawns. The game's combat directors earn spawn credits in proportion to
    /// (players + 1) / 2, so with L loaders (each weighted by the config) on top of P players every combat director's
    /// credit rate is scaled by (P + L + 1) / (P + 1): exactly the rate it would have with that many more players.
    /// Re-checked every second on the server. The teleporter boss's budget and enemy levels are left alone.
    /// </summary>
    internal static class HJDirectorScaling
    {
        private static readonly Dictionary<CombatDirector, float> baseMultiplier = new Dictionary<CombatDirector, float>();
        private static float timer;
        public static float CurrentFactor { get; private set; } = 1f;

        public static void Init()
        {
            RoR2Application.onFixedUpdate += Tick;
            Stage.onServerStageBegin += _ => baseMultiplier.Clear();
            Run.onRunDestroyGlobal += _ => { baseMultiplier.Clear(); CurrentFactor = 1f; };
        }

        private static void Tick()
        {
            if (!NetworkServer.active || !Run.instance) return;
            if ((timer -= Time.fixedDeltaTime) > 0f) return;
            timer = 1f;

            float weight = JackConfig.LoadersCountAsPlayers != null ? JackConfig.LoadersCountAsPlayers.Value : 0f;
            int loaders = 0;
            if (weight > 0f)
                foreach (var body in CharacterBody.readOnlyInstancesList)
                {
                    if (!body || !body.healthComponent || !body.healthComponent.alive) continue;
                    var robot = body.GetComponent<HJRobot>();
                    if (robot && robot.type.IsLoader() && body.teamComponent && body.teamComponent.teamIndex == TeamIndex.Player) loaders++;
                }
            int players = Mathf.Max(1, Run.instance.participatingPlayerCount);
            float factor = (players + loaders * weight + 1f) / (players + 1f);
            CurrentFactor = factor;

            var boss = TeleporterInteraction.instance ? TeleporterInteraction.instance.bossDirector : null;
            var stale = new List<CombatDirector>();
            foreach (var kv in baseMultiplier) if (!kv.Key) stale.Add(kv.Key);
            foreach (var d in stale) baseMultiplier.Remove(d);
            foreach (var director in CombatDirector.instancesList)
            {
                if (!director || director == boss) continue;
                if (!baseMultiplier.TryGetValue(director, out var b)) baseMultiplier[director] = b = director.creditMultiplier;
                director.creditMultiplier = b * factor;
            }
        }
    }
}
