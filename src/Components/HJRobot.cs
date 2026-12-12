using HandsomeJack.Content;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>Marks a body as one of Jack's robots. Prefab fields are the same on every client.</summary>
    public class HJRobot : MonoBehaviour
    {
        public RobotType type;
        public bool countsTowardCap = true;
        public bool canLoseLimbs = true;
        public bool stationary;

        /// <summary>Server only: set while Self-Destruct Protocol is running so the brain stops steering.</summary>
        [System.NonSerialized] public bool selfDestructing;
        /// <summary>Server only: kills this robot has made (Field Promotion).</summary>
        [System.NonSerialized] public int kills;
        /// <summary>Server only: an EXP Loader set off by another's blast (Chain Reaction).</summary>
        [System.NonSerialized] public bool chained;
    }
}
