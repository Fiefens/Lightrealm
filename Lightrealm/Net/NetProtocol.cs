using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightrealm.Net
{
    /// <summary>
    /// One message between players. Small and typed: <see cref="Type"/> says what it is, <see cref="Body"/> carries
    /// the details as JSON. Bulk data (a save file, if world sync by seed ever fails) travels as GZip'd
    /// <see cref="Chunk"/> pieces.
    /// </summary>
    public sealed class NetMsg
    {
        /// <summary>Message kind, e.g. "hello", "lobby", "chat", "action".</summary>
        public string Type;
        /// <summary>Player id of the sender (0 = host). Set by the host when it relays.</summary>
        public int From;
        /// <summary>Host-assigned order for actions; 0 for everything else.</summary>
        public long Seq;
        public JToken Body;
        public byte[] Chunk;

        public static NetMsg Make(string type, object body = null) =>
            new NetMsg { Type = type, Body = body == null ? null : JToken.FromObject(body) };

        public T Get<T>() => Body == null ? default : Body.ToObject<T>();

        public override string ToString() => $"{Type} from {From}" + (Seq != 0 ? $" #{Seq}" : "");
    }

    public static class NetProtocol
    {
        /// <summary>Bumped whenever messages change shape; players on different versions can't join each other.</summary>
        public const int Version = 1;

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            Formatting = Formatting.None,
        };

        public static byte[] Encode(NetMsg m) => Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(m, Settings));

        public static NetMsg Decode(byte[] data)
        {
            try { return JsonConvert.DeserializeObject<NetMsg>(Encoding.UTF8.GetString(data), Settings); }
            catch { return null; }
        }

        public static byte[] Compress(byte[] raw)
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Fastest, true)) gz.Write(raw, 0, raw.Length);
            return ms.ToArray();
        }

        public static byte[] Decompress(byte[] packed)
        {
            using var src = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var dst = new MemoryStream();
            src.CopyTo(dst);
            return dst.ToArray();
        }
    }
}
