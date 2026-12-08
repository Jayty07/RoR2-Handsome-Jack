using System.Collections.Generic;
using RoR2;
using UnityEngine;

namespace HandsomeJack.Components
{
    /// <summary>
    /// Keeps a robot model's feet on the floor. The model's origin is its feet (checked against the Borderlands 2 meshes:
    /// within 1 cm in idle and walk), and the bottom of the body's collision capsule is where the motor holds the ground,
    /// so every frame the model origin is put at the capsule bottom. Done at runtime because the game re-places the model
    /// base each frame, which threw away the offset set on the prefab and left loaders floating.
    /// </summary>
    [DefaultExecutionOrder(20000)]
    public class HJGroundModel : MonoBehaviour
    {
        public CharacterBody body;
        private CapsuleCollider capsule;
        private static readonly HashSet<string> logged = new HashSet<string>();

        private void LateUpdate()
        {
            if (!body || !body.healthComponent || !body.healthComponent.alive) return;
            if (!capsule) capsule = body.GetComponent<CapsuleCollider>();
            if (!capsule) return;
            var feet = body.transform.TransformPoint(capsule.center + Vector3.down * (capsule.height * 0.5f));
            var p = transform.position;
            float delta = feet.y - p.y;
            if (Mathf.Abs(delta) < 0.0005f) return;
            if (logged.Add(name)) HandsomeJackPlugin.Log.LogInfo($"{name}: model grounded ({delta:+0.000;-0.000} m from where the game placed it).");
            transform.position = new Vector3(p.x, feet.y, p.z);
        }
    }
}
