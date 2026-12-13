using R2API;

namespace HandsomeJack.Modules
{
    internal static class Tokens
    {
        public static void Init()
        {
            Add("HANDSOMEJACK_SKIN_DEFAULT", "Hyperion CEO");
            const string P = "HANDSOMEJACK_";

            // Survivor
            Add(P + "BODY_NAME", "Handsome Jack");
            Add(P + "BODY_SUBTITLE", "CEO of Hyperion");
            Add(P + "DESCRIPTION",
                "Hyperion's CEO doesn't do the dirty work. He sends a robot. Then twelve more.<color=#CCD3E0>\n\n" +
                "< ! > Stay behind the robot line and mark the biggest threat with Executive Order.\n\n" +
                "< ! > Every stage cleared raises your Hyperion Clearance: more robots, new robot types, harder hits.\n\n" +
                "< ! > Digi-Jack pulls aggro off you while you reposition.\n\n" +
                "< ! > Save Constructor Drop for the teleporter. From Clearance 4 it brings a Badass Loader.</color>\n");
            Add(P + "OUTRO_FLAVOR", "..and so he left, with a hostile takeover of the planet pending.");
            Add(P + "OUTRO_FAILURE", "..and so he vanished, and the board approved a new CEO by noon.");
            Add(P + "DIGIJACK_NAME", "Digi-Jack");

            // Keywords
            Add(P + "KEYWORD_MARK", "<style=cKeywordName>Marked for Termination</style><style=cSub>Your robots switch to the most recently marked enemy within 60 m. Lasts 4 s.</style>");
            Add(P + "KEYWORD_MOONSHOT", "<style=cKeywordName>Moonbase Shot</style><style=cSub>Fired down from Helios. Lands after 0.6 s for <style=cIsDamage>300% damage</style> in 6 m.</style>");

            // Passive
            Add(P + "PASSIVE_NAME", "Hyperion Clearance");
            Add(P + "PASSIVE_DESCRIPTION",
                "Each stage cleared raises your <style=cIsUtility>Clearance</style> (max 5, then loop bonuses): more robots, new robot types, " +
                "and <style=cIsDamage>stronger robots</style>. Each stage starts with free GUN Loaders up to half your cap. " +
                "Robots within 30 m gain <style=cIsDamage>+15% attack speed</style> and inherit all your items.");

            // Skills
            Add(P + "PRIMARY_EXECUTIVEORDER_NAME", "Executive Order");
            Add(P + "PRIMARY_EXECUTIVEORDER_DESCRIPTION", "Fire a 3-round burst for <style=cIsDamage>3x120% damage</style>. Hits apply <style=cIsUtility>Marked for Termination</style>.");
            Add(P + "PRIMARY_LASERSIDEARM_NAME", "Hyperion Laser Sidearm");
            Add(P + "PRIMARY_LASERSIDEARM_DESCRIPTION", "Fire a continuous beam for <style=cIsDamage>400% damage per second</style>. Holding it on an enemy for 0.75 s applies <style=cIsUtility>Marked for Termination</style>.");
            Add(P + "SECONDARY_CALLLOADER_NAME", "Call Loader");
            Add(P + "SECONDARY_CALLLOADER_DESCRIPTION", "<style=cIsUtility>Moonbase Shot</style> the loader you picked onto the aim point. <style=cIsUtility>Hold</style> to open the loader wheel and pick another. Each loader has its <style=cIsUtility>own cooldown</style>; more unlock with Clearance and <style=cIsUtility>R&D</style>. At the robot cap, your <style=cIsUtility>oldest loader is recycled</style> to make room.");
            Add(P + "SECONDARY_SURVEYORSWARM_NAME", "Surveyor Swarm");
            Add(P + "SECONDARY_SURVEYORSWARM_DESCRIPTION", "Digistruct <style=cIsUtility>3 Surveyors</style> for 15 s. They repair robots for <style=cIsHealing>4% max health per second</style>, rebuild lost limbs and drop shock bombs.");
            Add(P + "UTILITY_DIGIJACK_NAME", "Digi-Jack");
            Add(P + "UTILITY_DIGIJACK_DESCRIPTION", "Turn <style=cIsUtility>invisible</style> for 3 s and leave a decoy that <style=cIsUtility>taunts</style> enemies within 25 m.");
            Add(P + "UTILITY_FASTTRAVEL_NAME", "Fast Travel");
            Add(P + "UTILITY_FASTTRAVEL_DESCRIPTION", "Swap places with the robot nearest your crosshair, up to 80 m away. It gains a <style=cIsUtility>shield</style> worth 20% of its max health for 1 s. Holds 3 charges.");
            Add(P + "SPECIAL_CONSTRUCTORDROP_NAME", "Constructor Drop");
            Add(P + "SPECIAL_CONSTRUCTORDROP_DESCRIPTION", "<style=cIsUtility>Moonbase Shot</style> a Constructor. It stays until destroyed, keeping up to 6 GUN or EXP Loaders and 2 Surveyors standing. Calling another replaces it, and its robots stay. From Clearance 4 it's a <style=cIsDamage>Badass Constructor</style> that builds 3 at a time, keeping up to 12 Loaders and 4 Surveyors, with a <style=cIsDamage>Badass Loader</style> beside it.");
            Add(P + "SPECIAL_SELFDESTRUCT_NAME", "Self-Destruct Protocol");
            Add(P + "SPECIAL_SELFDESTRUCT_DESCRIPTION", "Every robot dashes at the marked target and explodes for <style=cIsDamage>500% of its damage</style>. Each robot spent refunds a Call Loader charge.");

            // Robots
            Add(P + "ROBOT_GUNLOADER_NAME", "GUN Loader");
            Add(P + "ROBOT_EXPLOADER_NAME", "EXP Loader");
            Add(P + "ROBOT_WARLOADER_NAME", "WAR Loader");
            Add(P + "ROBOT_BULLOADER_NAME", "BUL Loader");
            Add(P + "ROBOT_IONLOADER_NAME", "ION Loader");
            Add(P + "ROBOT_SURVEYOR_NAME", "Surveyor");
            Add(P + "ROBOT_BADASSLOADER_NAME", "Badass Loader");
            Add(P + "ROBOT_SUPERBADASSLOADER_NAME", "Super Badass Loader");
            Add(P + "ROBOT_CONSTRUCTOR_NAME", "Constructor");
            Add(P + "ROBOT_BADASSCONSTRUCTOR_NAME", "Badass Constructor");
            Add(P + "ROBOT_SATURN_NAME", "Saturn");
            Add(P + "ROBOT_TURRET_NAME", "Turret");                      // Pawn_Balance_BigLoaderTurret DisplayName
            Add(P + "ROBOT_CONSTRUCTORTURRET_NAME", "Constructor Turret");   // Pawn_Balance_ConstructorTurret DisplayName
        }

        private static void Add(string token, string text) => LanguageAPI.Add(token, text);
    }
}
