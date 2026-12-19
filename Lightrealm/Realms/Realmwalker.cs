using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm.Realms
{
    public static class Realmwalker
    {
        static World W => Game1.GameWorld;
        public static Campaign C => W?.Campaign;
        public static bool Active => C != null && !C.Over;

        // Game states the Realmwalker screens own
        public const string StateRealmEnd = "realmwalkerend", StateCampaignOver = "realmwalkerover";

        // Last problem starting or entering a realm, for the screens to show
        public static string LastError;

        public static Architect Get(CampaignCharacter c) =>
            W != null && W.EntityLedger.TryGetValue(c.EntityId, out var e) ? e as Architect : null;

        static Location Gateway(World w) => (Location)w.EntityLedger[w.Realm.GatewayLocationId];

        // starting

        public static RealmBlueprint LoadForPlay(CampaignRealm r)
        {
            var entry = RealmLibrary.Find(r.RealmId) ?? throw new RealmBuildException(RealmRules.Explain(Eligibility.Removed, r.Level, 0));
            var bp = entry.Load();
            r.Version = bp.Version; r.ContentHash = RealmPackage.ContentHash(bp); r.Level = bp.Level; r.Name = bp.Name; r.GameVersion = bp.GameVersion;
            return bp;
        }

        public static Eligibility CheckEntry(Campaign c, CampaignRealm r, IEnumerable<int> levels)
        {
            var e = RealmLibrary.Find(r.RealmId);
            return RealmRules.Check(e?.Level ?? r.Level, e?.GameVersion ?? r.GameVersion, e != null, levels);
        }

        public static void Start(Campaign c, CampaignRealm first, IList<CharacterSpec> specs, bool enterPlay = true)
        {
            if (specs.Count == 0)
            {
                throw new ArgumentException(Loc.En("realmwalker.a_campaign_needs_at_least_one"));
            }
            int index = c.Realms.IndexOf(first);
            if (index < 0)
            {
                c.Realms.Add(first);
                index = c.Realms.Count - 1;
            }
            var bp = LoadForPlay(first);
            CheckFirstRealm(bp);
            Game1.PrepareNewGame(keepSession: c.Multiplayer);
            BuildFirstRealm(c, index, bp);
            var party = MakeCharacters(c, specs);
            SetUpParty(W, party, Gateway(W), null);
            if (enterPlay)
            {
                EnterPlay();
            }
        }

        // A new party is level 1: the first realm can't be above that
        public static void CheckFirstRealm(RealmBlueprint bp)
        {
            if (RealmRules.Check(bp.Level, bp.GameVersion, true, new[] { 1 }) != Eligibility.Ok && bp.Level > 1)
            {
                throw new RealmBuildException($"A new party is level 1, so it can't start in a level {bp.Level} realm.");
            }
        }

        public static World BuildFirstRealm(Campaign c, int index, RealmBlueprint bp)
        {
            var w = RealmBuilder.Build(bp);
            w.Name = ((Loc.En("realmwalker.the_continent_of_realmwalk") + " ") + c.Id.Substring(0, 8));
            w.Campaign = c;
            c.Current = index;
            c.Realms[index].State = CampaignRealmState.Playing;
            return w;
        }

        public static List<Architect> MakeCharacters(Campaign c, IList<CharacterSpec> specs)
        {
            var gate = Gateway(W);
            var district = gate.Districts[0];
            var block = district.DistrictMap[3 + 3 * 7];
            var party = new List<Architect>();
            foreach (var s in specs)
            {
                var a = CharacterCreator.Create(W, s, gate, district, block);
                c.Characters.Add(new CampaignCharacter { EntityId = a.ID, Name = a.Name, Player = s.Player ?? "" });
                party.Add(a);
            }
            return party;
        }

        public static void SetUpPartyAtGateway(List<Architect> party) => SetUpParty(W, party, Gateway(W), null);

        // After the outfit screen: into the first realm
        public static void EnterPlayNow() => EnterPlay();

        static void SetUpParty(World w, List<Architect> party, Location gate, string partyName)
        {
            var district = gate.Districts[0];
            foreach (var a in party)
            {
                a.Location = gate; a.District = district; a.Block = district.DistrictMap[3 + 3 * 7];
                a.Room = null;
            }
            // FirstAssoc false
            w.GamePlayerAssociation = new Association(new EntityList<Architect>(party), "adventurer", party[0], gate, false);
            foreach (var a in party)
            {
                if (!w.GamePlayerAssociation.Associates.Contains(a))
                {
                    w.GamePlayerAssociation.Associates.Add(a);
                }
                a.Group = w.GamePlayerAssociation.ActiveParty;
            }
            if (!string.IsNullOrEmpty(partyName))
            {
                w.GamePlayerAssociation.ActiveParty.Name = partyName;
            }
            var p = w.GamePlayerAssociation.ActiveParty;
            p.MapCursorX = gate.X; p.MapCursorZ = gate.Z; p.MapCursorDistrict = 0;
            w.GameMode = "chronicle";
            Game1.TheChosenOne = party[0];
            Game1.MostRecentPartyTurnArchitect = party[0];
        }

        static void EnterPlay()
        {
            var me = Multiplayer.Active ? (MultiplayerGame.OwnCharacter() ?? Game1.MostRecentPartyTurnArchitect) : Game1.MostRecentPartyTurnArchitect;
            Game1.TheChosenOne = me;
            foreach (var a in W.GamePlayerAssociation.ActiveParty.Architects) { a.ReferredToNames.Remove("myself"); a.ReferredToNames.Remove("me"); }
            me.AddReferredToName("myself");
            me.AddReferredToName("me");
            W.RevealNearbyTiles(Gateway(W).X, Gateway(W).Z, 3, true);
            Game1.UpdateTravelButtons();
            W.LocationsSinceAutosave = 0;
            if (Autosave.EveryNLocations > 0 && !SkipAutosaveForTests)
            {
                Game1.SwitchState("savinggame", true);
                Game1.StateToSwitchToAfterSave = "travelmenu";
                Game1.DontSaveGameBecauseWeJustDid = true;
            }
            else
            {
                Game1.SwitchState("travelmenu", true);
            }
        }

        // tests that drive the campaign headlessly skip the save on realm entry
        public static bool SkipAutosaveForTests;

        // levels

        public static void OnLevelUp(Architect a)
        {
            var c = C;
            if (c?.CurrentRealm == null || c.Character(a) == null)
            {
                return;
            }
            if (!c.CurrentRealm.LevelledUp.Contains(a.Name))
            {
                c.CurrentRealm.LevelledUp.Add(a.Name);
            }
        }

        public static bool CanEnterGateway(Architect a)
        {
            var cc = C?.Character(a);
            return cc != null && !cc.InGateway && (Active && a?.Location != null && W.Realm != null && a.Location.ID == W.Realm.GatewayLocationId && a.Room == null) && a.IsAlive && a.UnconsciousCycles == 0 && !C.RealmEndPending;
        }

        public static void EnterGateway(Architect a)
        {
            if (!CanEnterGateway(a))
            {
                return;
            }
            var cc = C.Character(a);
            cc.InGateway = true;
            // Off the map
            a.Block?.Architects.Remove(a);
            a.Room?.Architects.Remove(a);
            a.TargetArchitect = null; a.CombatCycles = 0;
            a.CooldownCycles = Math.Max(a.CooldownCycles, 5);
            if (W.GamePlayerAssociation != null)
            {
                a.AnnounceToParty(Loc.S("realmwalker.steps_into_the_gateway", ("name", a.Name)), Color.Gold, new EntityList<Entity> { a });
            }
            CheckRealmEnd();
        }

        public static IEnumerable<Architect> Waiting() =>
            C == null ? Enumerable.Empty<Architect>() : C.Characters.Where(x => x.InGateway).Select(Get).Where(a => a != null);

        public static void LeaveGateway(Architect a)
        {
            var cc = C?.Character(a);
            if (cc == null || !cc.InGateway || C.RealmEndPending || C.BetweenRealms)
            {
                return;
            }
            cc.InGateway = false;
            a.CooldownCycles = 0;
            var gate = Gateway(W);
            var block = gate.Districts[0].DistrictMap[3 + 3 * 7];
            a.Location = gate; a.District = gate.Districts[0]; a.Block = block; a.Room = null;
            if (!block.Architects.Contains(a))
            {
                block.Architects.Add(a);
            }
            if (gate.Districts[0].IsLoaded && !Game1.LoadedArchitects.Contains(a))
            {
                Game1.LoadedArchitects.Add(a);
            }
            if (!Game1.LoadedArchitects.Contains(a) && Game1.LoadedArchitects.Any(x => x.District == gate.Districts[0]))
            {
                Game1.LoadedArchitects.Add(a);
            }
            a.AnnounceToParty(Loc.S("realmwalker.steps_back_out_of_the_gateway", ("name", a.Name)), Color.Gold, new EntityList<Entity> { a });
        }

        public static bool StopForRealmEnd()
        {
            var c = C;
            if (c == null || c.Over)
            {
                return false;
            }
            if (c.BetweenRealms)
            {
                return true;
            }
            if (!c.RealmEndPending && c.Characters.Any(x => x.InGateway))
            {
                CheckRealmEnd();
            }
            if (!c.RealmEndPending)
            {
                return false;
            }
            EndRealm();
            Game1.SwitchState(StateRealmEnd, true);
            return true;
        }

        static void CheckRealmEnd()
        {
            var present = C.Characters.Where(x => x.State == CampaignCharacterState.Active && x.TakingPart)
                                      .Select(x => (x, a: Get(x))).Where(t => t.a != null && t.a.IsAlive).ToList();
            var conscious = present.Where(t => !t.x.Frozen && t.a.UnconsciousCycles == 0).ToList();
            if (conscious.Count > 0 && conscious.All(t => t.x.InGateway))
            {
                C.RealmEndPending = true;
            }
        }

        // frozen (disconnected) characters

        public static void Freeze(string player)
        {
            if (C == null)
            {
                return;
            }
            foreach (var cc in C.Characters.Where(x => x.Player == player && x.State != CampaignCharacterState.Dead))
            {
                cc.Frozen = true;
                var a = Get(cc);
                if (a != null)
                {
                    HoldFrozen(a);
                }
            }
            // the one who dropped may have been the last conscious character outside the gateway
            if (!C.RealmEndPending && !C.BetweenRealms && C.Characters.Any(x => x.InGateway))
            {
                CheckRealmEnd();
            }
        }

        public static bool IsFrozenPlayer(string player) => C != null && C.Characters.Any(x => x.Player == player && x.Frozen);

        public static void Unfreeze(string player)
        {
            if (C == null)
            {
                return;
            }
            foreach (var cc in C.Characters.Where(x => x.Player == player && x.Frozen))
            {
                cc.Frozen = false;
                var a = Get(cc);
                if (a != null && a.IsAlive)
                {
                    a.UnconsciousCycles = 0;
                }
            }
        }

        public static void HoldFrozen(Architect a)
        {
            var c = C;
            if (c == null)
            {
                return;
            }
            var cc = c.Character(a);
            if (cc == null)
            {
                return;
            }
            if (cc.InGateway)
            {
                // waiting in the gateway: no turns, and never back on the map until they step out
                a.CooldownCycles = Math.Max(a.CooldownCycles, 5);
                a.Block?.Architects.Remove(a);
                a.Room?.Architects.Remove(a);
            }
            // knocked out
            if (a.UnconsciousCycles > 0)
            {
                a.CooldownCycles = Math.Max(a.CooldownCycles, 2);
            }
            if (!cc.Frozen)
            {
                return;
            }
            a.Energy = 10;
            a.Bleeding = 0;
            a.Pain = 0;
            a.UnconsciousCycles = Math.Max(a.UnconsciousCycles, 10);
            // and out of the turn order
            a.CooldownCycles = Math.Max(a.CooldownCycles, 5);
        }

        // every frame

        static readonly HashSet<string> SafeStates = new() { "partyturn", "travelmenu" };

        public static void Poll()
        {
            var c = C;
            if (c == null)
            {
                return;
            }
            // a loaded save
            if (c.Over)
            {
                if (SafeStates.Contains(Game1.GameState))
                {
                    Game1.SwitchState(StateCampaignOver, false);
                }
                return;
            }
            if (c.BetweenRealms && Game1.GameState == "travelmenu" && string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                Game1.SwitchState(StateRealmEnd, false);
                return;
            }

            foreach (var cc in c.Characters.Where(x => x.State != CampaignCharacterState.Dead))
            {
                var a = Get(cc);
                if (a == null || a.IsAlive)
                {
                    continue;
                }
                cc.State = CampaignCharacterState.Dead;
                c.Over = true;
                c.OverReason = Loc.En("realmwalker.died_in", ("cc", cc.Name), ("currentRealm", c.CurrentRealm?.Name ?? Loc.En("realmwalker.a_realm")));
            }
            if (c.Over)
            {
                // saved at once, so reloading the last autosave can't undo a death
                if (!SkipAutosaveForTests)
                {
                    Game1.SaveGame(W, false);
                }
                if (Game1.GameState != "dead")
                {
                    Game1.SwitchState(StateCampaignOver, false);
                }
                return;
            }

            // someone waiting in the gateway
            if (!c.RealmEndPending && !c.BetweenRealms && c.Characters.Any(x => x.InGateway))
            {
                CheckRealmEnd();
            }

            if (c.RealmEndPending && SafeStates.Contains(Game1.GameState) && Game1.CommandBuilderStage == "none")
            {
                EndRealm();
                Game1.SwitchState(StateRealmEnd, false);
            }
        }

        public static void EndRealm()
        {
            var c = C;
            c.RealmEndPending = false;
            var r = c.CurrentRealm;
            if (r != null)
            {
                r.State = r.LevelledUp.Count > 0 ? CampaignRealmState.Completed : CampaignRealmState.LeftEarly;
                if (r.State == CampaignRealmState.Completed)
                {
                    c.RealmsCompleted++;
                }
            }
            foreach (var cc in c.Characters.Where(x => x.State == CampaignCharacterState.Active && x.TakingPart && !x.InGateway))
                cc.State = CampaignCharacterState.Abandoned;
            c.BetweenRealms = true;
        }

        // the next realm

        public static int LimitCarried(Architect a, int limit)
        {
            int dropped = 0;
            while (a.Inventory.Count() > limit) { a.Inventory.RemoveAt(a.Inventory.Count() - 1); dropped++; }
            if (dropped > 0 && W?.GamePlayerAssociation != null)
            {
                a.AnnounceToParty(Loc.S("realmwalker.leaves_item_behind_this_campaign_s", ("name", a.Name), (Loc.En("command_processor.dropped"), dropped), ("choice", (dropped == 1 ? "" : "s")), ("limit", limit)), Color.Gold, new EntityList<Entity> { a });
            }
            return dropped;
        }

        // Levels of the living characters who will take part
        public static List<int> PartyLevels(Campaign c, World w) =>
            c.Characters.Where(x => x.State != CampaignCharacterState.Dead && x.TakingPart)
                        .Select(x => w.EntityLedger.TryGetValue(x.EntityId, out var e) && e is Architect a ? a.Level : 1).ToList();

        public static void TravelTo(CampaignRealm next) => TravelTo(next, LoadForPlay(next));

        public static void TravelTo(CampaignRealm next, RealmBlueprint bp)
        {
            var c = C ?? throw new InvalidOperationException(Loc.En("realmwalker.no_campaign"));
            var old = W;
            var levels = PartyLevels(c, old);
            next.Version = bp.Version; next.ContentHash = RealmPackage.ContentHash(bp); next.Level = bp.Level; next.Name = bp.Name; next.GameVersion = bp.GameVersion;
            var ok = RealmRules.Check(bp.Level, bp.GameVersion, true, levels);
            if (ok != Eligibility.Ok)
            {
                throw new RealmBuildException(RealmRules.Explain(ok, bp.Level, RealmRules.HighestPlayableLevel(levels)));
            }

            int index = c.Realms.IndexOf(next);
            if (index < 0)
            {
                c.Realms.Add(next);
                index = c.Realms.Count - 1;
            }

            var living = c.Characters.Where(x => x.State != CampaignCharacterState.Dead)
                                     .Select(x => (x, a: old.EntityLedger.TryGetValue(x.EntityId, out var e) ? e as Architect : null))
                                     .Where(t => t.a != null).ToList();
            string partyName = old.GamePlayerAssociation?.ActiveParty?.Name;
            int sinceSave = old.LocationsSinceAutosave;
            if (c.CarryLimit > 0)
            {
                foreach (var (_, a) in living) LimitCarried(a, c.CarryLimit);
            }

            Game1.PrepareNewGame(keepSession: c.Multiplayer);
            var w = RealmBuilder.Build(bp);
            w.Name = old.Name;
            var moved = CharacterTransplant.Move(old, w, living.Select(t => t.a).ToList());
            w.Campaign = c;
            w.LocationsSinceAutosave = sinceSave;
            c.Current = index;
            c.BetweenRealms = false;
            next.State = CampaignRealmState.Playing;

            var gate = Gateway(w);
            var party = new List<Architect>();
            foreach (var (cc, a) in living)
            {
                var copy = moved.Characters[a];
                cc.EntityId = copy.ID;
                if (!w.AllHistoricalArchitects.Contains(copy))
                {
                    w.AddHistorical(copy);
                }
                cc.InGateway = false;
                if (cc.State == CampaignCharacterState.Abandoned)
                {
                    cc.State = CampaignCharacterState.Active;
                }
                copy.Location = gate; copy.District = gate.Districts[0]; copy.Room = null;
                copy.CurrentlyMovingPlace = "none";
                if (cc.TakingPart)
                {
                    party.Add(copy);
                }
                else
                {
                    copy.Block = null; // sitting this one out: carried along, off the map
                }
            }
            if (party.Count == 0)
            {
                throw new InvalidOperationException(Loc.En("realmwalker.nobody_is_taking_part_in_the"));
            }
            SetUpParty(w, party, gate, partyName);
            EnemyScaling.FillUp(w);   // multiplayer scaling
            EnterPlay();
        }

        public static void SetTakingPart(IEnumerable<string> names)
        {
            var set = new HashSet<string>(names);
            foreach (var cc in C.Characters) cc.TakingPart = set.Contains(cc.Name);
        }
    }
}
