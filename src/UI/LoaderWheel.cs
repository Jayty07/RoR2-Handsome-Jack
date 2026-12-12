using HandsomeJack.Content;
using HandsomeJack.Research;
using RoR2;
using UnityEngine;

namespace HandsomeJack.UI
{
    /// <summary>Opens the game's own cursor (as the pause menu and chat do): the camera and Jack's controls stop while it's up.</summary>
    internal static class HJCursor
    {
        private static RoR2.UI.MPEventSystem system;
        private static int count;

        public static void Push()
        {
            if (count++ > 0) return;
            var user = LocalUserManager.GetFirstLocalUser();
            system = user != null ? user.eventSystem : null;
            if (system) system.cursorOpenerCount++;
        }

        public static void Pop()
        {
            if (count == 0 || --count > 0) return;
            if (system) system.cursorOpenerCount = Mathf.Max(0, system.cursorOpenerCount - 1);
            system = null;
        }
    }

    /// <summary>
    /// The Call Loader wheel: hold Call Loader and nine wedges fan out around the crosshair, one per roster entry, each
    /// with a still of the loader, its cooldown, or what it takes to unlock it. Point at one and let go to call it;
    /// let go in the middle to cancel. The mouse wheel steps through them too.
    /// </summary>
    internal static class LoaderWheel
    {
        public static bool IsOpen { get; private set; }
        private static CharacterBody jack;
        private static int highlight = -1;
        private static float openedAt;
        private static int lastHover = -1;
        private static string flash;
        private static float flashUntil;

        private const float Span = 40f;   // nine wedges
        private static readonly Vector2 Center = new Vector2(960f, 540f);

        public static void Open(CharacterBody body)
        {
            if (IsOpen || RDScreen.IsOpen) return;
            jack = body;
            IsOpen = true;
            openedAt = Time.unscaledTime;
            highlight = Index(LoaderRoster.Selected);
            HJCursor.Push();
            Prewarm();
            Click("Play_UI_menuHover");
        }

        /// <summary>Closes the wheel and returns what was under the pointer (null: cancelled).</summary>
        public static RosterEntry? Close()
        {
            if (!IsOpen) return null;
            IsOpen = false;
            HJCursor.Pop();
            if (highlight < 0) return null;
            return LoaderRoster.All[highlight];
        }

        /// <summary>Is Call Loader still held? While the wheel is up the game ignores Jack's inputs, so ask Rewired.</summary>
        public static bool ButtonHeld(CharacterBody body, bool fallback)
        {
            if (!IsOpen) return fallback;
            var pc = body && body.master ? body.master.playerCharacterMasterController : null;
            var user = pc && pc.networkUser ? pc.networkUser.localUser : null;
            var player = user != null ? user.inputPlayer : null;
            return player != null ? player.GetButton("SecondarySkill") : Input.GetMouseButton(1);
        }

        public static void Deny(RosterEntry e)
        {
            var master = jack ? jack.master : null;
            float left = LoaderRoster.Remaining(e);
            flash = !LoaderRoster.Unlocked(master, e) ? $"{LoaderRoster.Name(e)} LOCKED  —  {LoaderRoster.LockReason(e).ToUpperInvariant()}"
                : float.IsInfinity(left) ? $"{LoaderRoster.Name(e)}  —  ONCE PER STAGE"
                : $"{LoaderRoster.Name(e)} RECHARGING  {Mathf.CeilToInt(left)}s";
            flashUntil = Time.unscaledTime + 1.6f;
            Click("Play_UI_insufficient_funds");
        }

        public static void Prewarm()
        {
            foreach (var e in LoaderRoster.All)
                if (e != RosterEntry.Surprise) RDSnapshot.Get("ro_" + e, new[] { LoaderRoster.Type(e) }, 256, 22f);
        }

        private static int Index(RosterEntry e) => System.Array.IndexOf(LoaderRoster.All, e);

        private static void Click(string ev)
        {
            var cam = Camera.main;
            if (cam) Util.PlaySound(ev, cam.gameObject);
        }

