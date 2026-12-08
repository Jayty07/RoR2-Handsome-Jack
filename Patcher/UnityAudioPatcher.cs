using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace HandsomeJack.Patcher
{
    /// <summary>
    /// BepInEx preloader patcher. Risk of Rain 2 ships with Unity's own audio engine switched off (AudioManager
    /// m_DisableAudio = 1 in globalgamemanagers) because the game plays everything through Wwise. Handsome Jack's
    /// Borderlands 2 sounds play through Unity audio, so this flips that one flag back to 0. It keeps a backup of the
    /// original file (globalgamemanagers.hjbackup) and re-applies itself if a game update or a Steam file check
    /// restores the flag. Wwise and the game's own sound are untouched.
    /// </summary>
    public static class UnityAudioPatcher
    {
        public static IEnumerable<string> TargetDLLs { get { yield break; } }
        public static void Patch(AssemblyDefinition assembly) { }

        private static readonly ManualLogSource Log = Logger.CreateLogSource("HandsomeJackAudio");

        public static void Initialize()
        {
            try
            {
                var dataDir = Path.GetDirectoryName(Paths.ManagedPath);
                var file = Path.Combine(dataDir ?? "", "globalgamemanagers");
                if (!File.Exists(file)) { Log.LogWarning("globalgamemanagers not found; can't enable Unity audio."); return; }
                var bytes = File.ReadAllBytes(file);
                long offset = FindDisableAudioFlag(bytes);
                if (offset < 0) { Log.LogWarning("Couldn't find the AudioManager settings; Borderlands 2 sounds will stay silent."); return; }
                if (bytes[offset] == 0) { Log.LogInfo("Unity audio is already enabled."); return; }
                var backup = file + ".hjbackup";
                if (!File.Exists(backup)) File.Copy(file, backup);
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                {
                    fs.Seek(offset, SeekOrigin.Begin);
                    fs.WriteByte(0);
                }
                Log.LogInfo("Enabled Unity audio for Handsome Jack's Borderlands 2 sounds (original kept as globalgamemanagers.hjbackup).");
            }
            catch (Exception e)
            {
                Log.LogError("Couldn't enable Unity audio: " + e.Message);
            }
        }

        /// <summary>Byte offset of AudioManager.m_DisableAudio in a Unity 2021 serialized file (format 22), or -1.</summary>
        public static long FindDisableAudioFlag(byte[] d)
        {
            uint version = BE32(d, 8);
            if (version < 22) return -1;
            int p = 16;
            bool little = d[p] == 0; p += 4;
            p += 4;                                   // metadata size
            p += 8;                                   // file size
            long dataOffset = (long)BE64(d, p); p += 8;
            p += 8;                                   // unknown
            while (d[p] != 0) p++;                    // unity version string
            p++;
            p += 4;                                   // target platform
            bool typeTree = d[p] != 0; p += 1;
            if (typeTree) return -1;                  // player builds strip type trees; bail out on anything unexpected
            int typeCount = I32(d, p, little); p += 4;
            var classIds = new int[typeCount];
            for (int i = 0; i < typeCount; i++)
            {
                int cid = I32(d, p, little); p += 4;
                p += 1;                               // stripped
                p += 2;                               // script type index
                if (cid == 114 || cid < 0) p += 16;   // script id
                p += 16;                              // old type hash
                classIds[i] = cid;
            }
            int objectCount = I32(d, p, little); p += 4;
            for (int i = 0; i < objectCount; i++)
            {
                p = (p + 3) & ~3;
                p += 8;                               // path id
                long start = I64(d, p, little); p += 8;
                uint size = (uint)I32(d, p, little); p += 4;
                int typeIndex = I32(d, p, little); p += 4;
                if (typeIndex < 0 || typeIndex >= typeCount || classIds[typeIndex] != 11) continue;   // 11 = AudioManager
                long baseOff = dataOffset + start;
                if (baseOff < 0 || baseOff + size > d.Length) return -1;
                long q = 12 + 20;                     // volume, rolloff, doppler; speaker mode, sample rate, DSP buffer, voice counts
                for (int s = 0; s < 2; s++)           // spatializer and ambisonic decoder plugin names (aligned to 4 within the object)
                {
                    if (q + 4 > size) return -1;
                    int len = I32(d, (int)(baseOff + q), little);
                    if (len < 0 || len > 256) return -1;
                    q += 4 + len;
                    q = (q + 3) & ~3L;
                }
                // m_DisableAudio and m_VirtualizeEffects are bools: only accept the spot if both look like bools.
                if (q + 2 > size) return -1;
                byte flag = d[baseOff + q], next = d[baseOff + q + 1];
                if (flag > 1 || next > 1) return -1;
                return baseOff + q;
            }
            return -1;
        }

        private static uint BE32(byte[] d, int p) => (uint)(d[p] << 24 | d[p + 1] << 16 | d[p + 2] << 8 | d[p + 3]);
        private static ulong BE64(byte[] d, int p) => (ulong)BE32(d, p) << 32 | BE32(d, p + 4);
        private static int I32(byte[] d, int p, bool little) => little ? BitConverter.ToInt32(d, p) : (int)BE32(d, p);
        private static long I64(byte[] d, int p, bool little) => little ? BitConverter.ToInt64(d, p) : (long)BE64(d, p);
    }
}
