using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Lightrealm.Realms
{
    public static class RealmPackage
    {
        public const int CurrentSchemaVersion = 2;

        public const long MaxFileBytes = 64L * 1024 * 1024;
        public const int MaxJsonDepth = 32;

        static readonly Dictionary<int, Func<JObject, JObject>> Migrations = new()
        {
            // 1 -> 2: races
            [1] = j => j,
        };

        static JsonSerializerSettings Settings(bool strict) => new()
        {
            TypeNameHandling = TypeNameHandling.None,                 // never construct types the file names
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            MissingMemberHandling = strict ? MissingMemberHandling.Error : MissingMemberHandling.Ignore,
            MaxDepth = MaxJsonDepth,
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Double,
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Converters = { new StringEnumConverter(new CamelCaseNamingStrategy(), allowIntegerValues: false) },
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        static JsonSerializer Serializer(bool strict) => JsonSerializer.Create(Settings(strict));

        public static string ToJson(RealmBlueprint realm, bool indented = true)
            => JsonConvert.SerializeObject(realm, indented ? Formatting.Indented : Formatting.None, Settings(true));

        public static void Save(RealmBlueprint realm, string path)
        {
            realm.SchemaVersion = CurrentSchemaVersion;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, ToJson(realm), new UTF8Encoding(false));
            File.Move(tmp, path, overwrite: true);
        }

        public static RealmBlueprint Load(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                throw new RealmFormatException($"Realm file not found: {path}");
            }
            if (info.Length > MaxFileBytes)
            {
                throw new RealmFormatException($"Realm file is too large ({info.Length} bytes)");
            }
            return Parse(File.ReadAllText(path));
        }

        // parses (and migrates forward) a realm from JSON text
        public static RealmBlueprint Parse(string json)
        {
            if (json == null)
            {
                throw new RealmFormatException(Loc.En("realm_package.no_realm_data"));
            }
            if (Encoding.UTF8.GetByteCount(json) > MaxFileBytes)
            {
                throw new RealmFormatException(Loc.En("realm_package.realm_data_is_too_large"));
            }
            JObject root;
            try
            {
                using var reader = new JsonTextReader(new StringReader(json)) { MaxDepth = MaxJsonDepth, DateParseHandling = DateParseHandling.None };
                root = JObject.Load(reader);
            }
            catch (JsonException ex) { throw new RealmFormatException((Loc.En("realm_package.realm_file_is_not_valid_json") + " ") + ex.Message, ex); }

            int version = root.Value<int?>("schemaVersion") ?? 0;
            if (version <= 0)
            {
                throw new RealmFormatException(Loc.En("realm_package.realm_file_has_no_schemaversion"));
            }
            if (version > CurrentSchemaVersion)
            {
                throw new RealmFormatException($"This realm uses format {version}, made by a newer game version ({root.Value<string>("gameVersion")}). This game reads up to {CurrentSchemaVersion}.");
            }
            while (version < CurrentSchemaVersion)
            {
                if (!Migrations.TryGetValue(version, out var step))
                {
                    throw new RealmFormatException($"No migration from realm format {version}");
                }
                root = step(root);
                version++;
                root["schemaVersion"] = version;
            }

            try { return root.ToObject<RealmBlueprint>(Serializer(strict: true)) ?? throw new RealmFormatException(Loc.En("realm_package.empty_realm")); }
            catch (JsonException ex) { throw new RealmFormatException((Loc.En("realm_package.realm_file_does_not_match_the") + " ") + ex.Message, ex); }
        }

        public static string StoryToJson(RealmStory s) => JsonConvert.SerializeObject(s, Formatting.None, Settings(true));
        public static RealmStory StoryFromJson(string json) => JsonConvert.DeserializeObject<RealmStory>(json, Settings(false)) ?? new RealmStory();

        public static string ContentHash(RealmBlueprint realm)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(ToJson(realm, indented: false));
            return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        }
    }

    public sealed class RealmFormatException : Exception
    {
        public RealmFormatException(string message, Exception inner = null) : base(message, inner) { }
    }
}
