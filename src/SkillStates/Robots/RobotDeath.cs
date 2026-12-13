using EntityStates;
using RoR2;

namespace HandsomeJack.SkillStates.Robots
{
    /// <summary>
    /// How a Loader dies. Loaders are built on the Stone Golem's body, and the Golem's own death state gets rid of its
    /// model (vanilla Golems leave no corpse), which took the Loader's model away before its ragdoll could start. This
    /// is the game's plain character death (hurtboxes off, the body removed after a moment) with the model kept from the
    /// first frame and registered as a corpse, so the game's corpse limit and disposal settings clear it later.
    /// The fall itself is HJRagdoll's: the animation player starts it when it sees the robot die. (The models have no
    /// Animator, so the base state's death animation call does nothing.)
    /// </summary>
    public class RobotDeath : GenericCharacterDeath
    {
        public override void OnEnter()
        {
            if (modelLocator) modelLocator.preserveModel = true;   // before the base state looks at it
            var model = modelLocator ? modelLocator.modelTransform : null;
            if (model && !model.GetComponent<Corpse>()) model.gameObject.AddComponent<Corpse>();
            base.OnEnter();
        }
    }
}
