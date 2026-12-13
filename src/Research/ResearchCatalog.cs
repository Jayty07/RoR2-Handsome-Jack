using HandsomeJack.Content;
using UnityEngine;

namespace HandsomeJack.Research
{
    public enum Branch { Army, Gun, Exp, War, Bul, Ion, Heavy, Surveyor, Constructor }

    /// <summary>
    /// Every R&amp;D node. The value packs the branch (high bits) and the node's slot in its branch (low 3 bits):
    /// slots 0 and 1 are Tier 1, 2 and 3 are Tier 2 (each needing the Tier 1 node in its row), 4 is the Capstone
    /// (needs both Tier 2 nodes and Loop 1).
    /// </summary>
    public enum Node
    {
        ArmyPlating = 0, ArmyFirmware, ArmyDigistruct, ArmyItemSync, ArmyBandwidth,
        GunMagazine = 8, GunGrenadier, GunMarksman, GunAccuracy, GunPromotion,
        ExpHairTrigger = 16, ExpPayload, ExpLeap, ExpNapalm, ExpChain,
        WarBarrage = 24, WarBrace, WarSlugs, WarOptics, WarThunder,
        BulRiot = 32, BulBait, BulBuckshot, BulRecharge, BulBulwark,
        IonWide = 40, IonCapacitors, IonArc, IonQuickLink, IonLinked,
        HeavyBadass = 48, HeavyPlating, HeavySuperBadass, HeavyBackPod, HeavySaturn,
        SurveyorRepair = 56, SurveyorShields, SurveyorSwarm, SurveyorDive, SurveyorOverseer,
        ConstructorTurret = 64, ConstructorRapid, ConstructorFieldRepair, ConstructorNukes, ConstructorBadass,
    }

    internal class RDNode
    {
        public Node id;
        public string name, effect, basis, icon;
        public int clearance;   // on top of the branch's own

        public Branch Branch => (Branch)((int)id >> 3);
        public int Slot => (int)id & 7;
        public int Bit => 1 << Slot;
        public int Tier => Slot < 2 ? 1 : Slot < 4 ? 2 : 3;
        public bool Capstone => Slot == 4;
        public int Cost => Tier == 1 ? ResearchCatalog.TierOneCost : Tier == 2 ? ResearchCatalog.TierTwoCost : ResearchCatalog.CapstoneCost;
        /// <summary>Bits of the nodes this one needs.</summary>
        public int RequiresMask => Slot == 2 ? 1 : Slot == 3 ? 2 : Slot == 4 ? 12 : 0;
    }

    internal class RDBranch
    {
        public Branch id;
        public string name, tag, blurb;
        public int clearance;
        public RobotType[] preview;   // the model(s) rendered behind the tree
        public Color accent;
        public RDNode[] nodes;
    }

    internal static class ResearchCatalog
    {
        public const int TierOneCost = 3, TierTwoCost = 6, CapstoneCost = 15;

