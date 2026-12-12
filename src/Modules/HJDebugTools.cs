using System.Linq;
using HandsomeJack.Army;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Runtime;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Modules
{
    /// <summary>
    /// Hidden Hyperion debug tools for testing the mod.
    ///
    /// Unlock (once, saved in the config): on the character select screen, with Handsome Jack selected, enter the Konami
    /// code on the keyboard: Up Up Down Down Left Right Left Right B A. Jack confirms it. After that, press the debug key
    /// (F7 by default) during a run as Jack to open the panel. The tools change the game, so they work for the host (or in
    /// single player) only.
    /// </summary>
    public class HJDebugTools : MonoBehaviour
    {
        private static readonly KeyCode[] Code =
        {
            KeyCode.UpArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.DownArrow,
            KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.B, KeyCode.A
        };
        private int progress;
        private float lastKey, selectCheck;
        private bool onSelectScreen, open;
        private Rect window = new Rect(40, 80, 330, 560);
        private Vector2 scroll;
        private static bool spawnsPaused, robotsInvincible;

        public static bool Unlocked => JackConfig.DebugToolsUnlocked != null && JackConfig.DebugToolsUnlocked.Value;

        private void Update()
        {
            if (!Unlocked) WatchForCode();
            else if (JackConfig.DebugMenuKey != null && Input.GetKeyDown(JackConfig.DebugMenuKey.Value) && Barks.LocalJackBody()) open = !open;
            if (open && !Barks.LocalJackBody()) open = false;
            if (robotsInvincible && NetworkServer.active) KeepRobotsInvincible();
            if (spawnsPaused && NetworkServer.active) foreach (var d in CombatDirector.instancesList) if (d && d.enabled) d.enabled = false;   // new stages too
        }

        // ---------------- unlock ----------------

        private void WatchForCode()
        {
            if ((selectCheck -= Time.unscaledDeltaTime) <= 0f)
            {
                selectCheck = 0.5f;
                onSelectScreen = FindObjectOfType<RoR2.UI.CharacterSelectController>() && JackSelected();
                if (!onSelectScreen) progress = 0;
            }
            if (!onSelectScreen || !Input.anyKeyDown) return;
            if (Time.unscaledTime - lastKey > 3f) progress = 0;   // too slow: start over
            lastKey = Time.unscaledTime;
            if (Input.GetKeyDown(Code[progress])) progress++;
            else progress = Input.GetKeyDown(Code[0]) ? 1 : 0;
            if (progress < Code.Length) return;

            progress = 0;
            JackConfig.DebugToolsUnlocked.Value = true;
            JackConfig.Save();
            Chat.AddMessage("<color=#FFD24A>HYPERION DEBUG TOOLS UNLOCKED.</color> Press " + JackConfig.DebugMenuKey.Value + " during a run as Handsome Jack.");
            RoR2.Util.PlaySound("Play_UI_achievementUnlock", RoR2Application.instance ? RoR2Application.instance.gameObject : gameObject);
        }

        private static bool JackSelected()
        {
            var jack = JackSurvivor.Body ? BodyCatalog.FindBodyIndex(JackSurvivor.Body) : BodyIndex.None;
            if (jack == BodyIndex.None) return false;
            var user = NetworkUser.readOnlyLocalPlayersList.FirstOrDefault();
            return user && user.bodyIndexPreference == jack;
        }

        // ---------------- panel ----------------

        private void OnGUI()
        {
            if (!open || !Unlocked) return;
            window = GUILayout.Window(0x4A41434B, window, Panel, "Hyperion Debug Tools");
        }

        private void Panel(int id)
        {
            var jack = Barks.LocalJackBody();
            if (!NetworkServer.active)
            {
                GUILayout.Label("Only the host can use the debug tools.");
                GUI.DragWindow();
                return;
            }
            var army = jack ? ArmyRegistry.GetOrCreate(jack.master) : null;
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label($"Stage {Tuning.StageNumber}   Clearance {Tuning.Clearance(Tuning.StageNumber)}   Loop {Tuning.Loop(Tuning.StageNumber)}");
            if (army != null) GUILayout.Label($"Army {army.CapUsed()} / {army.Cap}   (all robots: {army.robots.Count(r => r != null && r.Alive)})");

            GUILayout.Space(6);
            GUILayout.Label("<b>Spawn at crosshair</b>");
            if (army != null && jack)
            {
                foreach (var row in new[]
                {
                    new[] { RobotType.GunLoader, RobotType.ExpLoader, RobotType.WarLoader },
                    new[] { RobotType.BulLoader, RobotType.IonLoader, RobotType.Surveyor },
                    new[] { RobotType.BadassLoader, RobotType.SuperBadassLoader, RobotType.Saturn },
                })
                {
                    GUILayout.BeginHorizontal();
                    foreach (var type in row)
                        if (GUILayout.Button(Short(type))) Spawn(army, jack, type);
                    GUILayout.EndHorizontal();
                }
                if (GUILayout.Button("Constructor drop")) ArmyRegistry.ConstructorDrop(jack, Aim(jack));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Fill army to cap"))
                    for (int i = army.FreeSlots; i > 0; i--) ArmyRegistry.CallLoader(jack, Aim(jack) + Random.insideUnitSphere.Flat() * 6f);
                if (GUILayout.Button("Recycle oldest")) ArmyRegistry.RecycleOldest(army);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>Research and Development</b>");
            if (jack)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+10 RP")) Research.HJResearch.ServerAddRP(jack.master, 10);
                if (GUILayout.Button("+50 RP")) Research.HJResearch.ServerAddRP(jack.master, 50);
                if (GUILayout.Button("Research all")) Research.HJResearch.ServerUnlockAll(jack.master);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("<b>Clearance</b>");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tuning.DebugClearance == 0 ? "[Auto]" : "Auto")) Tuning.DebugClearance = 0;
            for (int c = 1; c <= 5; c++)
                if (GUILayout.Button(Tuning.DebugClearance == c ? "[" + c + "]" : c.ToString())) Tuning.DebugClearance = c;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("<b>Robots</b>");
            bool inv = GUILayout.Toggle(robotsInvincible, " Robots can't be hurt");
            if (inv != robotsInvincible)
            {
                robotsInvincible = inv;
                if (!inv) ForEachRobot(b => b.healthComponent.godMode = false);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Blow off limbs")) ForEachRobot(b => { if (b.GetComponent<HJRobot>().canLoseLimbs) { b.AddBuff(JackBuffs.ArmLost); b.AddBuff(JackBuffs.LegLost); } });
            if (GUILayout.Button("Repair limbs")) ForEachRobot(b => { while (b.HasBuff(JackBuffs.ArmLost) || b.HasBuff(JackBuffs.LegLost)) Hooks.LimbSystem.RepairOneLimb(b); });
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Damage to 40%")) ForEachRobot(b => Hurt(b, 0.4f));
            if (GUILayout.Button("Heal all")) ForEachRobot(b => b.healthComponent.HealFraction(1f, default));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ION shields up")) ForEachRobot(b => Force(b, RobotType.IonLoader, () => new SkillStates.Robots.IonSystemLink()));
            if (GUILayout.Button("Siege mode")) ForEachRobot(b =>
            {
                var t = b.GetComponent<HJRobot>().type;
                if (t == RobotType.WarLoader || t == RobotType.BadassLoader || t == RobotType.SuperBadassLoader) SetWeapon(b, new SkillStates.Robots.RocketVolley());
            });
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Prime EXPs")) ForEachRobot(b => Force(b, RobotType.ExpLoader, () => new SkillStates.Robots.ExpPrime()));
            if (GUILayout.Button("Detonate EXPs")) ForEachRobot(b => Force(b, RobotType.ExpLoader, () => new SkillStates.Robots.ExpExplode()));
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Kill all robots")) { robotsInvincible = false; ForEachRobot(b => { b.healthComponent.godMode = false; b.healthComponent.Suicide(); }); }

            GUILayout.Space(6);
            GUILayout.Label("<b>Jack and enemies</b>");
            if (jack && GUILayout.Button("Reset Jack's cooldowns") && jack.skillLocator) jack.skillLocator.ResetSkills();
            bool paused = GUILayout.Toggle(spawnsPaused, " Pause enemy spawns");
            if (paused != spawnsPaused) { spawnsPaused = paused; foreach (var d in CombatDirector.instancesList) if (d) d.enabled = !paused; }
            if (GUILayout.Button("Kill all enemies"))
                foreach (var b in CharacterBody.readOnlyInstancesList.ToList())
                    if (b && b.teamComponent && b.teamComponent.teamIndex == TeamIndex.Monster && b.healthComponent) b.healthComponent.Suicide();

            GUILayout.EndScrollView();
            if (GUILayout.Button("Close (" + JackConfig.DebugMenuKey.Value + ")")) open = false;
            GUI.DragWindow();
        }

        private static string Short(RobotType t) => t.ToString().Replace("Loader", "").Replace("SuperBadass", "S.Badass");

        private static Vector3 Aim(CharacterBody jack)
        {
            var ray = jack.inputBank ? jack.inputBank.GetAimRay() : new Ray(jack.corePosition, jack.transform.forward);
            return AimPoint.Ground(ray, 60f);
        }

        private static void Spawn(JackArmy army, CharacterBody jack, RobotType type)
        {
            var at = Aim(jack);
            if (type == RobotType.Surveyor) ArmyRegistry.SpawnNow(army, type, at + Vector3.up * 3f, ArrivalKind.QuickDigistruct);
            else ArmyRegistry.Moonshot(army, type, at, 0f);   // debug spawns ignore the cap and hurt nothing on landing
        }

        private static void ForEachRobot(System.Action<CharacterBody> act)
        {
            foreach (var b in CharacterBody.readOnlyInstancesList.ToList())
                if (b && b.GetComponent<HJRobot>() && b.healthComponent && b.healthComponent.alive) act(b);
        }

        private static void Hurt(CharacterBody b, float toFraction)
        {
            var hc = b.healthComponent;
            float target = hc.fullCombinedHealth * toFraction;
            if (hc.combinedHealth <= target) return;
            hc.TakeDamage(new DamageInfo
            {
                damage = hc.combinedHealth - target,
                position = b.corePosition,
                procCoefficient = 0f,
                damageType = DamageType.BypassArmor | DamageType.BypassBlock,
                damageColorIndex = DamageColorIndex.Item
            });
        }

        private static void Force(CharacterBody b, RobotType type, System.Func<EntityStates.EntityState> state)
        {
            if (b.GetComponent<HJRobot>().type == type) SetWeapon(b, state());
        }

        private static void SetWeapon(CharacterBody b, EntityStates.EntityState state)
        {
            var esm = EntityStateMachine.FindByCustomName(b.gameObject, "Weapon");
            if (esm) esm.SetInterruptState(state, EntityStates.InterruptPriority.Death);
        }

        private static void KeepRobotsInvincible()
        {
            foreach (var b in CharacterBody.readOnlyInstancesList)
                if (b && b.healthComponent && b.GetComponent<HJRobot>()) b.healthComponent.godMode = true;
        }

        private void OnDisable()
        {
            if (!NetworkServer.active) return;
            spawnsPaused = false;
        }
    }

    internal static class VectorFlat
    {
        public static Vector3 Flat(this Vector3 v) { v.y = 0f; return v; }
    }
}
