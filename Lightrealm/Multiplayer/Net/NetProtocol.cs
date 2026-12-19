using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightrealm.Net
{
    public sealed class NetMsg
    {
        public string Type;
        public int From;
        // Host-assigned order for actions; 0 for everything else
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
        public const int Version = 2;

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

    public enum NetEventKind { Connected, Disconnected, Data, Error }


    public struct NetEvent
    {
        public NetEventKind Kind;
        public int Peer;
        public byte[] Data;
        public string Message;
    }


    public interface INetTransport : IDisposable
    {
        // "LAN" or "Steam", for display
        string Kind { get; }
        bool IsHost { get; }
        // the code other players type to join (host only, once hosting)
        string JoinCode { get; }
        bool IsOpen { get; }

        void Host();
        void Join(string code);
        // Send to one peer (client: peer 0 is the host)
        void Send(int peer, byte[] data);
        // Host: send to every connected peer except
        void Broadcast(byte[] data, int except = -1);
        void Kick(int peer);
        bool Poll(out NetEvent e);
        void Close();
    }
}
