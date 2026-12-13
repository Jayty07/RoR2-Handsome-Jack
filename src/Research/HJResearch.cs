using System.Collections.Generic;
using System.Linq;
using HandsomeJack.Army;
using HandsomeJack.Components;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using R2API;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Research
{
    /// <summary>
    /// Research and Development state. Each Jack's Research Points and purchased nodes live on his master as hidden
    /// items: one item whose stack count is his RP balance, and one per branch whose stack count is a bitmask of the
    /// nodes bought. Inventories are networked and last the run, so clients can read the tree without any custom
    /// networking, a new run starts clean, and save mods keep it with the rest of the inventory.
    /// Purchases go to the server through the ResearchPurchase entity state.
    /// </summary>
    internal static class HJResearch
    {
        private static ItemDef rpItem, pingItem;
        private static readonly ItemDef[] branchItems = new ItemDef[9];

        public static void Init()
        {
            rpItem = MakeItem("HJResearchPoints");
            for (int i = 0; i < branchItems.Length; i++) branchItems[i] = MakeItem("HJResearch" + (Branch)i);
            pingItem = MakeItem("HJResearchTerminalUse");   // counts terminal uses, so the user's machine knows to open R&D
            HJTerminal.Init();
            HJDataChip.Init();

            RecalculateStatsAPI.GetStatCoefficients += OnStats;
            TeleporterInteraction.onTeleporterChargedGlobal += tp => { StageIncome(); HJTerminal.OnTeleporterCharged(tp); };
            CharacterBody.onBodyStartGlobal += b =>
            {
                if (NetworkServer.active && b && b.master && b.isPlayerControlled && IsJack(b)) HJTerminal.OnJackArrived(b);
            };
            GlobalEventManager.onDeathProcServer += OnDeath;
            Inventory.onInventoryChangedGlobal += OnInventoryChanged;
            Run.onRunStartGlobal += _ => { LoaderRoster.ResetLocal(); LoaderRoster.ResetServer(); kills.Clear(); };
        }

        private static ItemDef MakeItem(string name)
        {
            var def = ScriptableObject.CreateInstance<ItemDef>();
            def.name = name;
            def.nameToken = "HANDSOMEJACK_ITEM_" + name.ToUpperInvariant() + "_NAME";
            def.pickupToken = def.descriptionToken = def.loreToken = "";
#pragma warning disable CS0618 // the tier-def route needs an ItemTierDef asset; NoTier is what the game's own hidden items use
            def.deprecatedTier = ItemTier.NoTier;
#pragma warning restore CS0618
            def.hidden = true;
            def.canRemove = false;
            def.tags = new[] { ItemTag.CannotCopy, ItemTag.CannotSteal, ItemTag.AIBlacklist, ItemTag.BrotherBlacklist, ItemTag.CannotDuplicate };
            ContentAddition.AddItemDef(def);
            return def;
        }

        // ---------- reading state (server and clients) ----------

        public static int RP(CharacterMaster jack) =>
            jack && jack.inventory && rpItem ? jack.inventory.GetItemCountPermanent(rpItem.itemIndex) : 0;

        public static int Mask(CharacterMaster jack, Branch b) =>
            jack && jack.inventory && branchItems[(int)b] ? jack.inventory.GetItemCountPermanent(branchItems[(int)b].itemIndex) : 0;

        public static int TerminalUses(CharacterMaster jack) =>
            jack && jack.inventory && pingItem ? jack.inventory.GetItemCountPermanent(pingItem.itemIndex) : 0;

        /// <summary>Server: Jack used a terminal. His client sees the count go up and opens R&amp;D.</summary>
        public static void ServerPingTerminal(CharacterMaster jack)
        {
            if (NetworkServer.active && jack && jack.inventory) jack.inventory.GiveItemPermanent(pingItem.itemIndex, 1);
        }

        /// <summary>Can this Jack research right now? (Research At Terminals Only: he has to be at a terminal.)</summary>
        public static bool AtTerminal(CharacterMaster jack)
        {
            if (!JackConfig.ResearchAtTerminals.Value) return true;
            var body = jack ? jack.GetBody() : null;
            return body && HJTerminal.Near(body.corePosition);
        }

        public static bool Has(CharacterMaster jack, Node n) => (Mask(jack, (Branch)((int)n >> 3)) & (1 << ((int)n & 7))) != 0;

        /// <summary>The Jack a robot (or Jack himself) belongs to.</summary>
        public static CharacterMaster Owner(CharacterBody body)
        {
            if (!body || !body.master) return null;
            if (!body.GetComponent<HJRobot>()) return body.master;
            var own = body.master.minionOwnership;
            return own ? own.ownerMaster : null;
        }

        public static bool Has(CharacterBody robotOrJack, Node n) => Has(Owner(robotOrJack), n);
        public static bool Has(GameObject robotOrJack, Node n) => robotOrJack && Has(robotOrJack.GetComponent<CharacterBody>(), n);

        public static int Spent(CharacterMaster jack)
        {
            int total = 0;
            foreach (var br in ResearchCatalog.Branches)
                foreach (var node in br.nodes)
                    if ((Mask(jack, br.id) & node.Bit) != 0) total += node.Cost;
            return total;
        }

        public static int Loop => Tuning.DebugClearance > 0 ? 9 : Tuning.Loop(Tuning.StageNumber);

        public enum Status { Owned, Available, NeedsRP, NeedsPrereq, NeedsClearance, NeedsLoop }

        public static Status StatusOf(CharacterMaster jack, RDNode node)
        {
            var branch = ResearchCatalog.Get(node.Branch);
            int mask = Mask(jack, node.Branch);
            if ((mask & node.Bit) != 0) return Status.Owned;
            int clearance = Tuning.Clearance(Tuning.StageNumber);
            if (clearance < branch.clearance || clearance < node.clearance) return Status.NeedsClearance;
            if ((mask & node.RequiresMask) != node.RequiresMask) return Status.NeedsPrereq;
            if (node.Capstone && Loop < 1) return Status.NeedsLoop;
            if (RP(jack) < node.Cost) return Status.NeedsRP;
            return Status.Available;
        }

        public static bool BranchOpen(RDBranch b) => Tuning.Clearance(Tuning.StageNumber) >= b.clearance;

        /// <summary>The army cap with Expanded Bandwidth.</summary>
        public static int Cap(CharacterMaster jack) => Tuning.RobotCap(Tuning.StageNumber) + (Has(jack, Node.ArmyBandwidth) ? 2 : 0);

        // ---------- server: spending and income ----------

        public static bool ServerBuy(CharacterMaster jack, Node id)
        {
            if (!NetworkServer.active || !jack || !jack.inventory) return false;
            var node = ResearchCatalog.Get(id);
            if (node == null || StatusOf(jack, node) != Status.Available || !AtTerminal(jack)) return false;
            jack.inventory.RemoveItemPermanent(rpItem.itemIndex, node.Cost);
            jack.inventory.GiveItemPermanent(branchItems[(int)node.Branch].itemIndex, node.Bit);
            HandsomeJackPlugin.Log.LogInfo($"R&D: {jack.name} researched {node.name} ({node.Cost} RP).");
            DirtyRobots(jack);
            return true;
        }

        public static void ServerAddRP(CharacterMaster jack, int amount)
        {
            if (!NetworkServer.active || !jack || !jack.inventory || amount == 0) return;
            if (amount > 0) jack.inventory.GiveItemPermanent(rpItem.itemIndex, amount);
            else jack.inventory.RemoveItemPermanent(rpItem.itemIndex, Mathf.Min(-amount, RP(jack)));
        }

        /// <summary>Debug: every node, for testing.</summary>
        public static void ServerUnlockAll(CharacterMaster jack)
        {
            if (!NetworkServer.active || !jack || !jack.inventory) return;
            foreach (var br in ResearchCatalog.Branches)
            {
                int have = Mask(jack, br.id);
                if (have < 31) jack.inventory.GiveItemPermanent(branchItems[(int)br.id].itemIndex, 31 - have);
            }
            DirtyRobots(jack);
        }

        /// <summary>Is this the Handsome Jack survivor (not a robot, decoy or any other body)?</summary>
        public static bool IsJack(CharacterBody b) => b && b.GetComponent<JackArmyController>() && !b.GetComponent<HJRobot>();

        /// <summary>Every player playing Handsome Jack this run.</summary>
        public static IEnumerable<CharacterMaster> Jacks()
        {
            foreach (var pc in PlayerCharacterMasterController.instances)
            {
                var m = pc ? pc.master : null;
                if (m && m.bodyPrefab && m.bodyPrefab.GetComponent<JackArmyController>()) yield return m;
            }
        }

        /// <summary>Is someone playing Jack and alive right now?</summary>
        public static bool AnyLiveJack()
        {
            foreach (var m in Jacks())
            {
                var b = m.GetBody();
                if (IsJack(b) && b.healthComponent && b.healthComponent.alive) return true;
            }
            return false;
        }

        private static void StageIncome()
        {
            if (!NetworkServer.active) return;
            foreach (var jack in Jacks()) ServerAddRP(jack, JackConfig.ResearchPerStage.Value);
        }

        private static readonly Dictionary<CharacterMaster, int> kills = new Dictionary<CharacterMaster, int>();

        private static void OnDeath(DamageReport report)
        {
            if (!NetworkServer.active || report == null || !report.victimBody) return;
            var attacker = report.attackerBody;
            var robot = attacker ? attacker.GetComponent<HJRobot>() : null;
            var jack = attacker ? Owner(attacker) : null;
            if (!jack || !jack.bodyPrefab || !jack.bodyPrefab.GetComponent<JackArmyController>()) return;

            int rp = 0;
            if (report.victimIsBoss || report.victimBody.isChampion) rp += JackConfig.ResearchPerBoss.Value;
            if (robot)   // the rest is for the army's kills
            {
                if (report.victimIsElite) rp += JackConfig.ResearchPerElite.Value;
                kills.TryGetValue(jack, out int k);
                k++;
                int per = Mathf.Max(1, JackConfig.ResearchKillsPerPoint.Value);
                if (k >= per) { k -= per; rp++; }
                kills[jack] = k;
            }
            // As Hyperion data chips to pick up, or straight into the balance.
            if (rp > 0)
            {
                if (JackConfig.ResearchPickups.Value) HJDataChip.Drop(report.victimBody.corePosition, rp);
                else ServerAddRP(jack, rp);
            }
            if (!robot) return;

            // Field Promotion: a GUN Loader that's made 10 kills is rebuilt as a Badass Loader.
            if (robot.type == RobotType.GunLoader && Has(jack, Node.GunPromotion) && ++robot.kills >= 10)
                ArmyRegistry.Promote(attacker, RobotType.BadassLoader);
        }

        /// <summary>Robots' stats follow their Jack's research: when his tree changes, recalculate them (on every machine,
        /// so health bars agree).</summary>
        private static void OnInventoryChanged(Inventory inv)
        {
            var master = inv ? inv.GetComponent<CharacterMaster>() : null;
            if (!master || !master.bodyPrefab || !master.bodyPrefab.GetComponent<JackArmyController>()) return;
            DirtyRobots(master);
        }

        private static void DirtyRobots(CharacterMaster jack)
        {
            foreach (var b in ClientArmy.Owned(jack)) b.MarkAllStatsDirty();
        }

        // ---------- stat effects ----------

        private static void OnStats(CharacterBody body, RecalculateStatsAPI.StatHookEventArgs args)
        {
            var robot = body ? body.GetComponent<HJRobot>() : null;
            if (!robot) return;
            var jack = Owner(body);
            if (!jack) return;
            var t = robot.type;
            if (Has(jack, Node.ArmyPlating)) args.healthMultAdd += 0.15f;
            if (Has(jack, Node.ArmyFirmware)) args.damageMultAdd += 0.10f;
            switch (t)
            {
                case RobotType.GunLoader:
                    if (Has(jack, Node.GunAccuracy)) args.critAdd += 15f;
                    break;
                case RobotType.ExpLoader:
                    if (Has(jack, Node.ExpHairTrigger)) args.moveSpeedMultAdd += 0.2f;
                    break;
                case RobotType.IonLoader:
                    if (Has(jack, Node.IonQuickLink)) args.allSkills.cooldownMultAdd -= 0.3f;
                    break;
                case RobotType.BadassLoader:
                case RobotType.SuperBadassLoader:
                    if (Has(jack, Node.HeavyPlating)) args.healthMultAdd += 0.25f;
                    break;
                case RobotType.Surveyor:
                    if (Has(jack, Node.SurveyorShields)) args.baseShieldAdd += body.maxHealth * 0.5f;
                    break;
                case RobotType.ConstructorTurret:
                    if (Has(jack, Node.ConstructorTurret)) { args.healthMultAdd += 0.5f; args.damageMultAdd += 0.5f; }
                    break;
                case RobotType.Constructor:
                case RobotType.BadassConstructor:
                    if (Has(jack, Node.ConstructorNukes)) args.allSkills.cooldownMultAdd -= 0.4f;
                    break;
            }
        }
    }
}
