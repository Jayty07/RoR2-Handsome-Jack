using System.Collections.Generic;
using UnityEngine;

namespace HandsomeJack.Runtime
{
    /// <summary>A sound (or footstep) cue at a time inside a clip, taken from Borderlands 2's AnimNotify data.</summary>
    public struct HJCue
    {
        public float time;
        public string ev;
    }

    /// <summary>
    /// One animation, resampled to a fixed rate and already in Unity's coordinate system.
    /// Tracks are per bone name; a bone with no track stays at its rest pose for this clip.
    /// </summary>
    public class HJClip
    {
        public string name;
        public float length;
        public float fps = 30f;
        public int frames;
        public bool loop;
        public bool additive;
        public bool upperMask;   // Jack's Gesture / Aim clips
        public string layer = "Body";
        public string[] bones;
        public Quaternion[][] rot;   // [track][frame] or null
        public Vector3[][] pos;      // [track][frame] or null
        public readonly List<HJCue> cues = new List<HJCue>();

        /// <summary>Frame pair and blend factor for a time in seconds.</summary>
        public void Frame(float t, out int a, out int b, out float w)
        {
            if (frames <= 1) { a = b = 0; w = 0f; return; }
            if (loop && length > 0f) { t %= length; if (t < 0f) t += length; }
            float f = Mathf.Clamp(t * fps, 0f, loop ? frames : frames - 1);
            a = Mathf.FloorToInt(f);
            w = f - a;
            if (a >= frames) a = loop ? 0 : frames - 1;
            b = a + 1;
            if (b >= frames) b = loop ? 0 : frames - 1;
        }
    }
}
