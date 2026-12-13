using System.Collections.Generic;
using HandsomeJack.Content;
using RoR2;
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

        /// <summary>Every robot body in the scene (on every machine), so lookups don't have to walk all bodies.</summary>
        public static readonly List<HJRobot> Instances = new List<HJRobot>();
        [System.NonSerialized] public CharacterBody body;

        private void Awake() => body = GetComponent<CharacterBody>();
        private void OnEnable() => Instances.Add(this);
        private void OnDisable() => Instances.Remove(this);
    }
}
