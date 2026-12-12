using HandsomeJack.Army;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;

namespace HandsomeJack.UI
{
    /// <summary>
    /// Army counter ("7 / 9") and Clearance badge, drawn with Unity's immediate-mode GUI so it needs no HUD prefab.
    /// Also drives the client-side barks that depend on what the local player sees (low health, robot lost, promotion).
    /// Placeholder until a proper HUD element is designed.
    /// </summary>
    internal class ArmyHud : MonoBehaviour
    {
        private GUIStyle style, shadow;
        private int lastCount = -1;
        private int lastClearance = -1;
        private float lastLowHealthCheck;

        private void Update()
        {
            var body = Barks.LocalJackBody();
            if (!body)
            {
                lastCount = -1;
                return;
            }

            int count = ClientArmy.CapCount(body.master);
            if (lastCount >= 0 && count < lastCount && Time.time - Barks.LastSelfDestructTime > 3f)
                Barks.Say(BarkType.RobotDestroyed);
            lastCount = count;

            int clearance = Tuning.Clearance(Tuning.StageNumber) + Tuning.Loop(Tuning.StageNumber);
            if (lastClearance >= 0 && clearance > lastClearance) Barks.Say(BarkType.ClearanceRaised);
            lastClearance = clearance;

            if (Time.time - lastLowHealthCheck > 0.5f)
            {
                lastLowHealthCheck = Time.time;
                if (body.healthComponent && body.healthComponent.alive && body.healthComponent.combinedHealthFraction < 0.25f)
                    Barks.Say(BarkType.LowHealth);
            }
        }

        private void OnGUI()
        {
            if (!JackConfig.ShowArmyHud.Value) return;
            var body = Barks.LocalJackBody();
            if (!body) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 45f), fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight, richText = true };
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }

            int stage = Tuning.StageNumber;
            int count = ClientArmy.CapCount(body.master);
            int cap = Research.HJResearch.Cap(body.master);
            int clearance = Tuning.Clearance(stage);
            int loop = Tuning.Loop(stage);
            string pips = "[" + new string('#', clearance) + new string('-', 5 - clearance) + "]";
            string badge = loop > 0 ? $"CLEARANCE {pips}  LOOP {loop}" : $"CLEARANCE {pips}";
            var pick = Research.LoaderRoster.Selected;
            float left = Research.LoaderRoster.Remaining(pick);
            string call = float.IsInfinity(left) ? "USED" : left > 0f ? Mathf.CeilToInt(left) + "s" : "READY";
            int rp = Research.HJResearch.RP(body.master);
            string text = $"<color=#FFD24A>ARMY {count} / {cap}</color>\n<size={style.fontSize * 3 / 4}>{badge}</size>" +
                $"\n<size={style.fontSize * 3 / 4}>CALL: {Research.LoaderRoster.Name(pick)} {call}   RP {rp}  [{JackConfig.ResearchKey.Value}] R&D</size>";

            float w = Screen.width * 0.36f, h = Screen.height * 0.15f;
            var rect = new Rect(Screen.width - w - Screen.width * 0.02f, Screen.height * 0.70f - h, w, h);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), StripColor(text), shadow);
            GUI.Label(rect, text, style);
        }

        private static string StripColor(string s) => s.Replace("<color=#FFD24A>", "").Replace("</color>", "");
    }
}
