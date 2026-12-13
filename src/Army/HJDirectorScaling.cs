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
    /// Enemies spawn around Jack's loaders as well as around players. The game's combat directors each aim their next
    /// waves at a randomly picked player (CombatDirector.currentSpawnTarget); every couple of seconds this re-picks that
    /// target from the players and the living loaders together, each loader counting as one player (weighted by the
    /// config). How many enemies come is unchanged: only where they show up. Server only.
    /// </summary>
    internal static class HJDirectorScaling
    {
        private static float timer;
        private static readonly List<(GameObject target, float weight)> pool = new List<(GameObject, float)>();

        public static void Init() => RoR2Application.onFixedUpdate += Tick;

        private static void Tick()
        {
            if (!NetworkServer.active || !Run.instance) return;
            if ((timer -= Time.fixedDeltaTime) > 0f) return;
            timer = 2f;
            float weight = JackConfig.LoadersCountAsPlayers != null ? JackConfig.LoadersCountAsPlayers.Value : 0f;
            if (weight <= 0f || HJTargets.PeacefulStage) return;

            pool.Clear();
            int loaders = 0;
            foreach (var pc in PlayerCharacterMasterController.instances)
            {
                var body = pc && pc.master ? pc.master.GetBody() : null;
                if (body && body.healthComponent && body.healthComponent.alive) pool.Add((body.gameObject, 1f));
            }
            foreach (var robot in HJRobot.Instances)
            {
                var body = robot ? robot.body : null;
                if (!body || !body.healthComponent || !body.healthComponent.alive || !robot.type.IsLoader()) continue;
                if (body.teamComponent && body.teamComponent.teamIndex == TeamIndex.Player)
                {
                    pool.Add((body.gameObject, weight));
                    loaders++;
                }
            }
            if (loaders == 0) return;   // nothing to add: leave the directors' own choice alone
            float total = 0f;
            foreach (var p in pool) total += p.weight;

            var boss = TeleporterInteraction.instance ? TeleporterInteraction.instance.bossDirector : null;
            foreach (var director in CombatDirector.instancesList)
            {
                if (!director || !director.enabled || director == boss) continue;   // the boss still comes to the teleporter
                float roll = Random.value * total;
                foreach (var p in pool)
                {
                    roll -= p.weight;
                    if (roll > 0f) continue;
                    director.currentSpawnTarget = p.target;
                    break;
                }
            }
        }
    }
}
