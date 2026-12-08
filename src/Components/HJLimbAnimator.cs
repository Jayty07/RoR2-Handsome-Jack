using System.Linq;
using HandsomeJack.Content;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Mirrors the Leg Lost buff into the robot animator's "legLost" bool, so a loader that lost a leg switches to
    /// Borderlands 2's injured idle and crawl. Runs on every client (buffs are networked). Does nothing on placeholders.
    /// </summary>
    public class HJLimbAnimator : MonoBehaviour
    {
        private static readonly int LegLost = Animator.StringToHash("legLost");
        private CharacterBody body;
        private Animator animator;
        private bool hasParam;
        private float timer;

        private void Start()
        {
            body = GetComponent<CharacterBody>();
            var locator = GetComponent<ModelLocator>();
            animator = locator && locator.modelTransform ? locator.modelTransform.GetComponent<Animator>() : null;
            hasParam = animator && animator.parameters.Any(p => p.nameHash == LegLost);
            if (!hasParam) enabled = false;
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.2f;
            if (body && animator) animator.SetBool(LegLost, body.HasBuff(JackBuffs.LegLost));
        }
    }
}
