using System.Collections.Generic;
using HandsomeJack.Army;
using HandsomeJack.Modules;
using HandsomeJack.Research;
using RoR2;
using UnityEngine;

namespace HandsomeJack.UI
{
    /// <summary>
    /// Research and Development: Hyperion's upgrade terminal, opened with the R&amp;D key (U by default).
    ///   left   - one tab per branch (Army-wide, each Loader, Heavy Loaders, Surveyor, Constructor)
    ///   centre - the branch's tree (two Tier 1s, two Tier 2s, a Capstone) over an inked still of its loader
    ///   right  - the picked node: effect, its Borderlands 2 source, what it needs, and the Research button
    ///   bottom - the Call Loader roster: click a loader to have Call Loader send it
    /// While it's open the game's cursor is up (Jack's controls and camera stop); single-player pauses.
    /// </summary>
    internal class RDScreen : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        private Branch branch = Branch.Army;
        private Node? picked, hovered, lastHovered;
        private readonly Dictionary<Node, float> boughtAt = new Dictionary<Node, float>();
        private readonly HashSet<Node> ownedSeen = new HashSet<Node>();
        private float requestedAt = -10f;
        private bool paused;
        private float pausedScale = 1f;
        private int shownRP = -1;
        private int lastUses = -1;
        private CharacterMaster usesFor;
        private float rpBumpAt = -10f;

        private static readonly Rect Frame = new Rect(100f, 58f, 1720f, 964f);

        // ---------------------------------------------------------------- open / close
        private void Update()
        {
            var body = Barks.LocalJackBody();
            bool alive = body && body.healthComponent && body.healthComponent.alive;
            if (JackConfig.ResearchKey != null && Input.GetKeyDown(JackConfig.ResearchKey.Value) && !Typing())
            {
                if (IsOpen) Close();
                else if (alive) Open(body);
            }
            if (IsOpen && !alive) Close();

            // Jack used an R&D terminal: the server bumps a hidden counter on his master; open the screen when it goes up.
            var master = body ? body.master : null;
            int uses = HJResearch.TerminalUses(master);
            if (master != usesFor) { usesFor = master; lastUses = uses; }
            else if (uses > lastUses)
            {
                lastUses = uses;
                if (alive && !IsOpen) Open(body);
            }
            if (IsOpen || LoaderWheel.IsOpen) RDSnapshot.Pump();
        }

        private void OnDisable() { if (IsOpen) Close(); }

        /// <summary>Keep the mouse free while the screen or the wheel is up (the game may re-lock it in its own Update).</summary>
        private void LateUpdate()
        {
            if (!IsOpen && !LoaderWheel.IsOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;   // ours is drawn instead
        }

        private static bool Typing()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var sel = es ? es.currentSelectedGameObject : null;
            return sel && (sel.GetComponent("TMP_InputField") || sel.GetComponent("InputField"));
        }

