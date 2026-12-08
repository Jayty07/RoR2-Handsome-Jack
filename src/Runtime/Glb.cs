using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HandsomeJack.Runtime
{
    /// <summary>
    /// Reads a binary glTF 2.0 (.glb): the JSON document plus typed access to accessors and embedded images.
    /// Unity-independent so it can be tested on its own.
    /// </summary>
    public class Glb
    {
        public Dictionary<string, object> Json { get; private set; }
        public byte[] Bin { get; private set; }

        public static Glb Load(string path) => Parse(File.ReadAllBytes(path));

        public static Glb Parse(byte[] data)
        {
            if (data.Length < 20 || BitConverter.ToUInt32(data, 0) != 0x46546C67) throw new InvalidDataException("Not a .glb file");
            int jsonLen = BitConverter.ToInt32(data, 12);
            if (BitConverter.ToUInt32(data, 16) != 0x4E4F534A) throw new InvalidDataException("First chunk is not JSON");
            var glb = new Glb { Json = (Dictionary<string, object>)MiniJson.Parse(Encoding.UTF8.GetString(data, 20, jsonLen)) };
            int p = 20 + jsonLen;
            if (p + 8 <= data.Length)
            {
                int binLen = BitConverter.ToInt32(data, p);
                glb.Bin = new byte[binLen];
                Buffer.BlockCopy(data, p + 8, glb.Bin, 0, binLen);
            }
            return glb;
        }

        public List<object> List(string key) => MiniJson.Arr(Json, key) ?? new List<object>();

        public static int Components(string type)
        {
            switch (type)
            {
                case "SCALAR": return 1;
                case "VEC2": return 2;
                case "VEC3": return 3;
                case "VEC4": return 4;
                case "MAT4": return 16;
                default: throw new InvalidDataException("Unsupported accessor type " + type);
            }
        }

        private void View(int accessor, out int offset, out int stride, out int count, out int comps, out int ctype, out bool normalized)
        {
            var acc = List("accessors")[accessor];
            var view = List("bufferViews")[MiniJson.Int(acc, "bufferView")];
            comps = Components(MiniJson.Str(acc, "type"));
            ctype = MiniJson.Int(acc, "componentType");
            count = MiniJson.Int(acc, "count");
            normalized = MiniJson.Bool(acc, "normalized");
            int size = ctype == 5126 || ctype == 5125 ? 4 : ctype == 5123 || ctype == 5122 ? 2 : 1;
            offset = MiniJson.Int(view, "byteOffset", 0) + MiniJson.Int(acc, "byteOffset", 0);
            stride = MiniJson.Int(view, "byteStride", 0);
            if (stride <= 0) stride = size * comps;
        }

        /// <summary>Accessor as floats (count * components), converting integer types (normalized if flagged).</summary>
        public float[] Floats(int accessor)
        {
            View(accessor, out int off, out int stride, out int count, out int comps, out int ctype, out bool norm);
            var outv = new float[count * comps];
            for (int i = 0; i < count; i++)
            {
                int b = off + i * stride;
                for (int c = 0; c < comps; c++)
                {
                    float v;
                    switch (ctype)
                    {
                        case 5126: v = BitConverter.ToSingle(Bin, b + 4 * c); break;
                        case 5125: v = BitConverter.ToUInt32(Bin, b + 4 * c); break;
                        case 5123: v = BitConverter.ToUInt16(Bin, b + 2 * c); if (norm) v /= 65535f; break;
                        case 5122: v = BitConverter.ToInt16(Bin, b + 2 * c); if (norm) v = Math.Max(v / 32767f, -1f); break;
                        case 5121: v = Bin[b + c]; if (norm) v /= 255f; break;
                        case 5120: v = (sbyte)Bin[b + c]; if (norm) v = Math.Max(v / 127f, -1f); break;
                        default: throw new InvalidDataException("componentType " + ctype);
                    }
                    outv[i * comps + c] = v;
                }
            }
            return outv;
        }

        /// <summary>Accessor as integers (indices, joint ids).</summary>
        public int[] Ints(int accessor)
        {
            View(accessor, out int off, out int stride, out int count, out int comps, out int ctype, out _);
            var outv = new int[count * comps];
            for (int i = 0; i < count; i++)
            {
                int b = off + i * stride;
                for (int c = 0; c < comps; c++)
                {
                    switch (ctype)
                    {
                        case 5125: outv[i * comps + c] = (int)BitConverter.ToUInt32(Bin, b + 4 * c); break;
                        case 5123: outv[i * comps + c] = BitConverter.ToUInt16(Bin, b + 2 * c); break;
                        case 5121: outv[i * comps + c] = Bin[b + c]; break;
                        default: throw new InvalidDataException("Index componentType " + ctype);
                    }
                }
            }
            return outv;
        }

        /// <summary>Bytes of an embedded image (PNG/JPEG) stored in a bufferView.</summary>
        public byte[] ImageBytes(int image)
        {
            var img = List("images")[image];
            var view = List("bufferViews")[MiniJson.Int(img, "bufferView")];
            int off = MiniJson.Int(view, "byteOffset", 0), len = MiniJson.Int(view, "byteLength");
            var b = new byte[len];
            Buffer.BlockCopy(Bin, off, b, 0, len);
            return b;
        }
    }
}
