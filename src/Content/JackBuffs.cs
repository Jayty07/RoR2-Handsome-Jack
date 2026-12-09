using R2API;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Content
{
    internal static class JackBuffs
    {
        /// <summary>Marked for Termination: robots switch to this enemy.</summary>
        public static BuffDef Mark;
        /// <summary>Chain of Command: +15% attack speed near Jack.</summary>
        public static BuffDef ChainOfCommand;
        public static BuffDef LegLost;
        public static BuffDef ArmLost;
        public static BuffDef FastTravelShield;
        /// <summary>Hidden. Marks Constructor builds so clients can leave them out of the cap count.</summary>
        public static BuffDef ConstructorBuild;
        /// <summary>Hidden. A BUL Loader whose riot shield has been shot off.</summary>
        public static BuffDef BulShieldBroken;

        public static DamageAPI.ModdedDamageType MarkDamage;

        public static void Init()
        {
            Mark = Make("HJMarkedForTermination", new Color(1f, 0.8f, 0.1f), debuff: true);
            ChainOfCommand = Make("HJChainOfCommand", new Color(1f, 0.85f, 0.3f));
            LegLost = Make("HJLegLost", new Color(0.6f, 0.6f, 0.6f), debuff: true);
            ArmLost = Make("HJArmLost", new Color(0.5f, 0.5f, 0.5f), debuff: true);
            FastTravelShield = Make("HJFastTravelShield", new Color(0.4f, 0.8f, 1f));
            ConstructorBuild = Make("HJConstructorBuild", Color.white, hidden: true);
            BulShieldBroken = Make("HJBulShieldBroken", Color.white, hidden: true);

            MarkDamage = DamageAPI.ReserveDamageType();

            // Vanilla icons as placeholders until skill and buff icons are drawn.
            RoR2Application.onLoad += () =>
            {
                Mark.iconSprite = RoR2Content.Buffs.DeathMark ? RoR2Content.Buffs.DeathMark.iconSprite : null;
                ChainOfCommand.iconSprite = RoR2Content.Buffs.Warbanner ? RoR2Content.Buffs.Warbanner.iconSprite : null;
                LegLost.iconSprite = RoR2Content.Buffs.Cripple ? RoR2Content.Buffs.Cripple.iconSprite : null;
                ArmLost.iconSprite = RoR2Content.Buffs.Pulverized ? RoR2Content.Buffs.Pulverized.iconSprite : null;
                FastTravelShield.iconSprite = RoR2Content.Buffs.EngiShield ? RoR2Content.Buffs.EngiShield.iconSprite : null;
            };
        }

        private static BuffDef Make(string name, Color color, bool debuff = false, bool hidden = false)
        {
            var buff = ScriptableObject.CreateInstance<BuffDef>();
            buff.name = name;
            buff.buffColor = color;
            buff.canStack = false;
            buff.isDebuff = debuff;
            buff.isHidden = hidden;
            ContentAddition.AddBuffDef(buff);
            return buff;
        }
    }
}
