using System.Collections.Generic;
using RoR2;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Who Jack's robots may pick as a target. Never the Newt (the Bazaar Between Time's shopkeeper, who throws you out
    /// if he's hit), and nothing at all in the Bazaar, which is a peaceful stage.
    /// </summary>
    public static class HJTargets
    {
        private static BodyIndex newt = BodyIndex.None;
        private static bool looked;

        /// <summary>True on the Bazaar Between Time.</summary>
        public static bool PeacefulStage
        {
            get
            {
                var scene = SceneCatalog.mostRecentSceneDef;
                return scene && scene.baseSceneName == "bazaar";
            }
        }

        public static bool IsNewt(CharacterBody body)
        {
            if (!body) return false;
            if (!looked) { looked = true; newt = BodyCatalog.FindBodyIndex("ShopkeeperBody"); }
            return (newt != BodyIndex.None && body.bodyIndex == newt) || body.name.StartsWith("ShopkeeperBody");
        }

        public static bool Allowed(CharacterBody body) => body && !PeacefulStage && !IsNewt(body);

        /// <summary>A search's results without anything the robots mustn't attack.</summary>
        public static IEnumerable<HurtBox> Valid(IEnumerable<HurtBox> results)
        {
            if (PeacefulStage) yield break;
            foreach (var hb in results)
            {
                if (!hb) continue;
                var body = hb.healthComponent ? hb.healthComponent.body : null;
                if (body && IsNewt(body)) continue;
                yield return hb;
            }
        }
    }
}
