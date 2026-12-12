using System;
using System.Collections;
using HandsomeJack.UI;
using UnityEngine;

namespace HandsomeJack.Army
{
    /// <summary>A persistent object that runs coroutines (moonshots, delays) and hosts the HUD.</summary>
    internal class HJRunner : MonoBehaviour
    {
        public static HJRunner Instance { get; private set; }

        public static void Create()
        {
            if (Instance) return;
            var go = new GameObject("HandsomeJackRunner");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<HJRunner>();
            go.AddComponent<ArmyHud>();
            go.AddComponent<RDScreen>();
        }

        public static void Run(IEnumerator routine)
        {
            if (Instance) Instance.StartCoroutine(routine);
        }

        public static void Delay(float seconds, Action action)
        {
            Run(DelayRoutine(seconds, action));
        }

        private static IEnumerator DelayRoutine(float seconds, Action action)
        {
            yield return new WaitForSeconds(seconds);
            try { action(); }
            catch (Exception e) { HandsomeJackPlugin.Log.LogError(e); }
        }
    }
}