        /// <summary>Drawn by RDScreen's OnGUI, on the 1920x1080 canvas.</summary>
        public static void Draw(Vector2 mouse)
        {
            DrawFlash();
            if (!IsOpen) return;
            if (!jack) { Close(); return; }
            var master = jack.master;

            // pick by pointer direction; the middle cancels
            var d = mouse - Center;
            int hover = highlight;
            if (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDrag || Event.current.type == EventType.Repaint)
            {
                if (d.magnitude > 70f)
                {
                    float ang = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;   // 0 = up, clockwise
                    if (ang < 0f) ang += 360f;
                    hover = Mathf.FloorToInt((ang + Span * 0.5f) / Span) % LoaderRoster.All.Length;
                }
                else if (Time.unscaledTime - openedAt > 0.15f && d.magnitude < 50f) hover = -1;
            }
            if (Event.current.type == EventType.ScrollWheel)
            {
                int dir = Event.current.delta.y > 0 ? 1 : -1;
                hover = ((highlight < 0 ? 0 : highlight) + dir + LoaderRoster.All.Length) % LoaderRoster.All.Length;
                Event.current.Use();
            }
            if (hover != highlight)
            {
                highlight = hover;
                if (highlight != lastHover) Click("Play_UI_menuHover");
                lastHover = highlight;
            }
            if (Event.current.type != EventType.Repaint) return;

            RDArt.Image(new Rect(Center.x - 520f, Center.y - 520f, 1040f, 1040f), RDArt.Tex("vignette"), new Color(0f, 0f, 0f, 0.85f));
            const float size = 640f;
            var wheel = new Rect(Center.x - size * 0.5f, Center.y - size * 0.5f, size, size);
            for (int i = 0; i < LoaderRoster.All.Length; i++)
            {
                var e = LoaderRoster.All[i];
                bool unlocked = LoaderRoster.Unlocked(master, e);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(i * Span, Vector2.Scale(Center, new Vector2(m.m00, m.m11)) + new Vector2(m.m03, m.m13));
                var tex = i == highlight ? (unlocked ? "wedge_sel" : "wedge_lock") : unlocked ? "wedge" : "wedge_lock";
                RDArt.Image(wheel, RDArt.Tex(tex), Color.white);
                GUI.matrix = m;
            }
            // contents, upright
            for (int i = 0; i < LoaderRoster.All.Length; i++)
            {
                var e = LoaderRoster.All[i];
                bool unlocked = LoaderRoster.Unlocked(master, e);
                bool hot = i == highlight;
                float a = i * Span * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                var p = Center + dir * (size * 0.5f * 0.665f);
                float s = hot ? 112f : 92f;
                var pic = e == RosterEntry.Surprise ? RDArt.Icon("question") : RDSnapshot.Get("ro_" + e, new[] { LoaderRoster.Type(e) }, 256, 22f);
                var tint = unlocked ? Color.white : new Color(0.3f, 0.3f, 0.32f, 1f);
                if (pic) RDArt.Image(new Rect(p.x - s * 0.5f, p.y - s * 0.58f, s, s), pic, tint, ScaleMode.ScaleToFit);
                var tag = RDArt.Style(hot ? 26 : 22, true, TextAnchor.MiddleCenter);
                RDArt.Text(new Rect(p.x - 60f, p.y + s * 0.36f, 120f, 26f), LoaderRoster.Short(e), tag, hot ? RDArt.Yellow : unlocked ? RDArt.Paper : RDArt.Grey);
                if (!unlocked)
                {
                    RDArt.Image(new Rect(p.x + 18f, p.y - s * 0.55f, 34f, 34f), RDArt.Icon("lock"), RDArt.Grey);
                    continue;
                }
                float left = LoaderRoster.Remaining(e);
                if (left > 0f)
                {
                    var r = new Rect(p.x - s * 0.5f, p.y - s * 0.58f, s, s);
                    float frac = LoaderRoster.Fraction(jack, e);
                    RDArt.Fill(new Rect(r.x, r.y + r.height * (1f - frac), r.width, r.height * frac), new Color(0f, 0f, 0f, 0.55f));
                    var big = RDArt.Style(34, true, TextAnchor.MiddleCenter);
                    RDArt.Text(r, float.IsInfinity(left) ? "USED" : Mathf.CeilToInt(left) + "s", big, RDArt.Paper, 2.5f);
                }
            }

            // hub: what letting go will do
            var hub = new Rect(Center.x - 118f, Center.y - 118f, 236f, 236f);
            RDArt.Image(hub, RDArt.Tex("hub"), Color.white);
            var title = RDArt.Style(30, true, TextAnchor.MiddleCenter);
            var sub = RDArt.Style(16, false, TextAnchor.MiddleCenter, wrap: true, bold: true);
            if (highlight < 0)
            {
                RDArt.Text(new Rect(hub.x, hub.y + 70f, hub.width, 40f), "CANCEL", title, RDArt.Grey);
                RDArt.Plain(new Rect(hub.x + 24f, hub.y + 118f, hub.width - 48f, 48f), "Let go here to keep your charge", sub, RDArt.Grey);
            }
            else
            {
                var e = LoaderRoster.All[highlight];
                bool unlocked = LoaderRoster.Unlocked(master, e);
                float left = LoaderRoster.Remaining(e);
                RDArt.Text(new Rect(hub.x, hub.y + 62f, hub.width, 40f), LoaderRoster.Name(e), title, unlocked ? RDArt.Yellow : RDArt.Grey);
                string status = !unlocked ? LoaderRoster.LockReason(e)
                    : float.IsInfinity(left) ? "Already called this stage"
                    : left > 0f ? $"Recharging: {Mathf.CeilToInt(left)}s"
                    : e == RosterEntry.Saturn ? "Ready. Once per stage." : $"Ready. {Mathf.RoundToInt(LoaderRoster.Cooldown(jack, e))}s cooldown.";
                RDArt.Plain(new Rect(hub.x + 22f, hub.y + 108f, hub.width - 44f, 60f), status, sub, unlocked && left <= 0f ? RDArt.Paper : RDArt.Grey);
            }
            var hint = RDArt.Style(18, false, TextAnchor.MiddleCenter, bold: true);
            RDArt.Text(new Rect(Center.x - 300f, Center.y + size * 0.5f + 18f, 600f, 30f), "POINT AT A LOADER AND LET GO TO CALL IT", hint, RDArt.Paper, 1.5f, 2f);
        }

        private static void DrawFlash()
        {
            if (flash == null || Time.unscaledTime > flashUntil || Event.current.type != EventType.Repaint) return;
            float a = Mathf.Clamp01((flashUntil - Time.unscaledTime) / 0.4f);
            var st = RDArt.Style(30, true, TextAnchor.MiddleCenter);
            var r = new Rect(560f, 700f, 800f, 56f);
            RDArt.Frame(new Rect(r.x + 120f, r.y, r.width - 240f, r.height), "plate", 18, new Color(1f, 1f, 1f, 0.92f * a));
            RDArt.Text(r, flash, st, new Color(RDArt.Red.r, RDArt.Red.g, RDArt.Red.b, a));
        }
    }
}