        private void Open(CharacterBody body)
        {
            if (LoaderWheel.IsOpen) LoaderWheel.Close();
            IsOpen = true;
            HJCursor.Push();
            if (RoR2Application.isInSinglePlayer && Time.timeScale > 0f)
            {
                paused = true;
                pausedScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            LoaderRoster.Validate(body.master);
            if (!HJResearch.BranchOpen(ResearchCatalog.Get(branch))) branch = Branch.Army;
            ownedSeen.Clear();
            foreach (var br in ResearchCatalog.Branches)
                foreach (var n in br.nodes)
                    if (HJResearch.Has(body.master, n.id)) ownedSeen.Add(n.id);
            shownRP = HJResearch.RP(body.master);
            // Stills: this branch first, then the rest and the roster.
            Background(ResearchCatalog.Get(branch));
            foreach (var br in ResearchCatalog.Branches) Background(br);
            LoaderWheel.Prewarm();
            Sound("Play_UI_menuClick");
        }

        private void Close()
        {
            IsOpen = false;
            HJCursor.Pop();
            if (paused)
            {
                paused = false;
                if (Time.timeScale == 0f) Time.timeScale = pausedScale > 0f ? pausedScale : 1f;
            }
            Sound("Play_UI_menuClick");
        }

        private static Texture2D Background(RDBranch br) => RDSnapshot.Get("br_" + br.id, br.preview, br.preview.Length > 1 ? 720 : 900);

        private static void Sound(string ev)
        {
            var cam = Camera.main;
            if (cam) Util.PlaySound(ev, cam.gameObject);
        }

        // ---------------------------------------------------------------- drawing
        private void OnGUI()
        {
            if (!IsOpen && !LoaderWheel.IsOpen && Event.current.type != EventType.Repaint) return;
            GUI.depth = -40;
            var old = GUI.matrix;
            GUI.matrix = RDArt.Canvas(out _, out _);
            var mouse = Event.current.mousePosition;
            if (IsOpen) DrawScreen(mouse);
            LoaderWheel.Draw(mouse);
            // The game's cursor is part of its own UI, which this screen draws over, so draw one on top.
            if (IsOpen || LoaderWheel.IsOpen) RDArt.Image(new Rect(mouse.x - 3f, mouse.y - 3f, 40f, 40f), RDArt.Tex("cursor"), Color.white);
            GUI.matrix = old;
        }

        private void DrawScreen(Vector2 mouse)
        {
            var body = Barks.LocalJackBody();
            if (!body) return;
            var jack = body.master;
            float now = Time.unscaledTime;
            hovered = null;

            // backdrop and frame
            var screen = new Rect(-400f, -400f, 2720f, 1880f);
            RDArt.Fill(screen, new Color(0f, 0f, 0f, 0.72f));
            RDArt.Tile(screen, RDArt.Tex("halftone", true), 1f, new Color(0f, 0f, 0f, 0.25f));
            RDArt.Frame(Frame, "panel", 40, Color.white);

            Header(jack, now);
            Tabs(jack, mouse);
            Tree(jack, mouse, now);
            Details(body, jack, mouse, now);
            Roster(body, jack, mouse);

            if (hovered != lastHovered && hovered.HasValue) Sound("Play_UI_menuHover");
            lastHovered = hovered;

            // swallow clicks so nothing behind the screen gets them
            if (Event.current.type == EventType.MouseDown) Event.current.Use();
        }

        private void Header(CharacterMaster jack, float now)
        {
            var h = new Rect(Frame.x + 14f, Frame.y + 14f, Frame.width - 28f, 78f);
            RDArt.Tile(new Rect(h.x + 10f, h.y + 14f, 120f, 50f), RDArt.Tex("hazard", true), 0.8f, Color.white);
            RDArt.Fill(new Rect(h.x + 10f, h.y + 14f, 120f, 3f), RDArt.Ink);
            RDArt.Fill(new Rect(h.x + 10f, h.y + 61f, 120f, 3f), RDArt.Ink);
            RDArt.Text(new Rect(h.x + 148f, h.y - 2f, 900f, 60f), "RESEARCH AND DEVELOPMENT", RDArt.Style(50), RDArt.Yellow, 3f, 4f);
            if (HJResearch.AtTerminal(jack))
                RDArt.Text(new Rect(h.x + 152f, h.y + 50f, 900f, 24f), "HYPERION ROBOTICS DIVISION  //  AUTHORIZED PERSONNEL: JACK", RDArt.Style(17, false, bold: true), RDArt.Grey, 0f, 0f);
            else
                RDArt.Text(new Rect(h.x + 152f, h.y + 50f, 900f, 24f), "BROWSING ONLY  //  RESEARCH AT A HYPERION R&D TERMINAL", RDArt.Style(17, false, bold: true), RDArt.Red, 0f, 0f);

            // Research Points
            int rp = HJResearch.RP(jack);
            if (shownRP >= 0 && rp > shownRP) rpBumpAt = now;
            shownRP = rp;
            float bump = Mathf.Clamp01(1f - (now - rpBumpAt) / 0.5f);
            float x = h.xMax - 650f;
            RDArt.Image(new Rect(x, h.y + 4f - bump * 6f, 70f + bump * 12f, 70f + bump * 12f), RDArt.Icon("rp"), RDArt.Yellow);
            RDArt.Text(new Rect(x + 86f, h.y - 2f, 160f, 60f), rp.ToString(), RDArt.Style(54), Color.Lerp(RDArt.Yellow, Color.white, bump), 3f, 4f);
            RDArt.Text(new Rect(x + 86f, h.y + 52f, 200f, 22f), "RESEARCH POINTS", RDArt.Style(15, false, bold: true), RDArt.Grey, 0f, 0f);

            // Clearance and army
            int stage = Tuning.StageNumber;
            int clearance = Tuning.Clearance(stage), loop = Tuning.Loop(stage);
            float cx = h.xMax - 400f;
            RDArt.Text(new Rect(cx, h.y + 4f, 200f, 30f), "CLEARANCE", RDArt.Style(22), RDArt.Paper, 2f, 2f);
            for (int i = 0; i < 5; i++)
            {
                var pip = new Rect(cx + i * 26f, h.y + 40f, 20f, 20f);
                RDArt.Fill(new Rect(pip.x - 3f, pip.y - 3f, pip.width + 6f, pip.height + 6f), RDArt.Ink);
                RDArt.Fill(pip, i < clearance ? RDArt.Yellow : new Color(0.2f, 0.22f, 0.25f));
            }
            if (loop > 0) RDArt.Text(new Rect(cx + 138f, h.y + 36f, 120f, 30f), "LOOP " + loop, RDArt.Style(22), RDArt.Yellow, 2f, 2f);
            RDArt.Text(new Rect(cx + 200f, h.y + 4f, 120f, 30f), "ARMY", RDArt.Style(22), RDArt.Paper, 2f, 2f);
            RDArt.Text(new Rect(cx + 200f, h.y + 32f, 160f, 36f), $"{ClientArmy.CapCount(jack)} / {HJResearch.Cap(jack)}", RDArt.Style(30), RDArt.Yellow, 2f, 2f);

            // close
            var close = new Rect(h.xMax - 66f, h.y + 10f, 58f, 58f);
            bool over = close.Contains(Event.current.mousePosition);
            RDArt.Frame(close, over ? "plate_sel" : "plate", 18, Color.white);
            RDArt.Text(close, "X", RDArt.Style(34, true, TextAnchor.MiddleCenter), over ? RDArt.Ink : RDArt.Yellow, over ? 0f : 2f, 0f);
            RDArt.Text(new Rect(h.xMax - 140f, h.y + 70f, 140f, 20f), $"[{JackConfig.ResearchKey.Value}] CLOSE", RDArt.Style(14, false, TextAnchor.MiddleRight, bold: true), RDArt.Grey, 0f, 0f);
            if (Event.current.type == EventType.MouseDown && over) { Close(); Event.current.Use(); }
        }

        private void Tabs(CharacterMaster jack, Vector2 mouse)
        {
            float x = Frame.x + 16f, y = Frame.y + 106f;
            foreach (var br in ResearchCatalog.Branches)
            {
                var r = new Rect(x, y, 300f, 66f);
                y += 74f;
                bool open = HJResearch.BranchOpen(br);
                bool sel = br.id == branch;
                bool over = r.Contains(mouse);
                RDArt.Frame(r, sel ? "plate_sel" : open ? "plate" : "plate_lock", 18, over && !sel && open ? new Color(1.25f, 1.25f, 1.25f) : Color.white);
                var tagColor = sel ? RDArt.Ink : open ? br.accent : RDArt.Grey;
                RDArt.Text(new Rect(r.x + 16f, r.y + 2f, 90f, 62f), br.tag, RDArt.Style(36), tagColor, sel ? 0f : 2f, sel ? 0f : 3f);
                var nameStyle = RDArt.Style(18, true, TextAnchor.UpperLeft);
                RDArt.Text(new Rect(r.x + 104f, r.y + 10f, 190f, 24f), br.name, nameStyle, sel ? RDArt.Ink : open ? RDArt.Paper : RDArt.Grey, sel ? 0f : 1.5f, 0f);
                if (open)
                {
                    int mask = HJResearch.Mask(jack, br.id);
                    for (int i = 0; i < 5; i++)
                    {
                        var pip = new Rect(r.x + 106f + i * 22f, r.y + 40f, 16f, 12f);
                        RDArt.Fill(new Rect(pip.x - 2f, pip.y - 2f, pip.width + 4f, pip.height + 4f), RDArt.Ink);
                        bool has = (mask & (1 << i)) != 0;
                        RDArt.Fill(pip, has ? (sel ? RDArt.Ink : RDArt.Yellow) : sel ? new Color(0.55f, 0.43f, 0.1f) : new Color(0.22f, 0.24f, 0.27f));
                    }
                }
                else
                {
                    RDArt.Image(new Rect(r.xMax - 44f, r.y + 16f, 32f, 32f), RDArt.Icon("lock"), RDArt.Grey);
                    RDArt.Text(new Rect(r.x + 106f, r.y + 36f, 160f, 20f), "CLEARANCE " + br.clearance, RDArt.Style(14, false, bold: true), RDArt.Grey, 0f, 0f);
                }
                if (Event.current.type == EventType.MouseDown && over && Event.current.button == 0)
                {
                    if (open && !sel) { branch = br.id; picked = null; Sound("Play_UI_menuClick"); }
                    else if (!open) Sound("Play_UI_insufficient_funds");
                    Event.current.Use();
                }
            }
        }

        private static Rect NodeRect(Rect t, int slot)
        {
            const float s = 132f;
            float[] cx = { t.x + 118f, t.x + 118f, t.x + 336f, t.x + 336f, t.x + 556f };
            float[] cy = { t.y + 262f, t.y + 488f, t.y + 262f, t.y + 488f, t.y + 375f };
            return new Rect(cx[slot] - s * 0.5f, cy[slot] - s * 0.5f, s, s);
        }

        private void Tree(CharacterMaster jack, Vector2 mouse, float now)
        {
            var br = ResearchCatalog.Get(branch);
            var t = new Rect(Frame.x + 332f, Frame.y + 106f, 900f, 658f);
            var inner = new Rect(t.x + 8f, t.y + 8f, t.width - 16f, t.height - 16f);

            // the backdrop: blueprint grid, speed lines, the branch tag, the inked loader, a fade so the tree reads
            RDArt.Fill(inner, new Color(0.07f, 0.085f, 0.105f, 1f));
            RDArt.Tile(inner, RDArt.Tex("grid", true), 1f, new Color(1f, 1f, 1f, 0.55f));
            RDArt.Image(new Rect(inner.x + inner.width * 0.25f, inner.y, inner.width * 0.75f, inner.height), RDArt.Tex("speedlines"), new Color(br.accent.r, br.accent.g, br.accent.b, 0.9f));
            var wm = RDArt.Style(300, true, TextAnchor.UpperRight);
            RDArt.Text(new Rect(inner.x, inner.y - 40f, inner.width - 10f, 340f), br.tag, wm, new Color(br.accent.r, br.accent.g, br.accent.b, 0.1f), 0f, 0f);
            var still = Background(br);
            if (still)
            {
                float hgt = inner.height * (br.preview.Length > 1 ? 0.9f : 1.08f);
                float wdt = hgt * still.width / still.height;
                var dest = new Rect(inner.xMax - wdt + wdt * 0.06f, inner.yMax - hgt + hgt * 0.04f, wdt, hgt);
                Cropped(dest, inner, still, Color.white);
            }
            else if (RDSnapshot.Busy)
                RDArt.Text(new Rect(inner.xMax - 360f, inner.yMax - 60f, 340f, 40f), "RENDERING...", RDArt.Style(24, true, TextAnchor.MiddleRight), RDArt.Grey, 1.5f, 0f);
            RDArt.Image(new Rect(inner.x, inner.y, inner.width * 0.72f, inner.height), RDArt.Tex("fade"), new Color(0.06f, 0.075f, 0.095f, 0.93f));
            RDArt.Tile(inner, RDArt.Tex("halftone", true), 0.75f, new Color(0f, 0f, 0f, 0.1f));
            RDArt.Image(inner, RDArt.Tex("vignette"), new Color(0f, 0f, 0f, 0.8f));
            RDArt.Frame(t, "panel", 40, new Color(1f, 1f, 1f, 1f));

            // title
            RDArt.Text(new Rect(t.x + 30f, t.y + 22f, 700f, 52f), br.name, RDArt.Style(44), br.accent, 3f, 4f);
            RDArt.Text(new Rect(t.x + 32f, t.y + 72f, 600f, 26f), br.blurb, RDArt.Style(19, false, bold: true), RDArt.Paper, 1.2f, 2f);

            // column heads
            var head = RDArt.Style(17, true, TextAnchor.MiddleCenter);
            RDArt.Text(new Rect(t.x + 38f, t.y + 150f, 160f, 24f), $"TIER 1  ·  {ResearchCatalog.TierOneCost} RP", head, RDArt.Grey, 1.5f, 0f);
            RDArt.Text(new Rect(t.x + 256f, t.y + 150f, 160f, 24f), $"TIER 2  ·  {ResearchCatalog.TierTwoCost} RP", head, RDArt.Grey, 1.5f, 0f);
            RDArt.Text(new Rect(t.x + 466f, t.y + 262f, 180f, 24f), $"CAPSTONE  ·  {ResearchCatalog.CapstoneCost} RP", head, RDArt.Grey, 1.5f, 0f);

            // wires
            int mask = HJResearch.Mask(jack, branch);
            Color Lit(int from) => (mask & (1 << from)) != 0 ? RDArt.Yellow : new Color(0.24f, 0.26f, 0.29f);
            for (int row = 0; row < 2; row++)
            {
                var a = NodeRect(t, row); var b = NodeRect(t, row + 2);
                RDArt.Wire(new Vector2(a.xMax, a.center.y), new Vector2(b.x, b.center.y), Lit(row));
            }
            var cap = NodeRect(t, 4);
            float midX = (NodeRect(t, 2).xMax + cap.x) * 0.5f;
            for (int row = 0; row < 2; row++)
            {
                var a = NodeRect(t, row + 2);
                var c = Lit(row + 2);
                RDArt.Wire(new Vector2(a.xMax, a.center.y), new Vector2(midX, a.center.y), c);
                RDArt.Wire(new Vector2(midX, a.center.y), new Vector2(midX, cap.center.y), c);
            }
            RDArt.Wire(new Vector2(midX, cap.center.y), new Vector2(cap.x, cap.center.y), (mask & 12) == 12 ? RDArt.Yellow : new Color(0.24f, 0.26f, 0.29f));

            // nodes
            foreach (var node in br.nodes)
            {
                var r = NodeRect(t, node.Slot);
                var status = HJResearch.StatusOf(jack, node);
                if (status == HJResearch.Status.Owned && ownedSeen.Add(node.id)) { boughtAt[node.id] = now; Sound("Play_UI_menuClick"); HandsomeJack.Runtime.HJSounds.Play("FX_Digistruct_Shot", Camera.main ? Camera.main.transform.position : Vector3.zero, 0.9f); }
                bool over = r.Contains(mouse);
                if (over) hovered = node.id;
                bool sel = picked == node.id;

                float pop = boughtAt.TryGetValue(node.id, out var at) ? Mathf.Clamp01(1f - (now - at) / 0.45f) : 0f;
                var draw = Grow(r, pop * 18f + (over ? 4f : 0f));

                if (status == HJResearch.Status.Available)
                    RDArt.Image(Grow(draw, 46f), RDArt.Tex("glow"), new Color(1f, 0.8f, 0.2f, 0.35f + 0.25f * Mathf.Sin(now * 4f)));
                if (sel) RDArt.Image(Grow(draw, 40f), RDArt.Tex("glow"), new Color(1f, 1f, 1f, 0.55f));

                string tile = status == HJResearch.Status.Owned ? "node_owned" : status == HJResearch.Status.Available ? "node_open"
                    : status == HJResearch.Status.NeedsRP ? "node_rp" : "node_locked";
                RDArt.Image(draw, RDArt.Tex(tile), Color.white);
                var iconTint = status == HJResearch.Status.Owned ? new Color(0.16f, 0.14f, 0.1f) : status == HJResearch.Status.Available ? RDArt.Yellow
                    : status == HJResearch.Status.NeedsRP ? RDArt.Paper : new Color(0.34f, 0.35f, 0.37f);
                RDArt.Image(Grow(draw, -26f), RDArt.Icon(node.icon), iconTint);
                if (pop > 0f) RDArt.Image(draw, RDArt.Tex("glow"), new Color(1f, 1f, 1f, pop));

                bool locked = status == HJResearch.Status.NeedsClearance || status == HJResearch.Status.NeedsLoop || status == HJResearch.Status.NeedsPrereq;
                if (locked) RDArt.Image(new Rect(draw.xMax - 40f, draw.y - 6f, 40f, 40f), RDArt.Icon("lock"), RDArt.Grey);

                // cost badge
                var badge = new Rect(draw.xMax - 62f, draw.yMax - 26f, 72f, 34f);
                if (status == HJResearch.Status.Owned)
                {
                    RDArt.Frame(badge, "badge", 12, RDArt.Ink);
                    RDArt.Text(badge, "DONE", RDArt.Style(18, true, TextAnchor.MiddleCenter), RDArt.Yellow, 0f, 0f);
                }
                else
                {
                    bool afford = HJResearch.RP(jack) >= node.Cost;
                    RDArt.Frame(badge, "badge", 12, afford ? RDArt.Yellow : new Color(0.45f, 0.47f, 0.5f));
                    RDArt.Text(badge, node.Cost + " RP", RDArt.Style(19, true, TextAnchor.MiddleCenter), RDArt.Ink, 0f, 0f);
                }

                var label = RDArt.Style(17, true, TextAnchor.UpperCenter, wrap: true);
                var lc = status == HJResearch.Status.Owned ? RDArt.Yellow : locked ? RDArt.Grey : RDArt.Paper;
                RDArt.Text(new Rect(r.center.x - 100f, r.yMax + 14f, 200f, 44f), node.name.ToUpperInvariant(), label, lc, 1.5f, 2f);

                if (Event.current.type == EventType.MouseDown && over && Event.current.button == 0)
                {
                    picked = node.id;
                    Sound("Play_UI_menuClick");
                    if (Event.current.clickCount >= 2) TryBuy(node);
                    Event.current.Use();
                }
            }
            if (!picked.HasValue) picked = FirstUseful(jack, br);
        }

        private static Node FirstUseful(CharacterMaster jack, RDBranch br)
        {
            foreach (var n in br.nodes) if (HJResearch.StatusOf(jack, n) == HJResearch.Status.Available) return n.id;
            foreach (var n in br.nodes) if (HJResearch.StatusOf(jack, n) != HJResearch.Status.Owned) return n.id;
            return br.nodes[0].id;
        }

        private void Details(CharacterBody body, CharacterMaster jack, Vector2 mouse, float now)
        {
            var d = new Rect(Frame.x + 1248f, Frame.y + 106f, Frame.width - 1264f, 658f);
            RDArt.Frame(d, "panel", 40, Color.white);
            var id = hovered ?? picked;
            if (!id.HasValue) return;
            var node = ResearchCatalog.Get(id.Value);
            var br = ResearchCatalog.Get(node.Branch);
            var status = HJResearch.StatusOf(jack, node);

            RDArt.Tile(new Rect(d.x + 22f, d.y + 22f, d.width - 44f, 12f), RDArt.Tex("hazard", true), 0.4f, Color.white);
            var tile = new Rect(d.x + 24f, d.y + 54f, 128f, 128f);
            RDArt.Image(tile, RDArt.Tex(status == HJResearch.Status.Owned ? "node_owned" : "node_open"), Color.white);
            RDArt.Image(Grow(tile, -24f), RDArt.Icon(node.icon), status == HJResearch.Status.Owned ? new Color(0.16f, 0.14f, 0.1f) : RDArt.Yellow);

            string tier = node.Capstone ? "CAPSTONE" : "TIER " + node.Tier;
            RDArt.Text(new Rect(tile.xMax + 18f, d.y + 52f, d.width - 190f, 24f), $"{tier}  ·  {br.tag}", RDArt.Style(18), br.accent, 1.5f, 0f);
            var nameStyle = RDArt.Style(34, true, TextAnchor.UpperLeft, wrap: true);
            RDArt.Text(new Rect(tile.xMax + 18f, d.y + 78f, d.width - 190f, 110f), node.name.ToUpperInvariant(), nameStyle, RDArt.Paper, 2.5f, 3f);

            var bodyStyle = RDArt.Style(23, false, TextAnchor.UpperLeft, wrap: true, bold: true);
            RDArt.Plain(new Rect(d.x + 28f, d.y + 204f, d.width - 56f, 110f), node.effect, bodyStyle, RDArt.Paper);
            float y = d.y + 318f;
            if (!string.IsNullOrEmpty(node.basis))
            {
                RDArt.Plain(new Rect(d.x + 28f, y, d.width - 56f, 24f), "BORDERLANDS 2:  " + node.basis, RDArt.Style(15, false, bold: true), RDArt.Grey);
                y += 32f;
            }

            // what it needs
            RDArt.Fill(new Rect(d.x + 28f, y, d.width - 56f, 3f), new Color(1f, 1f, 1f, 0.12f));
            y += 14f;
            RDArt.Text(new Rect(d.x + 28f, y, 200f, 26f), "REQUIRES", RDArt.Style(20), RDArt.Yellow, 1.5f, 0f);
            y += 32f;
            int clearance = Mathf.Max(br.clearance, node.clearance);
            Need(ref y, d, $"Clearance {clearance}", Tuning.Clearance(Tuning.StageNumber) >= clearance);
            int mask = HJResearch.Mask(jack, node.Branch);
            for (int s = 0; s < 4; s++)
                if ((node.RequiresMask & (1 << s)) != 0) Need(ref y, d, br.nodes[s].name, (mask & (1 << s)) != 0);
            if (node.Capstone) Need(ref y, d, "Loop 1", HJResearch.Loop >= 1);
            if (status != HJResearch.Status.Owned) Need(ref y, d, $"{node.Cost} Research Points (you have {HJResearch.RP(jack)})", HJResearch.RP(jack) >= node.Cost);

            // the button
            var btn = new Rect(d.x + 24f, d.yMax - 132f, d.width - 48f, 82f);
            bool atTerminal = HJResearch.AtTerminal(jack);
            bool can = status == HJResearch.Status.Available && atTerminal && now - requestedAt > 0.4f;
            bool over = btn.Contains(mouse);
            string label = status == HJResearch.Status.Owned ? "RESEARCHED"
                : status == HJResearch.Status.Available && !atTerminal ? "USE AN R&D TERMINAL"
                : status == HJResearch.Status.Available ? $"RESEARCH  ·  {node.Cost} RP"
                : status == HJResearch.Status.NeedsRP ? "NOT ENOUGH RP"
                : status == HJResearch.Status.NeedsLoop ? "LOOP 1 REQUIRED"
                : status == HJResearch.Status.NeedsClearance ? "CLEARANCE REQUIRED" : "LOCKED";
            RDArt.Frame(over && can ? Grow(btn, 3f) : btn, can ? "button" : "button_off", 18, Color.white);
            RDArt.Text(btn, label, RDArt.Style(34, true, TextAnchor.MiddleCenter), can ? RDArt.Ink : status == HJResearch.Status.Owned ? RDArt.Yellow : RDArt.Grey, can ? 0f : 2f, 0f);
            if (Event.current.type == EventType.MouseDown && over && Event.current.button == 0)
            {
                if (can) TryBuy(node);
                else if (status != HJResearch.Status.Owned) Sound("Play_UI_insufficient_funds");
                Event.current.Use();
            }
            RDArt.Plain(new Rect(d.x + 24f, d.yMax - 44f, d.width - 48f, 18f), atTerminal ? "Double-click a node to research it." : "Terminals appear near you each stage and by the charged teleporter.", RDArt.Style(13, false, TextAnchor.MiddleCenter, bold: true), RDArt.Grey);
        }

        private static void Need(ref float y, Rect d, string what, bool met)
        {
            var box = new Rect(d.x + 30f, y + 3f, 18f, 18f);
            RDArt.Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), RDArt.Ink);
            RDArt.Fill(box, met ? RDArt.Yellow : new Color(0.3f, 0.12f, 0.1f));
            if (!met) RDArt.Text(box, "×", RDArt.Style(18, false, TextAnchor.MiddleCenter, bold: true), RDArt.Red, 0f, 0f);
            RDArt.Plain(new Rect(d.x + 60f, y, d.width - 90f, 26f), what, RDArt.Style(19, false, bold: true), met ? RDArt.Paper : RDArt.Red);
            y += 30f;
        }

        private void TryBuy(RDNode node)
        {
            var body = Barks.LocalJackBody();
            if (!body || HJResearch.StatusOf(body.master, node) != HJResearch.Status.Available || !HJResearch.AtTerminal(body.master))
            {
                Sound("Play_UI_insufficient_funds");
                return;
            }
            requestedAt = Time.unscaledTime;
            // The host is the server: apply it now (single player is paused while R&D is open, and a paused game runs
            // no entity states). Clients send it to the host as a state.
            if (UnityEngine.Networking.NetworkServer.active) HJResearch.ServerBuy(body.master, node.id);
            else ResearchPurchase.Request(body, node.id);
        }

        private void Roster(CharacterBody body, CharacterMaster jack, Vector2 mouse)
        {
            var r = new Rect(Frame.x + 16f, Frame.y + 778f, Frame.width - 32f, 170f);
            RDArt.Text(new Rect(r.x + 8f, r.y, 300f, 34f), "CALL LOADER", RDArt.Style(30), RDArt.Yellow, 2f, 3f);
            RDArt.Plain(new Rect(r.x + 210f, r.y + 6f, 1200f, 26f),
                "Click a loader to have Call Loader send it. In a fight, hold Call Loader for the wheel. Each loader has its own cooldown.",
                RDArt.Style(17, false, bold: true), RDArt.Grey);
            int n = LoaderRoster.All.Length;
            float gap = 10f, w = (r.width - gap * (n - 1)) / n, h = 124f;
            for (int i = 0; i < n; i++)
            {
                var e = LoaderRoster.All[i];
                var c = new Rect(r.x + i * (w + gap), r.y + 42f, w, h);
                bool unlocked = LoaderRoster.Unlocked(jack, e);
                bool sel = LoaderRoster.Selected == e;
                bool over = c.Contains(mouse);
                RDArt.Frame(c, sel ? "plate_sel" : unlocked ? "plate" : "plate_lock", 18, over && !sel && unlocked ? new Color(1.25f, 1.25f, 1.25f) : Color.white);
                var pic = e == RosterEntry.Surprise ? RDArt.Icon("question") : RDSnapshot.Get("ro_" + e, new[] { LoaderRoster.Type(e) }, 256, 22f);
                var picRect = new Rect(c.x + 6f, c.y + 6f, 82f, h - 12f);
                if (pic) RDArt.Image(picRect, pic, unlocked ? Color.white : new Color(0.3f, 0.3f, 0.32f), ScaleMode.ScaleToFit);
                var tagColor = sel ? RDArt.Ink : unlocked ? RDArt.Paper : RDArt.Grey;
                RDArt.Text(new Rect(c.x + 88f, c.y + 10f, w - 92f, 34f), LoaderRoster.Short(e), RDArt.Style(30), tagColor, sel ? 0f : 2f, 0f);
                var small = RDArt.Style(14, false, TextAnchor.UpperLeft, wrap: true, bold: true);
                string line;
                if (!unlocked) line = LoaderRoster.LockReason(e);
                else
                {
                    float left = LoaderRoster.Remaining(e);
                    line = float.IsInfinity(left) ? "Called this stage" : left > 0f ? $"Ready in {Mathf.CeilToInt(left)}s"
                        : e == RosterEntry.Saturn ? "Once per stage" : $"{Mathf.RoundToInt(LoaderRoster.Cooldown(body, e))}s cooldown";
                }
                RDArt.Plain(new Rect(c.x + 88f, c.y + 46f, w - 94f, 72f), line, small, sel ? RDArt.Ink : unlocked ? RDArt.Paper : RDArt.Grey);
                if (!unlocked) RDArt.Image(new Rect(c.xMax - 34f, c.y + 8f, 26f, 26f), RDArt.Icon("lock"), RDArt.Grey);
                if (Event.current.type == EventType.MouseDown && over && Event.current.button == 0)
                {
                    if (unlocked) { LoaderRoster.Selected = e; Sound("Play_UI_menuClick"); }
                    else Sound("Play_UI_insufficient_funds");
                    Event.current.Use();
                }
            }
        }

        // ---------------------------------------------------------------- helpers
        private static Rect Grow(Rect r, float by) => new Rect(r.x - by * 0.5f, r.y - by * 0.5f, r.width + by, r.height + by);

        /// <summary>Draws a texture into dest, cut to clip.</summary>
        private static void Cropped(Rect dest, Rect clip, Texture tex, Color tint)
        {
            var vis = Rect.MinMaxRect(Mathf.Max(dest.xMin, clip.xMin), Mathf.Max(dest.yMin, clip.yMin), Mathf.Min(dest.xMax, clip.xMax), Mathf.Min(dest.yMax, clip.yMax));
            if (vis.width <= 0f || vis.height <= 0f || Event.current.type != EventType.Repaint) return;
            float u0 = (vis.xMin - dest.xMin) / dest.width, u1 = (vis.xMax - dest.xMin) / dest.width;
            float v1 = 1f - (vis.yMin - dest.yMin) / dest.height, v0 = 1f - (vis.yMax - dest.yMin) / dest.height;
            var old = GUI.color;
            GUI.color = old * tint;
            GUI.DrawTextureWithTexCoords(vis, tex, new Rect(u0, v0, u1 - u0, v1 - v0), true);
            GUI.color = old;
        }
    }
}
