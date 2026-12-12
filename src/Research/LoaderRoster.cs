using System.Collections.Generic;
using HandsomeJack.Content;
using HandsomeJack.Modules;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Research
{
    /// <summary>What Call Loader can send. Surprise Me is the old random pick from the Clearance pool.</summary>
    public enum RosterEntry : byte { Surprise, Gun, Exp, War, Bul, Ion, Badass, SuperBadass, Saturn }

    /// <summary>
    /// The Call Loader roster: which loaders Jack may call right now, each one's own cooldown, and the one picked.
    /// Unlocks come from Clearance (the five Loaders) and R&amp;D (the heavies). Cooldowns are kept where Jack is
    /// controlled; the server keeps its own copy and refuses a call that comes far too early.
    /// </summary>
    internal static class LoaderRoster
    {
        public static readonly RosterEntry[] All =
        {
            RosterEntry.Surprise, RosterEntry.Gun, RosterEntry.Exp, RosterEntry.War, RosterEntry.Bul,
            RosterEntry.Ion, RosterEntry.Badass, RosterEntry.SuperBadass, RosterEntry.Saturn
        };

        public static RobotType Type(RosterEntry e)
        {
            switch (e)
            {
                case RosterEntry.Exp: return RobotType.ExpLoader;
                case RosterEntry.War: return RobotType.WarLoader;
                case RosterEntry.Bul: return RobotType.BulLoader;
                case RosterEntry.Ion: return RobotType.IonLoader;
                case RosterEntry.Badass: return RobotType.BadassLoader;
                case RosterEntry.SuperBadass: return RobotType.SuperBadassLoader;
                case RosterEntry.Saturn: return RobotType.Saturn;
                default: return RobotType.GunLoader;
            }
        }

        public static string Name(RosterEntry e)
        {
            switch (e)
            {
                case RosterEntry.Surprise: return "SURPRISE ME";
                case RosterEntry.Gun: return "GUN LOADER";
                case RosterEntry.Exp: return "EXP LOADER";
                case RosterEntry.War: return "WAR LOADER";
                case RosterEntry.Bul: return "BUL LOADER";
                case RosterEntry.Ion: return "ION LOADER";
                case RosterEntry.Badass: return "BADASS LOADER";
                case RosterEntry.SuperBadass: return "SUPER BADASS";
                default: return "SATURN";
            }
        }

        public static string Short(RosterEntry e)
        {
            switch (e)
            {
                case RosterEntry.Surprise: return "?";
                case RosterEntry.Gun: return "GUN";
                case RosterEntry.Exp: return "EXP";
                case RosterEntry.War: return "WAR";
                case RosterEntry.Bul: return "BUL";
                case RosterEntry.Ion: return "ION";
                case RosterEntry.Badass: return "BDS";
                case RosterEntry.SuperBadass: return "SBD";
                default: return "SAT";
            }
        }

        /// <summary>Base cooldown in seconds. Saturn has none: he comes once a stage.</summary>
        public static float BaseCooldown(RosterEntry e)
        {
            switch (e)
            {
                case RosterEntry.Surprise: return 6f;
                case RosterEntry.Gun: return 8f;
                case RosterEntry.Exp: return 10f;
                case RosterEntry.War: return 18f;
                case RosterEntry.Bul: return 16f;
                case RosterEntry.Ion: return 20f;
                case RosterEntry.Badass: return 45f;
                case RosterEntry.SuperBadass: return 75f;
                default: return 0f;
            }
        }

        /// <summary>The cooldown after Jack's cooldown items (the same scaling his secondary skill gets).</summary>
        public static float Cooldown(CharacterBody jack, RosterEntry e)
        {
            float cd = BaseCooldown(e);
            var slot = jack && jack.skillLocator ? jack.skillLocator.secondary : null;
            if (slot) cd = cd * slot.cooldownScale - slot.flatCooldownReduction;
            return Mathf.Max(0.5f, cd);
        }

        public static bool Unlocked(CharacterMaster jack, RosterEntry e)
        {
            int clearance = Tuning.Clearance(Tuning.StageNumber);
            switch (e)
            {
                case RosterEntry.Surprise: return true;
                case RosterEntry.Badass: return HJResearch.Has(jack, Node.HeavyBadass);
                case RosterEntry.SuperBadass: return HJResearch.Has(jack, Node.HeavySuperBadass);
                case RosterEntry.Saturn: return HJResearch.Has(jack, Node.HeavySaturn);
                default:
                    var def = RobotCatalog.Get(Type(e));
                    return clearance >= (def != null ? def.unlockClearance : 1);
            }
        }

        /// <summary>Why an entry is locked, for the wheel and the R&amp;D strip.</summary>
        public static string LockReason(RosterEntry e)
        {
            switch (e)
            {
                case RosterEntry.Badass: return "R&D: Badass Authorization";
                case RosterEntry.SuperBadass: return "R&D: Super Badass Authorization";
                case RosterEntry.Saturn: return "R&D: Project Saturn";
                default:
                    var def = RobotCatalog.Get(Type(e));
                    return "Clearance " + (def != null ? def.unlockClearance : 1);
            }
        }

        // ---------- local (the machine that controls Jack) ----------

        public static RosterEntry Selected = RosterEntry.Surprise;
        private static readonly Dictionary<RosterEntry, float> readyAt = new Dictionary<RosterEntry, float>();
        private static int saturnStage = -1;

        public static float Remaining(RosterEntry e)
        {
            if (e == RosterEntry.Saturn) return saturnStage == Tuning.StageNumber ? float.PositiveInfinity : 0f;
            return readyAt.TryGetValue(e, out var t) ? Mathf.Max(0f, t - Time.time) : 0f;
        }

        public static float Fraction(CharacterBody jack, RosterEntry e)
        {
            if (e == RosterEntry.Saturn) return saturnStage == Tuning.StageNumber ? 1f : 0f;
            float r = Remaining(e);
            return r <= 0f ? 0f : Mathf.Clamp01(r / Cooldown(jack, e));
        }

        public static bool Ready(RosterEntry e) => Remaining(e) <= 0f;

        public static void Used(CharacterBody jack, RosterEntry e)
        {
            if (e == RosterEntry.Saturn) saturnStage = Tuning.StageNumber;
            else readyAt[e] = Time.time + Cooldown(jack, e);
        }

        public static void ResetLocal()
        {
            readyAt.Clear();
            saturnStage = -1;
            Selected = RosterEntry.Surprise;
        }

        /// <summary>Makes sure the picked entry is still callable (Clearance can drop with the debug tools).</summary>
        public static void Validate(CharacterMaster jack)
        {
            if (!Unlocked(jack, Selected)) Selected = RosterEntry.Surprise;
        }

        // ---------- server ----------

        private class ServerTimes { public readonly Dictionary<RosterEntry, float> last = new Dictionary<RosterEntry, float>(); public int saturnStage = -1; }
        private static readonly Dictionary<CharacterMaster, ServerTimes> server = new Dictionary<CharacterMaster, ServerTimes>();

        /// <summary>Server: is this call allowed? Records it if so. Allows some slack for lag.</summary>
        public static bool ServerAllow(CharacterBody jack, RosterEntry e)
        {
            var master = jack ? jack.master : null;
            if (!master || !Unlocked(master, e)) return false;
            if (!server.TryGetValue(master, out var times)) server[master] = times = new ServerTimes();
            if (e == RosterEntry.Saturn)
            {
                if (times.saturnStage == Tuning.StageNumber) return false;
                times.saturnStage = Tuning.StageNumber;
                return true;
            }
            if (times.last.TryGetValue(e, out var last) && Time.time - last < Cooldown(jack, e) * 0.8f) return false;
            times.last[e] = Time.time;
            return true;
        }

        public static void ResetServer() => server.Clear();
    }
}
