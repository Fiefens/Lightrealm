using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class Journeys
    {
        // road encounters

        internal static Leg Road(DriftState d, Journey j, Location from, Leg next)
        {
            var to = Entity.EntityGetOrNull<Location>(next.PlaceId);
            if (from?.Region == null || to?.Region == null || j.Current?.Role == "R")
            {
                return null;
            }
            int gap = FactionLife.Tiles(from, to);
            if (gap <= Math.Max(2, TilesFor(j.Number) / 2))
            {
                return null;
            }
            double mx = (from.Region.X + to.Region.X) / 2.0, mz = (from.Region.Z + to.Region.Z) / 2.0;
            var mid = W.AllLocations.Where(l => l?.Region != null && l.Districts.Count > 0 && l != d.Core && l != to && !j.Visited.Contains(l.ID))
                                    .OrderBy(l => Math.Max(Math.Abs(l.Region.X - mx), Math.Abs(l.Region.Z - mz))).ThenBy(l => l.ID).FirstOrDefault();
            if (mid == null)
            {
                return null;
            }
            var c = StoryCtx.For(d, j, mid, Math.Max(2, gap / 2));
            foreach (var t in Order(c, d, j, "R"))
            {
                var leg = t.Bind(c, "R");
                if (leg == null)
                {
                    continue;
                }
                leg.TemplateId = t.Id; leg.Role = "R";
                return leg;
            }
            return null;
        }

        static void StartPending(DriftState d, Architect by)
        {
            var j = d.Journey;
            var next = j?.Pending;
            if (j == null || by == null)
            {
                return;
            }
            j.Pending = null;
            if (next == null)
            {
                NextLeg(d, by, by.Location ?? d.Core);
                return;
            }
            j.Legs.Add(next);
            by.AnnounceToParty(Loc.S("drift.journey.lead", ("line", next.Lines[0])), Color.Magenta, new EntityList<Entity>(next.Slots.Values.Select(QuestLocate.Live).Where(e => e != null)));
            if (d.Active != null)
            {
                Show(d, d.Active, next, first: false);
            }
            if (StartLeg(d, next, by) != null)
            {
                return;
            }
            j.Legs.Remove(next);
            NextLeg(d, by, Entity.EntityGetOrNull<Location>(next.PlaceId) ?? by.Location ?? d.Core);
        }

        // twist reveals

        static readonly HashSet<string> NotTalk = new HashSet<string> { "tie", "examine", "give", "free", "read", "raze", "persuaded", "let_go" };

        public static void Heard(Architect by, Entity target, string how)
        {
            var leg = D?.Journey?.Current;
            if (leg == null || target == null || leg.Reveals.Count == 0)
            {
                return;
            }
            bool talk = target is Architect && !NotTalk.Contains(how);
            foreach (var r in leg.Reveals.Where(r => !r.Said && r.Trigger != "arrive" && r.Trigger != "start" && r.Trigger != "done").ToList())
            {
                if (r.Trigger != how && !(r.Trigger == "talk" && talk) && !(r.Trigger == "untie" && how == "free"))
                {
                    continue;
                }
                var about = string.IsNullOrEmpty(r.Slot) ? null : leg.Get<Entity>(r.Slot);
                if (about != null && about.ID == target.ID)
                {
                    Say(leg, r, by);
                }
            }
        }

        static void RevealNow(Leg leg, string trigger, string slot, Architect by)
        {
            if (leg == null || by == null)
            {
                return;
            }
            foreach (var r in leg.Reveals.Where(r => !r.Said && r.Trigger == trigger && (slot == null || r.Slot == slot)).ToList()) Say(leg, r, by);
        }

        public static void Tick()
        {
            var d = D; var leg = d?.Journey?.Current;
            if (leg == null || P == null)
            {
                return;
            }
            MeetOnArrival(leg);
            foreach (var r in leg.Reveals.Where(r => !r.Said && r.Trigger == "arrive").ToList())
            {
                var about = string.IsNullOrEmpty(r.Slot) ? null : leg.Get<Entity>(r.Slot);
                Architect seer = about switch
                {
                    Architect a => P.Architects.FirstOrDefault(m => m.IsAlive && m.Block != null && a.Block == m.Block && a.Room == m.Room),
                    Object o => P.Architects.FirstOrDefault(m => m.IsAlive && m.Block != null && ((o.Room != null && o.Room == m.Room) || (o.Room == null && o.Block == m.Block) || QuestLocate.Holds(m, o))),
                    Structure s => P.Architects.FirstOrDefault(m => m.IsAlive && m.Room?.Structure == s),
                    _ => P.Architects.FirstOrDefault(m => m.IsAlive && m.Location != null && m.Location.ID == leg.PlaceId),
                };
                if (seer != null)
                {
                    Say(leg, r, seer);
                }
            }
        }

        // leg Val "meet" = a slot: that person comes to the block where the party arrives at the leg's place (once; playtest 12-09, the toll keeper)
        static void MeetOnArrival(Leg leg)
        {
            if (!leg.Vals.TryGetValue("meet", out var slot) || string.IsNullOrEmpty(slot) || leg.Vals.ContainsKey("met"))
            {
                return;
            }
            var who = leg.Get<Architect>(slot);
            if (who == null || !who.IsAlive || who.District == null || !who.District.IsLoaded)
            {
                return;
            }
            var m = P.Architects.FirstOrDefault(x => x.IsAlive && x.District == who.District && x.Block != null && x.Location != null && x.Location.ID == leg.PlaceId);
            if (m == null)
            {
                return;
            }
            leg.Vals["met"] = "1";
            if (who.Block != m.Block || who.Room != m.Room)
            {
                Relocation.MoveWithin(who, m.Block, m.Room?.Structure, m.Room);
            }
        }

        static void Say(Leg leg, Reveal r, Architect by)
        {
            r.Said = true;
            var speaker = string.IsNullOrEmpty(r.Speaker) ? null : leg.Get<Architect>(r.Speaker);
            LocString line = speaker != null && speaker.IsAlive && speaker.UnconsciousCycles <= 0 && speaker.District == by.District ? DriftDirector.Says(speaker, r.Line) : (LocString)r.Line;
            if (!string.IsNullOrWhiteSpace(r.Line))
            {
                by.AnnounceToParty(line, Color.Magenta, new EntityList<Entity>(leg.Slots.Values.Select(QuestLocate.Live).Where(e => e != null).Take(3)));
            }
            ApplyReveal(leg, r, by);
            D?.Journey?.Log.Add($"reveal {leg.TemplateId}/{r.Trigger}: {r.Effect}");
        }

        static void ApplyReveal(Leg leg, Reveal r, Architect by)
        {
            if (string.IsNullOrEmpty(r.Effect))
            {
                return;
            }
            int colon = r.Effect.IndexOf(':');
            string kind = colon < 0 ? r.Effect : r.Effect.Substring(0, colon), arg = colon < 0 ? "" : r.Effect.Substring(colon + 1);
            if (kind == "hostile" && leg.Get<Architect>(arg) is Architect foe && foe.IsAlive && !foe.Bound)
            {
                foe.Task = "killtarget"; foe.TargetArchitect = by;
            }
            else if (kind == "way" && Entity.EntityGetOrNull<Quest>(leg.QuestId)?.Plan?.Step is QuestStep st)
            {
                foreach (var w in st.AllWays().Where(w => w.State == "hidden" && (w.Way ?? w.Objective) == arg)) { w.State = "active"; w.Vals.Remove("hidden"); }
            }
            else if (kind == "lead" && QuestLocate.Live(leg.Slot(arg)) is Entity e && JO_Where(e) is Location l)
            {
                leg.LeadId = l.ID;
            }
            else if (kind == "fire" && leg.Get<Structure>(arg) is Structure s && !s.Burned && s.Rooms.Count > 0)
            {
                // the building is alight when you get there
                var room = s.Rooms.FirstOrDefault(rm => !Fire.Burning(rm) && !Fire.BurntOut(rm));
                if (room != null)
                {
                    s.RoomFire ??= new Dictionary<int, double>();
                    s.RoomFire[Fire.Index(room)] = Game1.GameWorld.Cycle;
                }
            }
        }
        static Location JO_Where(Entity e) => e switch
        {
            Architect a => QuestLocate.WhereIs(a), Object o => QuestLocate.Item(o).At, Location l => l,
            Structure s => s.Block?.District?.Location, _ => null,
        };

        // messengers

        public static void Messenger(DriftState d, Architect by, LocString news, string reward = null, Leg leg = null)
        {
            if (d?.Faction == null || by == null)
            {
                return;
            }
            by.AnnounceToParty(Loc.S("drift.journey.messenger", ("faction", d.Faction.Name), ("news", news ?? "")), Color.Magenta, new EntityList<Entity>() { d.Faction });
            if (!string.IsNullOrEmpty(reward))
            {
                Reward(d, by, leg ?? d.Journey?.Current ?? new Leg(), reward);
            }
            d.Journey?.Log.Add($"messenger: {reward ?? "news"}");
        }

        static void MaybeMessenger(DriftState d, Leg leg, Architect by)
        {
            var j = d.Journey;
            int i = j?.Legs.IndexOf(leg) ?? -1;
            if (j == null || by == null || i < 1 || leg.Role is "H" or "R" || j.MessengerLegs.Contains(i) || W.rnd.Next(3) != 0)
            {
                return;
            }
            j.MessengerLegs.Add(i);
            bool healing = P.Architects.Any(a => a.Inventory.Any(o => o != null && (o.Type == "potion of mending" || o.Type == "bandage")));
            if (!healing)
            {
                Messenger(d, by, Loc.S("drift.journey.messenger.resupply", ("giver", First(d.Giver))), "potion:potion of mending", leg);
            }
            else
            {
                Messenger(d, by, Loc.S("drift.journey.messenger.word", ("giver", First(d.Giver)), ("n", j.StoryLegs)));
            }
        }

        // journey helpers

        public static bool JoinHelper(DriftState d, Architect a, Architect by)
        {
            var j = d?.Journey;
            if (j == null || a == null || by == null || !a.IsAlive || a.Bound || Multiplayer.Active || P == null || P.Architects.Contains(a))
            {
                return false;
            }
            if (a.Group != null)
            {
                j.HelperGroups[a.ID] = a.Group.ID;
                a.Group.Architects.Remove(a);
                a.Group = null;
            }
            a.Task = ""; a.TargetArchitect = null; a.NextMigrationLocation = null;
            PartyFollow.JoinFollowing(a);
            if (!P.Architects.Contains(a))
            {
                return false;
            }
            if (!j.Helpers.Contains(a.ID))
            {
                j.Helpers.Add(a.ID);
            }
            foreach (var m in P.Architects)
            {
                if (!m.KnownArchitects.Contains(a))
                {
                    m.KnownArchitects.Add(a);
                }
                if (!a.KnownArchitects.Contains(m))
                {
                    a.KnownArchitects.Add(m);
                }
            }
            a.UpdateNames();
            return true;
        }

        public static void KeepHelper(Architect a)
        {
            var j = D?.Journey;
            if (j == null || a == null || !j.Helpers.Remove(a.ID))
            {
                return;
            }
            j.HelperGroups.Remove(a.ID);
            j.Log.Add(Loc.En("journey_kit.helper_stays_for_good", ("a", a.Name)));
        }

        internal static void Release(DriftState d, Journey j, Architect by)
        {
            foreach (var id in j.Helpers.ToList())
            {
                var a = QuestLocate.Live(id) as Architect;
                j.Helpers.Remove(id);
                if (a == null)
                {
                    continue;
                }
                P?.Architects.Remove(a);
                a.PartyActive = false; a.PartyFollowing = false; a.Task = ""; a.TargetArchitect = null;
                if (j.HelperGroups.TryGetValue(id, out int gid) && Entity.EntityGetOrNull<Group>(gid) is Group g && a.IsAlive)
                {
                    if (!g.Architects.Contains(a))
                    {
                        g.Architects.Add(a);
                    }
                    a.Group = g;
                }
                j.HelperGroups.Remove(id);
                if (!a.IsAlive)
                {
                    continue;
                }
                var home = a.HomeLocation;
                if (home != null && home != a.Location)
                {
                    a.NextMigrationLocation = home;
                    a.MigrationReason = Loc.En("journey_kit.back_to_my_life");
                }
                by?.AnnounceToParty(DriftDirector.Says(a, Loc.S("drift.journey.helper.bye", ("home", home?.Name ?? ""))), Color.Magenta, new EntityList<Entity>() { a });
                j.Log.Add(Loc.En("journey_kit.helper_went_home", ("a", a.Name)));
            }
        }

        // more reward kinds

        public static bool StackedOn = false;

        static readonly Dictionary<string, (int Lo, int Hi)> PassiveRange = new Dictionary<string, (int, int)>
        {
            ["+attack"] = (5, 8), ["+shield"] = (4, 7), ["+dodge"] = (2, 4), ["+weaponreaction"] = (3, 5),
            ["+bashpierce"] = (6, 9), ["+slashthrash"] = (6, 9), ["+regen"] = (1, 2),
        };
        public const double GreaterScale = 1.75;

        static void RewardMore(DriftState d, Architect by, Leg leg, string kind)
        {
            var j = d?.Journey;
            string head = kind.Contains(':') ? kind.Substring(0, kind.IndexOf(':')) : kind;
            string arg = kind.Contains(':') ? kind.Substring(kind.IndexOf(':') + 1) : null;
            switch (head)
            {
                case "buried":
                {
                    var near = (arg != null ? JO_Where(leg.Get<Entity>(arg)) : null) ?? Entity.EntityGetOrNull<Location>(leg.PlaceId) ?? by.Location;
                    var place = near?.Districts.Count > 0 ? near : W.AllLocations.Where(l => l?.Districts.Count > 0).OrderBy(l => FactionLife.Tiles(near, l)).ThenBy(l => l.ID).FirstOrDefault();
                    var blocks = place?.Districts[0].DistrictMap.Where(b => b != null && b.Biome != "ocean" && b.Structures.Count == 0).ToList();
                    if (blocks == null || blocks.Count == 0)
                    {
                        Reward(d, by, leg, "potion");
                        return;
                    }
                    var b = blocks[W.rnd.Next(blocks.Count)];
                    var cache = ImbuedItem(null, false, b);
                    b.BuriedObjects.Add(cache);
                    var pot = Potion.Make(W, null); pot.Block = b; b.BuriedObjects.Add(pot);
                    if (j != null)
                    {
                        j.Caches[b.ID] = cache.ID;
                    }
                    by.AnnounceToParty(Loc.S("drift.journey.reward.buried", ("place", place.Name), ("x", b.X), ("z", b.Z)), Color.Gold, new EntityList<Entity>() { place });
                    leg.Rewards.Add($"buried:{b.ID}");
                    return;
                }
                case "skill":
                {
                    string prof = arg ?? by.Proficiencies.OrderByDescending(p => p.Item2).ThenBy(p => p.Item1, StringComparer.Ordinal).First().Item1;
                    int i = by.Proficiencies.FindIndex(p => p.Item1 == prof);
                    if (i < 0)
                    {
                        Reward(d, by, leg, "soul");
                        return;
                    }
                    by.SetXP(prof, Math.Max(by.Proficiencies[i].Item2 + 1, NextLevelXp(by.Proficiencies[i].Item2)));   // exactly one level
                    by.AnnounceToParty(Loc.S("drift.journey.reward.skill", ("who", by.ReferredToNames.FirstOrDefault() ?? by.Name), ("skill", prof)), Color.Gold, new EntityList<Entity>() { by });
                    leg.Rewards.Add(Loc.En("journey_kit.skill") + prof);
                    return;
                }
                case "spell":
                {
                    var unknown = W.AllSpells.Where(s => s != null && !by.SpellsKnown.Contains(s) && (arg == null || s.Metadata == arg)).OrderBy(s => s.Metadata, StringComparer.Ordinal).ToList();
                    var spell = unknown.Count == 0 ? null : unknown[W.rnd.Next(unknown.Count)];
                    if (spell == null)
                    {
                        Reward(d, by, leg, "skill");
                        return;
                    }
                    by.SpellsKnown.Add(spell);
                    by.AnnounceToParty(Loc.S("drift.journey.reward.spell", ("who", by.ReferredToNames.FirstOrDefault() ?? by.Name), ("spell", spell.Metadata)), Color.Gold, new EntityList<Entity>() { by });
                    leg.Rewards.Add(Loc.En("path_void.spell") + spell.Metadata);
                    if (j != null && j.Proudest == null)
                    {
                        j.Proudest = Loc.T("drift.journey.proud.spell", ("spell", spell.Metadata));
                    }
                    return;
                }
                case "crystal":
                {
                    var crystal = new Object(null, Loc.En("pirates.invocation_crystal"), new EntityList<Material>() { W.Archaeon }, false, false, null, null, 10, false, by.Block, null, null, false);
                    by.Inventory.Add(crystal);
                    by.AnnounceToParty(Loc.S("drift.journey.reward.crystal"), Color.Gold, new EntityList<Entity>() { crystal });
                    leg.Rewards.Add("crystal");
                    if (j != null)
                    {
                        j.Proudest = Loc.T("drift.journey.proud.crystal");
                    }
                    return;
                }
                case "imbued":
                case "greater":
                case "stacked":
                {
                    bool stacked = head == "stacked" && StackedOn;
                    bool greater = head == "greater" || (head == "stacked" && !StackedOn);
                    var item = ImbuedItem(arg, greater, by.Block, stacked ? 3 : 1);
                    by.Inventory.Add(item);
                    var place = Entity.EntityGetOrNull<Location>(leg.PlaceId);
                    item.AddProvenance(Loc.En("journey_kit.found_by", ("stamp", Event.Stamp()), ("by", by.Name), ("T", (place != null ? (Loc.En("journey_kit.in") + " ") + place.Name : ""))));
                    string tag = stacked ? "stacked" : greater ? "greater" : "imbued";
                    by.AnnounceToParty(Loc.S("drift.journey.reward." + tag, ("item", item.ReferredToNames.FirstOrDefault() ?? item.Type), ("effect", item.Imbuements.FirstOrDefault()?.GetDescription() ?? "")), Color.Gold, new EntityList<Entity>() { item });
                    leg.Rewards.Add($"{tag}:{item.ID}");
                    if (j != null && (greater || stacked))
                    {
                        j.Proudest = Loc.T("drift.journey.proud.greater", ("item", item.ReferredToNames.FirstOrDefault() ?? item.Type));
                    }
                    return;
                }
                case "store":
                {
                    var store = PathForge.EnsureStore(by);
                    if (store == null || store.Imbuements.Count >= PathForge.StoreCap)
                    {
                        Reward(d, by, leg, "imbued");
                        return;
                    }
                    var (eff, power) = RollPassive(null, false);
                    store.Imbuements.Add(new Imbuement(false, "always", eff, 0, power, store) { IsActive = false });
                    by.AnnounceToParty(Loc.S("drift.journey.reward.store", ("effect", store.Imbuements.Last().GetDescription())), Color.Gold, new EntityList<Entity>() { by });
                    leg.Rewards.Add(Loc.En("journey_kit.store") + eff);
                    return;
                }
                case "person":
                {
                    var a = leg.Get<Architect>(arg ?? "target");
                    if (a == null || !JoinHelper(d, a, by))
                    {
                        Reward(d, by, leg, "soul");
                        return;
                    }
                    by.AnnounceToParty(DriftDirector.Says(a, Loc.S("drift.journey.reward.person")), Color.Gold, new EntityList<Entity>() { a });
                    leg.Rewards.Add(Loc.En("journey_kit.person") + a.ID);
                    if (j != null)
                    {
                        j.Proudest ??= Loc.T("drift.journey.proud.person", ("name", First(a)));
                    }
                    return;
                }
                default:
                    d?.Log.Add(Loc.En("journey_kit.unknown_reward_kind", ("kind", kind)));
                    return;
            }
        }

        public static int NextLevelXp(int xp)
        {
            int level = 1; double req = 25;
            while (xp >= req) { level++; req *= (level - 1) % 3 == 0 ? 2.5 : 2.0; }
            return (int)Math.Ceiling(req);
        }

        static (string Effect, int Power) RollPassive(string effect, bool greater)
        {
            var keys = PassiveRange.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            string eff = effect != null && PassiveRange.ContainsKey(effect) ? effect : keys[W.rnd.Next(keys.Count)];
            var (lo, hi) = PassiveRange[eff];
            int p = greater ? (int)Math.Round(hi * GreaterScale) : W.rnd.Next(lo, hi + 1);
            return (eff, Math.Max(1, p));
        }

        public static Object ImbuedItem(string effect, bool greater, Block at, int n = 1)
        {
            bool weapon = W.rnd.Next(3) != 0;
            string type = weapon ? Lightrealm.Realms.CharacterCreator.StartingWeapons[W.rnd.Next(Lightrealm.Realms.CharacterCreator.StartingWeapons.Length)] : (W.rnd.Next(2) == 0 ? "helmet" : "chestplate");
            // playtest 12-09: a journey's prize is a named artifact of good metal, not a plain copper spear
            var metal = W.GetRandomMaterialByStrength(W.Metals, 6) ?? W.GetRandomMaterialByStrength(W.Metals, 4) ?? W.GetRandomMaterialByStrength(W.Metals, 3);
            var item = new Object(null, type, new EntityList<Material> { metal }, null);
            item.Imbuements.Clear();
            var (eff, power) = RollPassive(effect, greater);
            for (int i = 0; i < Math.Max(1, n); i++) item.Imbuements.Add(new Imbuement(false, "always", eff, 0, power, item));
            item.Name = Naming.Unique(W, Naming.Kind.Item, item, W.rnd);
            item.UpdateNames(true, null, true);
            return item;
        }
    }

    public static class JourneyActs
    {
        public static readonly Dictionary<string, string> How = new Dictionary<string, string>
        {
            ["perform_composition"] = "perform", ["write_about_topic"] = "write", ["tame_creature"] = "tame", ["claim_structure"] = "claim",
            ["become_shadow"] = "shadow", ["throw_item_at"] = "throw", ["recall_information"] = "recall", ["cast_spell"] = "cast",
            ["give_item"] = "give", ["let_go"] = "let_go", ["raze"] = "raze",
        };
        static readonly HashSet<string> Skip = new HashSet<string> { "greet", "free", "read_object", "examine", "tie_up", "move", "walk", "run", "wait", "rest", "look" };

        [ThreadStatic] static Architect _by; [ThreadStatic] static string _cmd; [ThreadStatic] static List<Entity> _subjects;

        // RunCommandInner, past the gates: this command will run here now
        public static void Pending(Architect by, string cmd, List<Entity> subjects) { _by = by; _cmd = cmd; _subjects = subjects; }

        // RunCommand, after it ran
        public static void Flush(Architect by, string cmd)
        {
            if (_by == null || _by != by || _cmd != cmd)
            {
                return;
            }
            var subjects = _subjects; _by = null; _cmd = null; _subjects = null;
            try { Heard(by, cmd, subjects); } catch (Exception e) { WorldWatch.Note((Loc.En("journey_kit.journeyacts") + " ") + e.Message); }
        }

        public static void Heard(Architect by, string cmd, List<Entity> subjects)
        {
            var w = Game1.GameWorld;
            if (w?.AllQuests == null || by == null || string.IsNullOrEmpty(cmd) || Skip.Contains(cmd))
            {
                return;
            }
            if (w.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(by) != true)
            {
                return;
            }
            string how = How.TryGetValue(cmd, out var h) ? h : cmd;
            var about = new List<Entity>();
            if (subjects != null)
            {
                about.AddRange(subjects.Where(s => s != null && s.ID != 0));
            }
            about.Add(by.Room); about.Add(by.Room?.Structure); about.Add(by.Block); about.Add(by.District); about.Add(by.Location);
            if (how == "perform")
            {
                about.AddRange(by.Room != null ? by.Room.Architects : by.Block?.Architects ?? new EntityList<Architect>());
            }
            if (how == "climb" && subjects?.FirstOrDefault() is Structure climbed)
            {
                about.Add(climbed.Block?.District?.Location);
            }
            QuestRuntime.Acted(by, how, about.Where(e => e != null).ToArray());
        }
    }
}
