using HandsomeJack.Army;
using HandsomeJack.Modules;
using HandsomeJack.Research;
using RoR2;
using RoR2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HandsomeJack.UI
{
    /// <summary>
    /// Jack's army panel, built into the game's own HUD canvas (so it scales and hides with the HUD) in Risk of Rain 2's
    /// style: the game's own lettering (HGTextMeshProUGUI picks up its font), small grey caps for labels over white
    /// values, and a flat dark translucent panel with a thin coloured top edge, like the run info panel.
    ///   ARMY 7 / 9            (army count / cap)
    ///   CLEARANCE ■■■□□ LOOP 1
    ///   CALL LOADER  WAR LOADER   12s   (with a recharge bar)
    ///   RP 14                   [U] R&amp;D
    /// Also drives the client-side barks that depend on what the local player sees (low health, robot lost, promotion).
    /// </summary>
    internal class ArmyHud : MonoBehaviour
    {
        private int lastCount = -1;
        private int lastClearance = -1;
        private float lastLowHealthCheck;

        // the panel, rebuilt whenever the game makes a new HUD (each stage)
        private HUD hud;
        private GameObject panel;
        private HGTextMeshProUGUI armyValue, loopText, callName, callTime, rpValue, keyHint;
        private Image[] pips;
        private RectTransform callBar;
        private Image callBarImage;
        // what's on screen now: text is only rewritten (and re-meshed) when one of these changes
        private int shownCount = -1, shownCap = -1, shownClearance = -1, shownLoop = -1, shownRP = -1, shownSecs = -2;
        private RosterEntry shownPick = (RosterEntry)255;
        private KeyCode shownKey = KeyCode.None;

        private static readonly Color Label = new Color(0.62f, 0.66f, 0.7f);          // RoR2's muted label grey
        private static readonly Color Value = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color Accent = new Color(0.898f, 0.788f, 0.384f);     // the game's damage-yellow (#E5C962)
        private static readonly Color Ready = new Color(0.584f, 0.804f, 0.898f);      // the game's utility-blue (#95CDE5)
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.12f);

        private void Update()
        {
            var body = Barks.LocalJackBody();
            if (!body)
            {
                lastCount = -1;
                if (panel) panel.SetActive(false);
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

            Refresh(body);
        }

        private void Refresh(CharacterBody body)
        {
            if (!JackConfig.ShowArmyHud.Value) { if (panel) panel.SetActive(false); return; }
            if (!hud || !panel) Build(body);
            if (!panel) return;
            panel.SetActive(!RDScreen.IsOpen);

            var master = body.master;
            int stage = Tuning.StageNumber;
            int count = ClientArmy.CapCount(master), cap = HJResearch.Cap(master);
            if (count != shownCount || cap != shownCap)
            {
                shownCount = count; shownCap = cap;
                armyValue.text = $"{count}<color=#9EA8B3><size=70%> / {cap}</size></color>";
            }
            int clearance = Tuning.Clearance(stage), loop = Tuning.Loop(stage);
            if (clearance != shownClearance)
            {
                shownClearance = clearance;
                for (int i = 0; i < pips.Length; i++) pips[i].color = i < clearance ? Accent : Dim;
            }
            if (loop != shownLoop) { shownLoop = loop; loopText.text = loop > 0 ? "LOOP " + loop : ""; }

            var pick = LoaderRoster.Selected;
            float left = LoaderRoster.Remaining(pick);
            if (pick != shownPick) { shownPick = pick; callName.text = LoaderRoster.Name(pick); shownSecs = -2; }
            int secs = float.IsInfinity(left) ? -1 : Mathf.CeilToInt(left);
            if (secs != shownSecs)
            {
                shownSecs = secs;
                if (secs < 0) { callTime.text = "USED"; callTime.color = Label; }
                else if (secs > 0) { callTime.text = secs + "s"; callTime.color = Value; }
                else { callTime.text = "READY"; callTime.color = Ready; }
            }
            float frac = float.IsInfinity(left) ? 0f : 1f - LoaderRoster.Fraction(body, pick);
            callBar.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
            callBarImage.color = frac >= 1f ? Ready : Accent;

            int rp = HJResearch.RP(master);
            if (rp != shownRP) { shownRP = rp; rpValue.text = rp.ToString(); }
            var key = JackConfig.ResearchKey.Value;
            if (key != shownKey) { shownKey = key; keyHint.text = $"[{key}] R&D"; }
        }

        // ---------------------------------------------------------------- building the panel
        private void Build(CharacterBody body)
        {
            hud = null;
            foreach (var h in HUD.readOnlyInstanceList)
                if (h && h.targetBodyObject == body.gameObject) { hud = h; break; }
            if (!hud || !hud.mainUIPanel) return;
            if (panel) Destroy(panel);
            shownCount = shownCap = shownClearance = shownLoop = shownRP = -1;   // new texts: write everything once
            shownSecs = -2; shownPick = (RosterEntry)255; shownKey = KeyCode.None;

            const float W = 300f;
            panel = Box("HJArmyPanel", hud.mainUIPanel.transform, new Color(0.06f, 0.07f, 0.09f, 0.72f));
            var rt = (RectTransform)panel.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(W, 132f);
            rt.anchoredPosition = new Vector2(-32f, 236f);
            var edge = Box("TopEdge", rt, Accent);
            Place(edge, 0f, 0f, W, 3f);

            // ARMY 7 / 9
            Text(rt, "ARMY", 14f, Label, 12f, 10f, 120f, 18f);
            armyValue = Text(rt, "", 30f, Value, 12f, 24f, 160f, 34f);
            // RP, top right
            Text(rt, "RESEARCH", 14f, Label, W - 132f, 10f, 120f, 18f, TextAlignmentOptions.TopRight);
            rpValue = Text(rt, "", 30f, Accent, W - 132f, 24f, 120f, 34f, TextAlignmentOptions.TopRight);

            // CLEARANCE ■■■□□  LOOP 1
            Text(rt, "CLEARANCE", 14f, Label, 12f, 64f, 100f, 18f);
            pips = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var pip = Box("Pip" + i, rt, Dim);
                Place(pip, 104f + i * 17f, 67f, 12f, 12f);
                pips[i] = pip.GetComponent<Image>();
            }
            loopText = Text(rt, "", 14f, Accent, 196f, 64f, 90f, 18f);

            // CALL LOADER  WAR LOADER   12s, with a recharge bar under it
            Text(rt, "CALL", 14f, Label, 12f, 88f, 60f, 18f);
            callName = Text(rt, "", 18f, Value, 56f, 85f, 170f, 22f);
            callTime = Text(rt, "", 18f, Value, W - 92f, 85f, 80f, 22f, TextAlignmentOptions.TopRight);
            var track = Box("CallTrack", rt, Dim);
            Place(track, 12f, 110f, W - 24f, 4f);
            var fill = Box("CallFill", track.transform, Ready);
            callBar = (RectTransform)fill.transform;
            callBarImage = fill.GetComponent<Image>();
            callBar.anchorMin = Vector2.zero; callBar.anchorMax = Vector2.one;
            callBar.offsetMin = callBar.offsetMax = Vector2.zero;

            keyHint = Text(rt, "", 12f, Label, W - 132f, 116f, 120f, 14f, TextAlignmentOptions.TopRight);
        }

        private static GameObject Box(string name, Transform parent, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return go;
        }

        /// <summary>Top-left anchored placement inside the panel (y downward).</summary>
        private static void Place(GameObject go, float x, float y, float w, float h)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static HGTextMeshProUGUI Text(Transform parent, string s, float size, Color c, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<HGTextMeshProUGUI>();
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            Place(go, x, y, w, h);
            return t;
        }
    }
}
