using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Lightrealm.Realms
{
    public static class CharacterPreview
    {
        static World _world;
        static Architect _shown;
        static string _key;
        static int[] _baseStats;
        public static Architect For(CharacterSpec spec)
        {
            string key = JsonConvert.SerializeObject(spec);
            if (key == _key)
            {
                return _shown;
            }
            _key = key;
            _shown = null;
            var live = Game1.GameWorld;
            try
            {
                _world ??= Build();
                Game1.GameWorld = _world;
                _world.rnd = new SerializableRandom(12345);   // the same every time: nothing in the preview is random
                var gate = (Location)_world.EntityLedger[_world.Realm.GatewayLocationId];
                var d = gate.Districts[0];
                var copy = JsonConvert.DeserializeObject<CharacterSpec>(JsonConvert.SerializeObject(spec));
                copy.Player = "";
                if (string.IsNullOrWhiteSpace(copy.Name))
                {
                    copy.Name = Loc.En("character_preview.preview");
                }
                _shown = CharacterCreator.Create(_world, copy, gate, d, d.DistrictMap[3 + 4 * 7]);
                _baseStats = CharacterCreator.LastBaseStats;
            }
            catch { _shown = null; }
            finally { Game1.GameWorld = live; }
            return _shown;
        }

        static Architect _npc;
        static string _npcKey;
        static World _npcWorld;   // the Realm Creator's people previews

        public static Architect ForNpc(string race, string sex, int age, string role, int level, List<(string Type, string Dye)> outfit, int seed)
        {
            string key = JsonConvert.SerializeObject(new object[] { race, sex, age, role, level, outfit, seed });
            if (key == _npcKey)
            {
                return _npc;
            }
            _npcKey = key; _npc = null;
            var live = Game1.GameWorld;
            try
            {
                _npcWorld ??= Build();
                var _world = _npcWorld;
                Game1.GameWorld = _world;
                _world.rnd = new SerializableRandom(seed);
                var gate = (Location)_world.EntityLedger[_world.Realm.GatewayLocationId];
                var d = gate.Districts[0];
                var r = _world.GetRace(race) ?? _world.GetRace("luminarch");
                if (r == null || r.Name != race)
                {
                    r = _world.Races.Concat(_world.WildRaces).FirstOrDefault(x => x.Name == race) ?? _world.GetRace("luminarch");
                }
                var a = new Architect(null, sex, r, Math.Max(1, age), role, new EntityList<Object>(), gate, d, d.DistrictMap[3 + 4 * 7], "", Math.Max(1, level), false);
                a.Name = Loc.En("character_preview.preview");
                a.PopulateSelf(_world.HumanoidRaces.Contains(r));
                if (outfit != null && outfit.Count > 0)
                {
                    a.Clothing.Clear();
                    foreach (var (type, dye) in outfit)
                    {
                        var o = new Object(null, type, new EntityList<Material> { _world.Cloths[0] }, null);
                        if (!string.IsNullOrEmpty(dye) && dye != "none")
                        {
                            o.DyedColor = dye;
                        }
                        a.Clothing.Add(o);
                    }
                }
                _npc = a;
            }
            catch { _npc = null; }
            finally { Game1.GameWorld = live; }
            return _npc;
        }

        // runs
        public static T InNpcWorld<T>(Func<T> read)
        {
            if (_npcWorld == null)
            {
                return default;
            }
            var live = Game1.GameWorld;
            try { Game1.GameWorld = _npcWorld; return read(); }
            catch { return default; }
            finally { Game1.GameWorld = live; }
        }

        public static Architect Shown => _shown;

        static World Build()
        {
            var bp = Creator.CreatorModel.NewRealm(Loc.En("character_preview.preview"));
            bp.Id = "character-preview";
            return RealmBuilder.Build(bp);   // sets Game1.GameWorld; For() puts the live one back
        }

        // runs
        public static T InWorld<T>(Func<T> read)
        {
            if (_world == null)
            {
                return default;
            }
            var live = Game1.GameWorld;
            try { Game1.GameWorld = _world; return read(); }
            catch { return default; }
            finally { Game1.GameWorld = live; }
        }

        public static void WithWorld(Action draw)
        {
            if (_world == null)
            {
                return;
            }
            var live = Game1.GameWorld;
            try { Game1.GameWorld = _world; draw(); }
            catch { }
            finally { Game1.GameWorld = live; }
        }
    }
}
