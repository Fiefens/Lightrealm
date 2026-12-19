using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lightrealm.Net;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightrealm.Realms
{
    public static class RealmwalkerNet
    {
        static World W => Game1.GameWorld;
        public static bool InCampaignSession => Multiplayer.Active && W?.Campaign != null;

        static readonly JsonSerializerSettings Safe = new()
        {
            TypeNameHandling = TypeNameHandling.None,
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            MaxDepth = 32,
        };

        // lobby

        public static void HostCampaign(Campaign draft)
        {
            if (draft.Realms.Count == 0)
            {
                throw new InvalidOperationException(Loc.En("realmwalker_net.choose_a_realm_first"));
            }
            draft.Multiplayer = true;
            var bp = Realmwalker.LoadForPlay(draft.Realms[0]);
            Realmwalker.CheckFirstRealm(bp);
            Game1.PrepareNewGame();
            Realmwalker.BuildFirstRealm(draft, 0, bp);
            Multiplayer.HostSession(RealmPackage.ToJson(bp, indented: false), CampaignJson(draft));
            Game1.SwitchState("mplobby", true);
        }

        static string CampaignJson(Campaign c) => JsonConvert.SerializeObject(new CampaignHeader
        {
            Id = c.Id, GameVersion = c.GameVersion, Mode = c.Mode, Realms = c.Realms, Current = c.Current,
        }, Safe);

        // the part of a campaign a joiner gets in the lobby (no characters yet)
        sealed class CampaignHeader
        {
            public string Id, GameVersion; public CampaignMode Mode; public List<CampaignRealm> Realms; public int Current;
        }

        public static void BuildFromHost(MpWorldSettings s)
        {
            try
            {
                var bp = RealmPackage.Parse(s.Realm);       // untrusted input: the full schema checks run
                var h = JsonConvert.DeserializeObject<CampaignHeader>(s.Campaign ?? "{}", Safe) ?? new CampaignHeader();
                if (h.GameVersion != Game1.Version)
                {
                    throw new RealmFormatException($"The host's campaign is for game version {h.GameVersion}; this is {Game1.Version}.");
                }
                var c = new Campaign { Id = h.Id ?? Guid.NewGuid().ToString("N"), Mode = h.Mode, Multiplayer = true, Realms = h.Realms ?? new() };
                int index = Math.Clamp(h.Current, 0, Math.Max(0, c.Realms.Count - 1));
                if (c.Realms.Count == 0)
                {
                    c.Realms.Add(CampaignRealm.From(bp));
                }
                Cache(bp);
                Multiplayer.SetStatus(Loc.En("realmwalker_net.building_the_realm", ("bp", bp.Name)));
                Game1.PrepareNewGame(keepSession: true);
                Realmwalker.BuildFirstRealm(c, index, bp);
                Multiplayer.WorldBuilt();
            }
            catch (Exception ex)
            {
                Multiplayer.Leave();
                Multiplayer.SetStatus((Loc.En("realmwalker_net.couldn_t_build_the_host_s") + " ") + ex.Message, true);
                Game1.SwitchState("joingame", true);
            }
        }

        public static void Cache(RealmBlueprint bp)
        {
            try
            {
                string dir = Path.Combine(RealmLibrary.DataFolder, "cache", "received");
                Directory.CreateDirectory(dir);
                string safeId = new string((bp.Id ?? "realm").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
                RealmPackage.Save(bp, Path.Combine(dir, $"{safeId}-v{bp.Version}.json"));
            }
            catch { /* a full disk only loses the cache */ }
        }

        // character creation

        static readonly Dictionary<int, CharacterSpec> _specs = new();
        static readonly HashSet<int> _ready = new();
        public static bool MyLocked, MyReady;
        public static string LastRefusal = "";

        public static void Begin()
        {
            _specs.Clear(); _ready.Clear(); MyLocked = MyReady = false; LastRefusal = "";
            Multiplayer.Phase = "rwchars";
            foreach (var p in Multiplayer.Players) { p.PrefsLocked = false; p.StatsLocked = false; }
            RealmwalkerScreens.OpenMultiplayerCreator();
        }

        public sealed class PlayerSpec { public int Player; public CharacterSpec Spec; public bool Scaling; public bool Console; public bool Timeline; public int TimelineCap; }

        // this player locks in their character
        public static void LockSpec(CharacterSpec spec)
        {
            if (MyLocked)
            {
                return;
            }
            var problems = CharacterCreator.Validate(spec);
            if (problems.Count > 0)
            {
                LastRefusal = string.Join(" ", problems);
                return;
            }
            MyLocked = true; LastRefusal = "";
            if (Multiplayer.IsHost)
            {
                HostSpec(Multiplayer.Me, spec);
            }
            else
            {
                Multiplayer.ToHost(NetMsg.Make("rwspec", spec));
            }
        }

        static void HostSpec(MpPlayer from, CharacterSpec spec)
        {
            if (from == null || Multiplayer.Phase != "rwchars")
            {
                return;
            }
            spec.Player = from.Name;                         // never trust who a spec says it is for
            var problems = CharacterCreator.Validate(spec);
            string name = (spec.Name ?? "").Trim();
            if (name.Length > 0 && _specs.Any(kv => kv.Key != from.Id && string.Equals((kv.Value.Name ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add(Loc.En("realmwalker_net.another_player_already_named_their_character", ("name", name)));
            }
            if (problems.Count > 0)
            {
                Refuse(from, string.Join(" ", problems));
                return;
            }
            _specs[from.Id] = spec;
            from.PrefsLocked = true;
            Multiplayer.SendPlayers();
            if (Multiplayer.Players.All(p => _specs.ContainsKey(p.Id)))
            {
                MultiplayerGame.Submit("rwbegin", 0, RealmwalkerScreens.Creator,
                    Multiplayer.Players.OrderBy(p => p.Id).Select(p => new PlayerSpec { Player = p.Id, Spec = _specs[p.Id], Scaling = Multiplayer.EnemyScaling, Console = Multiplayer.ConsoleOn, Timeline = Multiplayer.TimelineMode, TimelineCap = Multiplayer.TimelineCapSeconds * 10 }).ToList());
            }
        }

        static void Refuse(MpPlayer p, string why)
        {
            if (p.Id == Multiplayer.LocalId)
            {
                MyLocked = false;
                LastRefusal = why;
                return;
            }
            Multiplayer.ToPlayer(p, NetMsg.Make("rwrefuse", new { Text = why }));
        }

        public static void Dress(Architect own, string type, bool wear, string dye)
        {
            if (own == null || MyReady)
            {
                return;
            }
            MultiplayerGame.Submit("rwdress", own.ID, RealmwalkerScreens.Outfit, new { Type = type, Wear = wear, Dye = dye ?? "none" });
        }

        public static void Ready()
        {
            if (MyReady)
            {
                return;
            }
            MyReady = true;
            if (Multiplayer.IsHost)
            {
                HostReady(Multiplayer.Me);
            }
            else
            {
                Multiplayer.ToHost(NetMsg.Make("rwready"));
            }
        }

        static void HostReady(MpPlayer from)
        {
            if (from == null || Multiplayer.Phase != "rwoutfit")
            {
                return;
            }
            _ready.Add(from.Id);
            from.StatsLocked = true;
            Multiplayer.SendPlayers();
            if (Multiplayer.Players.All(p => _ready.Contains(p.Id)))
            {
                MultiplayerGame.Submit("rwenter", 0, RealmwalkerScreens.Outfit);
            }
        }

        // in a realm

        public static void StepOut(Architect a)
        {
            if (a == null)
            {
                return;
            }
            MultiplayerGame.Submit("rwstepout", a.ID, Game1.GameState, new { Id = a.ID });
        }

        // Host: a player dropped out of a running campaign
        public static void HostDropped(MpPlayer p) =>
            MultiplayerGame.Submit("rwfreeze", 0, Game1.GameState, new { Player = p.Name });

        public static void HostRejoined(MpPlayer p)
        {
            if (Realmwalker.IsFrozenPlayer(p.Name))
            {
                MultiplayerGame.Submit("rwunfreeze", 0, Game1.GameState, new { Player = p.Name });
            }
        }

        // between realms

        public static void SubmitTravel(CampaignRealm next)
        {
            var c = Realmwalker.C;
            var bp = Realmwalker.LoadForPlay(next);
            var levels = Realmwalker.PartyLevels(c, W);
            var ok = RealmRules.Check(bp.Level, bp.GameVersion, true, levels);
            if (ok != Eligibility.Ok)
            {
                throw new RealmBuildException(RealmRules.Explain(ok, bp.Level, RealmRules.HighestPlayableLevel(levels)));
            }
            var realms = c.Realms.ToList();
            int index = realms.IndexOf(next);
            if (index < 0)
            {
                realms.Add(next);
                index = realms.Count - 1;
            }
            MultiplayerGame.Submit("rwtravel", 0, Game1.GameState, new TravelData
            {
                Json = RealmPackage.ToJson(bp, indented: false), Index = index, Realms = realms,
                TakingPart = c.Characters.Where(x => x.TakingPart).Select(x => x.Name).ToList(),
            });
        }

        public sealed class TravelData { public string Json; public int Index; public List<CampaignRealm> Realms; public List<string> TakingPart; }

        // applying (every copy, in order)

        static readonly HashSet<string> Kinds = new() { "rwbegin", "rwdress", "rwenter", "rwstepout", "rwfreeze", "rwunfreeze", "rwtravel", "rwtest", "rwchoice" };
        public static bool Handles(string kind) => Kinds.Contains(kind);

        static bool NoSwitch => string.IsNullOrEmpty(Game1.StateToSwitchTo);

        public static bool CanApply(MultiplayerGame.NetAction a)
        {
            string st = Game1.GameState;
            switch (a.Kind)
            {
                case "rwbegin": return st == RealmwalkerScreens.Creator && NoSwitch;
                case "rwdress": case "rwenter": return st == RealmwalkerScreens.Outfit && NoSwitch;
                case "rwtravel": return (st == Realmwalker.StateRealmEnd || st == RealmwalkerScreens.Browser) && NoSwitch;
                default:
                    // in-game: at a point where every copy is waiting (like group travel), or between realms
                    if ((st == Realmwalker.StateRealmEnd || st == RealmwalkerScreens.Browser || st == Realmwalker.StateCampaignOver) && NoSwitch)
                    {
                        return true;
                    }
                    return TurnActions.AtWaitPoint;
            }
        }

        public static void Apply(MultiplayerGame.NetAction a)
        {
            var w = W;
            var c = w?.Campaign;
            switch (a.Kind)
            {
                case "rwbegin":
                {
                    var list = a.Data.ToObject<List<PlayerSpec>>();
                    var party = Realmwalker.MakeCharacters(c, list.Select(x => x.Spec).ToList());
                    for (int i = 0; i < party.Count; i++)
                    {
                        MultiplayerGame.SetOwner(party[i], list[i].Player);
                        var mp = Multiplayer.Player(list[i].Player);
                        if (mp != null)
                        {
                            mp.ArchitectId = party[i].ID;
                        }
                    }
                    Realmwalker.SetUpPartyAtGateway(party);
                    EnemyScaling.Begin(w, list.Count, list.Count > 0 && list[0].Scaling);
                    ConsoleCommands.Begin(w, list.Count > 0 && list[0].Console);
                    Timeline.Begin(list.Count > 0 && list[0].Timeline, list.Count > 0 ? list[0].TimelineCap : 0);
                    Game1.TheChosenOne = MultiplayerGame.OwnCharacter() ?? party[0];
                    Multiplayer.Phase = "rwoutfit";
                    foreach (var p in Multiplayer.Players) p.StatsLocked = false;
                    _ready.Clear(); MyReady = false;
                    Game1.SwitchState(RealmwalkerScreens.Outfit, true);
                    MultiplayerGame.ReportPrint(a.Seq);
                    break;
                }
                case "rwdress":
                {
                    var who = Entity.EntityGetOrNull<Architect>(a.Actor);
                    if (who == null || MultiplayerGame.OwnerOf(who) != a.Player)
                    {
                        break; // only your own character
                    }
                    CharacterCreator.SetClothing(W, who, (string)a.Data["Type"], (bool)a.Data["Wear"], (string)a.Data["Dye"]);
                    MultiplayerGame.ReportPrint(a.Seq);
                    break;
                }
                case "rwenter":
                    Multiplayer.Phase = "game";
                    foreach (var p in Multiplayer.Players) { p.PrefsLocked = false; p.StatsLocked = false; }
                    Realmwalker.EnterPlayNow();
                    MultiplayerGame.ReportPrint(a.Seq);
                    break;
                case "rwstepout":
                {
                    var who = Entity.EntityGetOrNull<Architect>((int)a.Data["Id"]);
                    if (who == null)
                    {
                        break;
                    }
                    if (MultiplayerGame.OwnerOf(who) != a.Player && a.Player != 0)
                    {
                        break; // your own character (the host may help)
                    }
                    Realmwalker.LeaveGateway(who);
                    TurnActions.PrintAtNextWait(a.Seq);
                    break;
                }
                case "rwfreeze":
                    Realmwalker.Freeze((string)a.Data["Player"]);
                    PrintAfter(a);
                    break;
                case "rwunfreeze":
                    Realmwalker.Unfreeze((string)a.Data["Player"]);
                    PrintAfter(a);
                    break;
                case "rwtravel":
                {
                    var t = a.Data.ToObject<TravelData>();
                    var bp = RealmPackage.Parse(t.Json);
                    if (!Multiplayer.IsHost)
                    {
                        Cache(bp);
                    }
                    // who plays whom, by character
                    var owners = c.Characters.ToDictionary(x => x.Name, x => MultiplayerGame.OwnerOf(Realmwalker.Get(x)));
                    c.Realms = t.Realms ?? c.Realms;
                    Realmwalker.SetTakingPart(t.TakingPart ?? c.Characters.Select(x => x.Name));
                    GroupTravel.Reset();
                    TurnActions.Reset();
                    Realmwalker.TravelTo(c.Realms[t.Index], bp);
                    foreach (var cc in c.Characters)
                    {
                        var arch = Realmwalker.Get(cc);
                        if (arch == null || !owners.TryGetValue(cc.Name, out int owner) || owner < 0)
                        {
                            continue;
                        }
                        MultiplayerGame.SetOwner(arch, owner);
                        var mp = Multiplayer.Player(owner);
                        if (mp != null)
                        {
                            mp.ArchitectId = arch.ID;
                        }
                    }
                    var mine = MultiplayerGame.OwnCharacter();
                    if (mine != null)
                    {
                        Game1.TheChosenOne = mine;
                        foreach (var x in W.GamePlayerAssociation.ActiveParty.Architects) { x.ReferredToNames.Remove("myself"); x.ReferredToNames.Remove("me"); }
                        mine.AddReferredToName("myself"); mine.AddReferredToName("me");
                    }
                    MultiplayerGame.ReportPrint(a.Seq);
                    break;
                }
                case "rwchoice":
                {
                    var who = Entity.EntityGetOrNull<Architect>(a.Actor);
                    if (who == null || MultiplayerGame.OwnerOf(who) != a.Player)
                    {
                        break;
                    }
                    RealmRuntime.ApplyChoice(a.Actor, (int)a.Data["Speaker"], (string)a.Data[Loc.En("realm_creator.dialogue")], (string)a.Data[Loc.En("realm_creator.node")], (int)a.Data["Choice"]);
                    PrintAfter(a);
                    break;
                }
                case "rwtest":
                    // test harnesses only: a named change made on every copy at the same point
                    if (TestOps.TryGetValue((string)a.Data["What"] ?? "", out var op))
                    {
                        op(a);
                    }
                    PrintAfter(a);
                    break;
            }
        }

        static void PrintAfter(MultiplayerGame.NetAction a)
        {
            if (TurnActions.AtWaitPoint)
            {
                TurnActions.PrintAtNextWait(a.Seq);
            }
            else
            {
                MultiplayerGame.ReportPrint(a.Seq);
            }
        }

        public static readonly Dictionary<string, Action<MultiplayerGame.NetAction>> TestOps = new();

        // messages

        public static bool HostHandle(NetMsg m, MpPlayer from)
        {
            switch (m.Type)
            {
                case "rwspec": HostSpec(from, m.Get<CharacterSpec>() ?? new CharacterSpec()); return true;
                case "rwready": HostReady(from); return true;
            }
            return false;
        }

        public static bool ClientHandle(NetMsg m)
        {
            switch (m.Type)
            {
                case "rwrefuse":
                    MyLocked = false;
                    LastRefusal = (string)m.Body?["Text"] ?? Loc.En("realmwalker_net.the_host_refused_that_character");
                    return true;
            }
            return false;
        }

        // banner

        public static string Banner()
        {
            switch (Multiplayer.Phase)
            {
                case "rwchars":
                    return MyLocked ? (Loc.En("realmwalker_net.waiting_for") + " ") + Names(Multiplayer.Players.Where(p => !p.PrefsLocked)) + (" " + Loc.En("realmwalker_net.to_lock_in_their_characters")) : Loc.En("realmwalker_net.make_your_character_then_lock_in");
                case "rwoutfit":
                    return MyReady ? (Loc.En("realmwalker_net.waiting_for") + " ") + Names(Multiplayer.Players.Where(p => !p.StatsLocked)) : Loc.En("realmwalker_net.choose_your_outfit_then_ready");
            }
            if (Game1.GameState == Realmwalker.StateRealmEnd && !Multiplayer.IsHost)
            {
                return Loc.En("realmwalker_net.the_host_chooses_the_next_realm");
            }
            return null;
        }

        static string Names(IEnumerable<MpPlayer> ps) { var l = ps.Select(p => p.Name).ToList(); return l.Count == 0 ? "everyone" : string.Join(", ", l); }
    }
}
