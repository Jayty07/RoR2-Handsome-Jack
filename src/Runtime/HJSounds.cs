using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HandsomeJack.Modules;
using UnityEngine;
using UnityEngine.Networking;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Borderlands 2 sounds played through Unity's audio, loaded from the plugin's "sounds" folder at startup.
    /// sounds/events.json maps a Borderlands 2 sound event name to its clips; like Wwise, each play picks one at random.
    /// </summary>
    public static class HJSounds
    {
        public const string Folder = "sounds";
        private static readonly Dictionary<string, List<AudioClip>> events = new Dictionary<string, List<AudioClip>>(StringComparer.OrdinalIgnoreCase);
        // The same event at the same spot within a frame or two plays once. Keyed on the event and the spot rounded to
        // 25 cm (no strings built per sound), and pruned, so it doesn't grow over a run.
        private static readonly Dictionary<(string ev, Vector3Int cell), float> lastPlayed = new Dictionary<(string, Vector3Int), float>();
        private static readonly List<(string, Vector3Int)> stale = new List<(string, Vector3Int)>();
        private static float nextPrune;
        private static GameObject listenerHost;
        public static bool Loaded { get; private set; }
        public static int ClipCount { get; private set; }

        public static bool Has(string ev) => ev != null && events.TryGetValue(ev, out var l) && l.Count > 0;

        public static IEnumerator LoadAll(string pluginDllPath)
        {
            PluginFiles.Init(pluginDllPath);
            var index = PluginFiles.Find("events.json");
            if (index == null)
            {
                HandsomeJackPlugin.Log.LogInfo("No events.json in the plugin folder. Using the game's stand-in sounds.");
                yield break;
            }
            var table = MiniJson.Parse(File.ReadAllText(index)) as Dictionary<string, object>;
            if (table == null) yield break;
            var clipCache = new Dictionary<string, AudioClip>();
            int missing = 0;
            foreach (var kv in table)
            {
                if (!(kv.Value is List<object> files)) continue;
                var list = new List<AudioClip>();
                foreach (var f in files)
                {
                    var rel = f as string;
                    if (rel == null) continue;
                    if (!clipCache.TryGetValue(rel, out var clip))
                    {
                        var path = PluginFiles.Find(rel);
                        if (path == null) { missing++; continue; }
                        using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS))
                        {
                            ((DownloadHandlerAudioClip)req.downloadHandler).compressed = true;
                            yield return req.SendWebRequest();
                            if (req.result != UnityWebRequest.Result.Success) { HandsomeJackPlugin.Log.LogWarning($"Sound '{rel}': {req.error}"); continue; }
                            clip = DownloadHandlerAudioClip.GetContent(req);
                            clip.name = Path.GetFileNameWithoutExtension(rel);
                        }
                        clipCache[rel] = clip;
                        ClipCount++;
                    }
                    list.Add(clip);
                }
                if (list.Count > 0) events[kv.Key] = list;
            }
            Loaded = true;
            if (AudioSettings.outputSampleRate <= 0)
                HandsomeJackPlugin.Log.LogWarning("Unity audio is switched off in this game install, so the Borderlands 2 sounds can't play yet. " +
                    "HandsomeJackAudioPatcher turns it on at launch; if this is the first launch with it, restart the game once.");
            HandsomeJackPlugin.Log.LogInfo($"Loaded {ClipCount} Borderlands 2 sound clips for {events.Count} events" + (missing > 0 ? $" ({missing} files missing)." : "."));
        }

        private static float Volume()
        {
            float v = JackConfig.SoundVolume != null ? JackConfig.SoundVolume.Value : 0.8f;
            try
            {
                var master = RoR2.Console.instance ? RoR2.Console.instance.FindConVar("volume_master") : null;
                var sfx = RoR2.Console.instance ? RoR2.Console.instance.FindConVar("volume_sfx") : null;
                if (master != null && float.TryParse(master.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var m)) v *= m / 100f;
                if (sfx != null && float.TryParse(sfx.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s)) v *= s / 100f;
            }
            catch { }
            return v;
        }

        /// <summary>Risk of Rain 2 listens through Wwise; Unity audio needs its own listener on the camera.</summary>
        public static void EnsureListener()
        {
            if (listenerHost && listenerHost.activeInHierarchy) return;
            var existing = UnityEngine.Object.FindObjectOfType<AudioListener>();
            if (existing && existing.enabled) { listenerHost = existing.gameObject; return; }
            var cam = Camera.main;
            if (!cam && RoR2.CameraRigController.readOnlyInstancesList.Count > 0) cam = RoR2.CameraRigController.readOnlyInstancesList[0].sceneCam;
            if (!cam) return;
            listenerHost = cam.gameObject;
            if (!listenerHost.GetComponent<AudioListener>()) listenerHost.AddComponent<AudioListener>();
        }

        // ---- voice budget: with a big army the same footstep or gunshot can fire dozens of times at once ----
        private const int MaxPerEvent = 5, MaxVoices = 40;
        private const float CullDistance = 95f;   // just past the sources' 90 m roll-off: nothing out there is audible
        private static readonly List<KeyValuePair<string, float>> playing = new List<KeyValuePair<string, float>>();

        /// <summary>Whether a one-shot of <paramref name="ev"/> at <paramref name="at"/> is worth playing right now.</summary>
        private static bool Budget(string ev, Vector3 at, float length)
        {
            if (listenerHost && (listenerHost.transform.position - at).sqrMagnitude > CullDistance * CullDistance) return false;
            float now = Time.unscaledTime;
            int same = 0;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                if (playing[i].Value <= now) { playing.RemoveAt(i); continue; }
                if (playing[i].Key == ev) same++;
            }
            if (same >= MaxPerEvent || playing.Count >= MaxVoices) return false;
            playing.Add(new KeyValuePair<string, float>(ev, now + length));
            return true;
        }

        private static AudioClip Pick(string ev)
        {
            if (ev == null || !events.TryGetValue(ev, out var list) || list.Count == 0) return null;
            return list[UnityEngine.Random.Range(0, list.Count)];
        }

        private static AudioSource MakeSource(AudioClip clip, float volume, bool loop)
        {
            var go = new GameObject("HJSound_" + clip.name);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume * Volume());
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 6f;
            src.maxDistance = 90f;
            src.dopplerLevel = 0f;
            src.loop = loop;
            src.playOnAwake = false;
            return src;
        }

        private static bool Throttled(string ev, Vector3 at, float gap)
        {
            float now = Time.unscaledTime;
            var key = (ev, new Vector3Int(Mathf.RoundToInt(at.x * 4f), Mathf.RoundToInt(at.y * 4f), Mathf.RoundToInt(at.z * 4f)));
            if (now >= nextPrune)
            {
                nextPrune = now + 5f;
                stale.Clear();
                foreach (var kv in lastPlayed) if (now - kv.Value > 1f) stale.Add(kv.Key);
                foreach (var k in stale) lastPlayed.Remove(k);
            }
            if (lastPlayed.TryGetValue(key, out var t) && now - t < gap) return true;
            lastPlayed[key] = now;
            return false;
        }

        // ---- one-shot pool: reuse AudioSources instead of making and destroying a GameObject per gunshot/footstep ----
        private class Voice { public AudioSource src; public float freeAt; }
        private static readonly List<Voice> voices = new List<Voice>();
        private static Transform poolRoot;

        private static AudioSource Acquire(AudioClip clip, float volume, float pitch, Transform follow)
        {
            float now = Time.unscaledTime;
            Voice v = null;
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                var x = voices[i];
                if (!x.src) { voices.RemoveAt(i); continue; }   // it was following something that got destroyed
                if (v == null && x.freeAt <= now && !x.src.isPlaying) v = x;
            }
            if (!poolRoot)
            {
                poolRoot = new GameObject("HJSoundPool").transform;
                UnityEngine.Object.DontDestroyOnLoad(poolRoot.gameObject);
            }
            if (v == null)
            {
                v = new Voice { src = MakeSource(clip, volume, false) };
                voices.Add(v);
            }
            var src = v.src;
            var parent = follow ? follow : poolRoot;
            if (src.transform.parent != parent) src.transform.SetParent(parent, false);
            src.transform.localPosition = Vector3.zero;
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume * Volume());
            src.pitch = pitch;
            src.loop = false;
            v.freeAt = now + clip.length / Mathf.Max(0.05f, pitch) + 0.1f;
            return src;
        }

        /// <summary>The loaders' voice lines (Mon_Loader_Vox_*) are spoken 1.25x faster, except Saturn's.</summary>
        public const float LoaderVoiceSpeed = 1.25f;

        public static bool IsLoaderVoice(string ev) => ev != null && ev.StartsWith("Mon_Loader_Vox", System.StringComparison.Ordinal);

        private static float VoicePitch(string ev, Transform on)
        {
            if (!IsLoaderVoice(ev)) return 1f;
            var r = on ? on.GetComponentInParent<HandsomeJack.Components.HJRobot>() : null;
            return r && r.type == HandsomeJack.Content.RobotType.Saturn ? 1f : LoaderVoiceSpeed;
        }

        /// <summary>Play an event at a point. Returns false if the event isn't loaded (callers can fall back).
        /// <paramref name="pitch"/> 0 means the default for the event (loader voices 1.25x).</summary>
        public static bool Play(string ev, Vector3 position, float volume = 1f, float pitch = 0f)
        {
            var clip = Pick(ev);
            if (!clip) return false;
            if (Throttled(ev, position, 0.02f)) return true;
            EnsureListener();
            if (!Budget(ev, position, clip.length)) return true;   // handled: too far or too many already
            var src = Acquire(clip, volume, pitch > 0f ? pitch : VoicePitch(ev, null), null);
            src.transform.position = position;
            src.Play();
            return true;
        }

        /// <summary>Play an event that follows a transform (a robot's voice or weapon).</summary>
        public static bool Play(string ev, Transform follow, float volume = 1f)
        {
            if (!follow) return false;
            var clip = Pick(ev);
            if (!clip) return false;
            EnsureListener();
            if (!Budget(ev, follow.position, clip.length)) return true;
            var src = Acquire(clip, volume, VoicePitch(ev, follow), follow);
            src.Play();
            return true;
        }

        /// <summary>Play an event on the body, or a vanilla Wwise sound if the event isn't loaded.</summary>
        public static void PlayOr(string ev, GameObject on, string vanilla, float volume = 1f)
        {
            if (on && Play(ev, on.transform, volume)) return;
            if (vanilla != null && on) RoR2.Util.PlaySound(vanilla, on);
        }

        public static AudioSource Loop(string ev, Transform follow, float volume = 1f)
        {
            if (!follow) return null;
            var clip = Pick(ev);
            if (!clip) return null;
            EnsureListener();
            var src = MakeSource(clip, volume, true);
            src.transform.SetParent(follow, false);
            src.Play();
            return src;
        }

        public static void Stop(ref AudioSource src)
        {
            if (src) UnityEngine.Object.Destroy(src.gameObject);
            src = null;
        }
    }
}
