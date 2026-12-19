using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class Surrender
    {
        static readonly HashSet<string> ArmorTypes = new() { "helmet", "chestplate", "left gauntlet", "right gauntlet", "leggings", "left boot", "right boot", "shield" };

        static bool IsArmor(Object o) => o != null && (ArmorTypes.Contains(o.Type) || (o.IsWearable && o.Materials.FirstOrDefault()?.Type == "metal"));

        public static bool EarlyPlace(Location l) => l != null && (l.Type == "keep" || l.Type == "outpost" || Clearings.Is(l)
            || Game1.GameWorld.ProcgenStructures.Contains(l.Type));

        public static bool CalamitySworn(Architect a) => a != null && (a.IsCalamity || Game1.GameWorld.Calamity.Contains(a));

        public static double Threshold(Architect a) => a.QuickYield ? 0.8 : CalamitySworn(a) ? 0.12 : 0.33;   // (a clearing's mercenary gives up after a hit or two)

        public static double EnergyShare(Architect a) => a.MaxEnergy > 0 ? Math.Clamp((double)a.Energy / a.MaxEnergy, 0, 1) : 1;

        public static bool WouldConsider(Architect a)
        {
            var t = a.TargetArchitect;
            return a.IsAlive && a.CombatCycles > 0 && !Tutorial.Active && (a.Task == "killtarget" || a.Task == "disabletarget")
                && t != null && t.Block == a.Block && t.Room == a.Room && !a.ArchitectsWhoIAttemptedToSurrenderTo.Contains(t.ArchitectILookLike)
                && EnergyShare(a) < Threshold(a) && a.Brain?.Cornered != true;
        }

        // the chance (percent) that they offer to surrender to
        public static int OfferChance(Architect a, Architect foe)
        {
            double c = 35 + (foe?.Charisma ?? 0) * 5 - a.CourageValue * 4 - Math.Max(0, a.Level) * 2;
            if (CalamitySworn(a))
            {
                c *= 0.35;
            }
            if (a.QuickYield)
            {
                return 95;
            }
            return (int)Math.Clamp(Math.Round(c), 3, 90);
        }

        public static void MaybeOffer(Architect a)
        {
            if (!WouldConsider(a))
            {
                return;
            }
            var foe = a.TargetArchitect;
            a.ArchitectsWhoIAttemptedToSurrenderTo.Add(foe.ArchitectILookLike);
            if (Game1.GameWorld.rnd.Next(100) >= OfferChance(a, foe.ArchitectILookLike))
            {
                return;
            }
            bool talk = CommandProcessor.CanUnderstandEachOther(a, foe) && CommandProcessor.CanUnderstandEachOther(foe, a);
            bool toParty = Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(foe) == true;
            if (talk || toParty)
            {
                CommandProcessor.SendMessage("surrender", a, foe, new EntityList<Entity>(), Game1.GameWorld);
            }
        }

        public static int DemandChance(Architect demander, Architect target)
        {
            if (target.Brain?.Cornered == true)
            {
                return 0; // struck after yielding once: they won't trust it again
            }
            if (Tutorial.IsBandit(target) && Tutorial.Faltered)
            {
                return 100; // the tutorial's bandit: about done, they take the offer
            }
            double left = EnergyShare(target);
            double c = 5 + demander.Charisma * 5 + (1 - left) * 50 - target.CourageValue * 3 - target.Level * 2;
            if (CalamitySworn(target))
            {
                c = left < Threshold(target) ? c * 0.35 : 0;
            }
            return (int)Math.Clamp(Math.Round(c), 0, 95);
        }

        // they yield to
        public static void Yield(Architect loser, Architect victor)
        {
            if (loser == null || !loser.IsAlive)
            {
                return;
            }
            var floor = loser.Room != null ? loser.Room.Objects : loser.Block?.Objects;
            var dropped = new List<Object>();
            void Drop(Object o)
            {
                if (o == null || floor == null)
                {
                    return;
                }
                floor.Add(o); dropped.Add(o);
            }
            if (floor != null)
            {
                if (loser.MainHeldObject != null && !loser.BodyParts.Contains(loser.MainHeldObject))
                {
                    Drop(loser.MainHeldObject);
                    loser.MainHeldObject = null;
                }
                if (loser.OffHeldObject != null && !loser.BodyParts.Contains(loser.OffHeldObject))
                {
                    Drop(loser.OffHeldObject);
                    loser.OffHeldObject = null;
                }
                foreach (var w in loser.Inventory.Where(o => o != null && (o.IsWeapon || IsArmor(o))).ToList()) { loser.Inventory.Remove(w); Drop(w); }
                foreach (var c in loser.Clothing.Where(IsArmor).ToList()) { loser.Clothing.Remove(c); Drop(c); }
            }
            if (dropped.Count > 0)
            {
                loser.AnnounceToParty(Loc.S("surrender.throws_down", ("loser", Game1.Capitalize(loser.ReferredToNames[0])), ("choice", (dropped.Count == 1 ? Loc.S("surrender.their", ("type", dropped[0].Type)) : Loc.S("surrender.their_weapons_and_armor")))), Color.LightGreen, new EntityList<Entity>() { loser });
            }

            loser.TargetArchitect = null; loser.Task = ""; loser.CyclesLeftInTask = 0;
            if (victor != null)
            {
                victor.ArchitectsWhoSurrenderedToMe.Add(loser);
                loser.ArchitectsWhoISurrenderedTo.Add(victor);
                if (victor.TargetArchitect == loser)
                {
                    victor.TargetArchitect = null;
                    victor.Task = "";
                    victor.CyclesLeftInTask = 0;
                }
            }
            if (CalamitySworn(loser))
            {
                Renounce(loser);
            }
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (victor != null && party != null && party.Contains(loser) && !party.Contains(victor) && EarlyPlace(victor.Location))
            {
                StandDown(loser, victor);
            }
        }

        public static void StandDown(Architect loser, Architect victor)
        {
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
            var d = loser.District;
            if (d == null)
            {
                return;
            }
            foreach (var a in d.DistrictArchitects.ToList())
            {
                if (a == null || a == loser || !a.IsAlive || a.Bound || party.Contains(a) || a.Location != victor.Location)
                {
                    continue;
                }
                if (a != victor && a.TargetArchitect != loser && a.GetOpinion(loser.ArchitectILookLike) >= -50)
                {
                    continue;
                }
                a.ArchitectsWhoSurrenderedToMe.Add(loser);
                loser.ArchitectsWhoISurrenderedTo.Add(a);
                a.SetOpinion(loser.ArchitectILookLike, -10, "dismayed");
                if (a.TargetArchitect == loser)
                {
                    a.TargetArchitect = null;
                    a.Task = "";
                    a.CyclesLeftInTask = 0;
                }
            }
            victor.AnnounceToParty(Loc.S("surrender.let_go", ("victor", Game1.Capitalize(victor.ReferredToNames[0])), ("loser", loser.ReferredToNames[0])), Color.Gold, new EntityList<Entity>() { victor, loser });
        }

        public static void MaybeDemand(Architect a)
        {
            var t = a.TargetArchitect;
            if (t == null || !a.IsAlive || a.Bound || a.CombatCycles <= 0 || Tutorial.Active)
            {
                return;
            }
            if (a.Task != "killtarget" && a.Task != "disabletarget")
            {
                return;
            }
            if (t.Block != a.Block || t.Room != a.Room || !t.IsAlive || !EarlyPlace(a.Location))
            {
                return;
            }
            var party = Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || !party.Contains(t) || party.Contains(a))
            {
                return;
            }
            if (EnergyShare(t) >= 0.33 || EnergyShare(a) < 0.33)
            {
                return;
            }
            a.DemandedSurrenderOf ??= new List<int>();
            if (a.DemandedSurrenderOf.Contains(t.ID))
            {
                return;
            }
            a.DemandedSurrenderOf.Add(t.ID);
            if (Game1.GameWorld.rnd.Next(100) >= 50)
            {
                return;
            }
            if (!CommandProcessor.CanUnderstandEachOther(a, t) || !CommandProcessor.CanUnderstandEachOther(t, a))
            {
                return;
            }
            CommandProcessor.SendMessage("demand_surrender", a, t, new EntityList<Entity>(), Game1.GameWorld);
        }

        public static void BrokeTerms(Architect picker)
        {
            if (picker == null || picker.ArchitectsWhoISurrenderedTo.Count == 0)
            {
                return;
            }
            var here = picker.Room != null ? picker.Room.Architects : picker.Block?.Architects;
            if (here == null)
            {
                return;
            }
            var party = Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects;
            var watchers = here.Where(a => a != null && a != picker && a.IsAlive && !a.Bound && a.UnconsciousCycles == 0 && a.BlindCycles == 0
                && (party == null || !party.Contains(a)) && a.ArchitectsWhoSurrenderedToMe.Contains(picker.ArchitectILookLike)
                && (!picker.InvisibleCheck || Game1.GameWorld.ConstructRaces.Contains(a.Race))).ToList();
            foreach (var a in watchers)
            {
                a.ArchitectsWhoSurrenderedToMe.Remove(picker.ArchitectILookLike);
                picker.ArchitectsWhoISurrenderedTo.Remove(a);
                a.SetOpinion(picker.ArchitectILookLike, -247, "anger");
                a.TargetArchitect = picker; a.Task = "killtarget"; a.CyclesLeftInTask = 1000; a.CombatCycles = 100;
            }
            if (watchers.Count > 0)
            {
                watchers[0].AnnounceToParty(Loc.S("surrender.terms_broken", ("watcher", Game1.Capitalize(watchers[0].ReferredToNames[0])), ("picker", picker.ReferredToNames[0])), Color.Red, new EntityList<Entity>() { watchers[0], picker });
            }
        }

        public static void YielderStrikes(Architect attacker, Architect target)
        {
            if (attacker == null || target == null || attacker == target || attacker.ArchitectsWhoISurrenderedTo.Count == 0)
            {
                return;
            }
            BrokeTerms(attacker);
            // the one struck was owed the surrender but is out of sight
            var v = target.ArchitectILookLike ?? target;
            if (attacker.ArchitectsWhoISurrenderedTo.Contains(v) && v.IsAlive && !v.Bound)
            {
                attacker.ArchitectsWhoISurrenderedTo.Remove(v);
                v.ArchitectsWhoSurrenderedToMe.Remove(attacker.ArchitectILookLike ?? attacker);
                v.SetOpinion(attacker.ArchitectILookLike ?? attacker, -247, "anger");
                if (v.UnconsciousCycles == 0)
                {
                    v.TargetArchitect = attacker;
                    v.Task = "killtarget";
                    v.CyclesLeftInTask = 1000;
                    v.CombatCycles = 100;
                }
            }
        }

        public static void StruckAfterYield(Architect attacker, Architect target)
        {
            if (attacker == null || target == null || attacker == target || !target.IsAlive || target.Bound)
            {
                return;
            }
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            var a = attacker.ArchitectILookLike ?? attacker;
            bool attackerSide(Architect v) => v != null && (v == attacker || v == a || (party != null && party.Contains(attacker) && party.Contains(v)));
            var broken = target.ArchitectsWhoISurrenderedTo.Where(attackerSide).ToList();
            if (broken.Count == 0)
            {
                return;
            }
            foreach (var v in broken)
            {
                target.ArchitectsWhoISurrenderedTo.Remove(v);
                v.ArchitectsWhoSurrenderedToMe.Remove(target);
            }
            target.SetOpinion(a, -247, "anger");
            CombatBrain.Of(target).Cornered = true;
            CombatBrain.Of(target).Morale = "hold";
            if (target.UnconsciousCycles > 0)
            {
                return;
            }
            target.TargetArchitect = attacker; target.Task = "killtarget"; target.CyclesLeftInTask = 1000; target.CombatCycles = 100;
            target.AnnounceToParty(Loc.S("surrender.struck_after_yield", ("loser", Game1.Capitalize(target.ReferredToNames[0])), ("attacker", attacker.ReferredToNames[0])), Color.Red, new EntityList<Entity>() { target, attacker });
        }

        // the party left
        public static void LeftPlace(Location l)
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (l == null || party == null)
            {
                return;
            }
            foreach (var p in party)
            {
                if (p == null)
                {
                    continue;
                }
                foreach (var a in p.ArchitectsWhoISurrenderedTo.Where(a => a != null && a.Location == l && !party.Contains(a)).ToList())
                {
                    p.ArchitectsWhoISurrenderedTo.Remove(a);
                    a.ArchitectsWhoSurrenderedToMe.Remove(p);
                    a.DemandedSurrenderOf?.Remove(p.ID);
                }
            }
        }

        public static void Renounce(Architect a)
        {
            var w = Game1.GameWorld;
            bool wasHead = w.Calamity.Count > 0 && w.Calamity[0] == a;
            var here = a.Location;
            var haven = w.AllLocations.Where(l => l != null && l != here && l.Districts.Count > 0 && w.SettlementTypes.Contains(l.Type))
                         .OrderBy(l => here == null ? 0 : (l.X - here.X) * (l.X - here.X) + (l.Z - here.Z) * (l.Z - here.Z)).ThenBy(l => l.ID).FirstOrDefault();

            var group = new List<Architect> { a };
            // the followers sworn to them who are here leave with them
            IEnumerable<Architect> nearby = a.Room != null ? a.Room.Architects : (IEnumerable<Architect>)a.Block?.District?.DistrictArchitects;
            if (nearby != null)
            {
                group.AddRange(nearby.Where(x => x != null && x != a && x.IsAlive && x.Master == a));
            }

            if (wasHead)
            {
                w.CalamityRenounced = true; // (no new calamity rises in its place)
            }
            foreach (var g in group)
            {
                w.Calamity.Remove(g);
                g.IsCalamity = false;
                g.Master = null;
                g.Profession = Game1.ArchitectProfessions[w.rnd.Next(Game1.ArchitectProfessions.Count)];
                g.TargetArchitect = null;
                g.Task = "escape"; g.CyclesLeftInTask = 1000;
                g.RetireTo = haven;
            }
            a.AnnounceToParty(Loc.S("surrender.renounces_the_calamity_and_sets_off", ("name", Game1.Capitalize(a.ReferredToNames[0])), ("choice", (group.Count > 1 ? Loc.S("surrender.and_of_their_followers_with_them", ("value", group.Count - 1)) : "")), ("value", haven?.Name ?? Loc.En("surrender.somewhere_quieter")), ("profession", a.Profession)), Color.Gold, new EntityList<Entity>() { a });
            w.HistoricalEvents.Add(new Event(Loc.En("surrender.yielded_and_renounced_the_calamity_leaving", ("T", (int)(w.Cycle / 24192000) % 12 + 1), ("TB", (int)(w.Cycle / 290304000)), ("a", a.Name), ("TC", (wasHead ? Loc.En("surrender.ending_its_reign") : "")), ("haven", haven?.Name ?? Loc.En("surrender.parts_unknown"))), (here ?? haven)?.Region, new EntityList<Entity>() { a }));
        }
    }
}