        public static readonly RDBranch[] Branches =
        {
            new RDBranch
            {
                id = Branch.Army, name = "HYPERION LOGISTICS", tag = "ARMY", clearance = 1, accent = new Color(1f, 0.82f, 0.15f),
                blurb = "Every robot Jack fields.",
                preview = new[] { RobotType.GunLoader, RobotType.WarLoader, RobotType.BulLoader },
                nodes = new[]
                {
                    N(Node.ArmyPlating, "Reinforced Plating", "All robots +15% max health.", "Loader armour plating", "plating"),
                    N(Node.ArmyFirmware, "Targeting Firmware", "All robots +10% damage.", "", "crosshair"),
                    N(Node.ArmyDigistruct, "Rapid Digistruct", "Robots stand up and digistruct 40% faster. Moonshot impacts +50% damage.", "Digistruct spawn", "digistruct"),
                    N(Node.ArmyItemSync, "Item Sync 2.0", "Robots copy your items at 75% of each stack instead of half.", "", "sync"),
                    N(Node.ArmyBandwidth, "Expanded Bandwidth", "Army cap +2.", "", "antenna"),
                }
            },
            new RDBranch
            {
                id = Branch.Gun, name = "GUN LOADER", tag = "GUN", clearance = 1, accent = new Color(1f, 0.82f, 0.15f),
                blurb = "The workhorse. Rifle bursts and grenades.",
                preview = new[] { RobotType.GunLoader },
                nodes = new[]
                {
                    N(Node.GunMagazine, "Extended Magazine", "Rifle bursts 4 → 6 shots.", "Rifle clip size", "magazine"),
                    N(Node.GunGrenadier, "Grenadier", "Grenades +100% damage.", "Loader grenade toss", "grenade"),
                    N(Node.GunMarksman, "Marksman Firmware", "Rifle spread -50%, range 40 → 60 m.", "", "scope"),
                    N(Node.GunAccuracy, "Hyperion Accuracy", "+15% crit chance.", "Hyperion guns tighten as they fire", "crit"),
                    N(Node.GunPromotion, "Field Promotion", "A GUN Loader with 10 kills is rebuilt as a Badass Loader.", "Badass Loader", "chevrons"),
                }
            },
            new RDBranch
            {
                id = Branch.Exp, name = "EXP LOADER", tag = "EXP", clearance = 2, accent = new Color(1f, 0.45f, 0.2f),
                blurb = "Runs at them. Explodes.",
                preview = new[] { RobotType.ExpLoader },
                nodes = new[]
                {
                    N(Node.ExpHairTrigger, "Hair Trigger", "Fuse 0.6 → 0.3 s. Move speed +20%.", "Signal_Suicide prime", "fuse"),
                    N(Node.ExpPayload, "Bigger Payload", "Blast radius 5.1 → 7 m.", "Explosion_LoaderEXP_512", "blast"),
                    N(Node.ExpLeap, "Leap Booster", "Attack leap reaches 50% farther.", "AttackLeap", "leap"),
                    N(Node.ExpNapalm, "Napalm Core", "Blasts leave burning ground behind.", "Incendiary blast", "flame"),
                    N(Node.ExpChain, "Chain Reaction", "A blast sets off EXP Loaders within 8 m. Chained blasts +50% damage.", "", "chain"),
                }
            },
            new RDBranch
            {
                id = Branch.War, name = "WAR LOADER", tag = "WAR", clearance = 3, accent = new Color(0.75f, 0.8f, 0.85f),
                blurb = "Plants its feet and shells the field.",
                preview = new[] { RobotType.WarLoader },
                nodes = new[]
                {
                    N(Node.WarBarrage, "Extended Barrage", "Siege fire 6 → 8 s.", "Siege_Idle loop", "barrage"),
                    N(Node.WarBrace, "Quick Brace", "Siege start and stand-up 40% faster.", "SiegeStart / SiegeEnd", "brace"),
                    N(Node.WarSlugs, "HE Slugs", "Slugs burst in a 2 m blast.", "Part_WARLoader_RailGun", "slug"),
                    N(Node.WarOptics, "Long-Range Optics", "Siege range 60 → 90 m.", "", "optics"),
                    N(Node.WarThunder, "Rolling Thunder", "Twice the slugs during siege.", "", "thunder"),
                }
            },
            new RDBranch
            {
                id = Branch.Bul, name = "BUL LOADER", tag = "BUL", clearance = 4, accent = new Color(0.4f, 0.55f, 1f),
                blurb = "Riot shield, shotgun, and a face enemies can't ignore.",
                preview = new[] { RobotType.BulLoader },
                nodes = new[]
                {
                    N(Node.BulRiot, "Riot Shield", "Shield health 80% → 120% of max health.", "HyperionBot_Shield", "shield"),
                    N(Node.BulBait, "Bait", "Taunt radius 15 → 22 m.", "BUL taunt", "bait"),
                    N(Node.BulBuckshot, "Buckshot", "Shotgun pellets 6 → 8.", "", "pellets"),
                    N(Node.BulRecharge, "Shield Rebuild", "A shot-off shield rebuilds after 8 s.", "", "recharge"),
                    N(Node.BulBulwark, "Bulwark", "The shield throws 50% of the damage it blocks back at the attacker.", "", "bulwark"),
                }
            },
            new RDBranch
            {
                id = Branch.Ion, name = "ION LOADER", tag = "ION", clearance = 5, accent = new Color(0.35f, 0.9f, 1f),
                blurb = "System link: a bubble that stops fire and zaps what's inside.",
                preview = new[] { RobotType.IonLoader },
                nodes = new[]
                {
                    N(Node.IonWide, "Wide Field", "Bubble radius 5.5 → 7 m.", "Smesh_Sphere_PerPoly bubble", "bubble"),
                    N(Node.IonCapacitors, "Capacitors", "Bubble soaks 60% → 90% of the ION's health.", "Shield soak", "capacitor"),
                    N(Node.IonArc, "Arc Chain", "Each zap jumps to 2 more enemies.", "Tesla zaps from the pack", "arc"),
                    N(Node.IonQuickLink, "Quick Link", "ION Loader cooldowns -30%.", "SystemLinkStart", "link"),
                    N(Node.IonLinked, "Linked Network", "Allies inside a bubble heal 2% of max health a second.", "", "network"),
                }
            },
            new RDBranch
            {
                id = Branch.Heavy, name = "HEAVY LOADERS", tag = "HVY", clearance = 4, accent = new Color(0.95f, 0.3f, 0.2f),
                blurb = "Authorizations for Hyperion's biggest hardware.",
                preview = new[] { RobotType.SuperBadassLoader },
                nodes = new[]
                {
                    N(Node.HeavyBadass, "Badass Authorization", "The Badass Loader joins Call Loader (45 s cooldown), lands beside each Constructor, and joins a Badass Constructor's builds.", "", "keycard"),
                    N(Node.HeavyPlating, "Heavy Plating", "Badass and Super Badass Loaders +25% health.", "", "plating"),
                    N(Node.HeavySuperBadass, "Super Badass Authorization", "The Super Badass Loader joins Call Loader (75 s) and lands beside each Constructor in place of the Badass. Needs Clearance 5.", "", "keycard2", 5),
                    N(Node.HeavyBackPod, "Back Pod Mk II", "Back pod volleys 3 → 5.", "LoaderBackPod", "rocket"),
                    N(Node.HeavySaturn, "Project Saturn", "Call Saturn once per stage.", "GD_LoaderUltimateBadass", "planet"),
                }
            },
            new RDBranch
            {
                id = Branch.Surveyor, name = "SURVEYOR", tag = "SRV", clearance = 1, accent = new Color(0.5f, 1f, 0.6f),
                blurb = "Flying repair drones.",
                preview = new[] { RobotType.Surveyor },
                nodes = new[]
                {
                    N(Node.SurveyorRepair, "Repair Protocols", "Repair beam +50%.", "AIDef_ProbeRepair", "wrench"),
                    N(Node.SurveyorShields, "Shield Surveyors", "Surveyors get shields worth 50% of their health.", "GD_ProbeShield", "shield"),
                    N(Node.SurveyorSwarm, "Swarm Logic", "Surveyor Swarm calls 2 more.", "", "swarm"),
                    N(Node.SurveyorDive, "Dive Bomber", "Dive bombs +50% damage, radius 4 → 6 m.", "Action_SwoopAttack", "dive"),
                    N(Node.SurveyorOverseer, "Overseer", "Repair beam reaches 50% farther and repairs twice as often.", "", "eye"),
                }
            },
            new RDBranch
            {
                id = Branch.Constructor, name = "CONSTRUCTOR", tag = "CON", clearance = 1, accent = new Color(1f, 0.65f, 0.15f),
                blurb = "Builds Loaders, turrets and nukes in the field.",
                preview = new[] { RobotType.Constructor },
                nodes = new[]
                {
                    N(Node.ConstructorTurret, "Turret Mk II", "Constructor Turrets +50% health and damage.", "GD_ConstructorTurret", "turret"),
                    N(Node.ConstructorRapid, "Rapid Build", "Builds 30% faster.", "", "gear"),
                    N(Node.ConstructorFieldRepair, "Field Repairs", "Robots within 10 m of it heal 2% of max health a second.", "", "repair"),
                    N(Node.ConstructorNukes, "Nuke Authorization", "Constructor cooldowns -40%.", "Projectile_Constructor_Nuke", "nuke"),
                    N(Node.ConstructorBadass, "Badass Constructor", "Constructor Drop sends a Badass Constructor: twice the size, builds 3 at a time, keeps up to 12 Loaders and 4 Surveyors, with turrets under its arms.", "GD_ConstructorBadass", "factory"),
                }
            },
        };

        private static RDNode N(Node id, string name, string effect, string basis, string icon, int clearance = 0) =>
            new RDNode { id = id, name = name, effect = effect, basis = basis, icon = icon, clearance = clearance };

        public static RDBranch Get(Branch b) => Branches[(int)b];
        public static RDNode Get(Node n) => Branches[(int)n >> 3].nodes[(int)n & 7];
    }
}
