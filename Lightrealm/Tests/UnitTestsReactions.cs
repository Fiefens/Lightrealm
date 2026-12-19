using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static readonly string[] ReactionTypes =
        {
            "startup", "onkill", "ontreasure", "exchange", "magiccast", "abilitysee", "notdodge", "dodge", "frienddeath", "death",
            "onjoin", "skilluse", "consume",
            "useshadow", "uselife", "usedeath", "usestars", "useheat", "usebody", "usereality", "uselight", "usetime",
            "useillusions", "useethereality", "usevoid", "usestorms", "useforge", "uselore", "usesoul",
            // Architect.Enter: validEnterLocations
            "entershrine", "enterlibrary", "entertavern", "enterforge", "entermarket", "enteroutpost", "enterfort", "enterbastion",
            "enterfortress", "entertower", "enterkeep", "entermonument", "enterstronghold", "entersanctum",
            // LocationTransfer.ArrivalComment
            "arriveluminarchtown", "arriveluminarchcity", "arrivenightfelltown", "arrivenightfellcity", "arrivearchaixtown", "arrivearchaixcity",
            "arriveluminarchvillage", "arriveluminarchcamp", "arrivenightfellvillage", "arrivenightfellcamp", "arrivearchaixvillage", "arrivearchaixcamp",
            "arrivephotonexuscore", "arrivephotonexusgarrison", "arriveshadecore", "arriveshadegarrison", "arriveisofractalcore", "arriveisofractalgarrison",
            "arrivespire", "arrivetower", "arrivehallway", "arrivearchway", "arrivetoroid", "arrivetowers", "arrivepyramid", "arrivekeep",
            "arrivefortress", "arrivemonument", "arrivestronghold", "arrivepreserve", "arrivemonastery", "arrivecove", "arrivehoard", "arrivecommune",
        };

        static void ReactionTests()
        {
            string noLine = Loc.T("architect.no_response_available"), noType = Loc.T("architect.message_type_not_recognized");
            bool Bad(string s) => string.IsNullOrWhiteSpace(s) || s == noLine || s == noType || s.StartsWith("architect.");

            // runs body with the comment trace on, the roll forced
            List<(Architect who, string type, string said)> Traced(Action body, bool always = true)
            {
                var trace = new List<(Architect, string, string)>();
                var pers = Me.Personalities.ToList();
                try
                {
                    Architect.CommentTrace = trace; Architect.CommentAlways = always;
                    if (Me.Personalities.Count == 0)
                    {
                        Me.Personalities.Add("optimist");
                    }
                    body();
                }
                finally
                {
                    Architect.CommentTrace = null; Architect.CommentAlways = false;
                    Me.Personalities.Clear(); Me.Personalities.AddRange(pers);
                }
                return trace;
            }
            bool Asked(List<(Architect who, string type, string said)> t, Architect a, string type) => t.Any(x => x.who == a && x.type == type);
            string SaidBy(List<(Architect who, string type, string said)> t, Architect a, string type) => t.LastOrDefault(x => x.who == a && x.type == type).said;

            // a temporary second party member standing with Me
            Architect Buddy(string personality)
            {
                var b = TempPerson(Me.Location);
                b.Personalities.Clear(); b.Personalities.Add(personality);
                PathTime.MoveTo(b, Me.Block, Me.Room);
                W.GamePlayerAssociation.ActiveParty.Architects.Add(b);
                return b;
            }
            void Dismiss(Architect b)
            {
                W.GamePlayerAssociation.ActiveParty.Architects.Remove(b);
                (b.Room != null ? b.Room.Architects : b.Block?.Architects)?.Remove(b);
                foreach (var blk in Me.District.DistrictMap) blk?.ArchitectsToRemove.Remove(b);   // (a faded transient queues itself here)
                Bury(b);
            }

            // lines exist
            Test("reactions: every reaction type has a real line for every personality", () =>
            {
                var missing = new List<string>();
                Traced(() =>
                {
                    foreach (var p in Architect.AllPersonalities.Append("generic"))
                    {
                        Me.Personalities.Clear(); Me.Personalities.Add(p);
                        foreach (var type in ReactionTypes)
                        {
                            Architect.CommentTrace.Clear();
                            for (int i = 0; i < 4; i++) Me.TryComment(type, 100);
                            foreach (var (_, _, said) in Architect.CommentTrace)
                                if (Bad(said))
                                {
                                    missing.Add($"{type}/{p}: '{said}'");
                                    break;
                                }
                        }
                    }
                });
                Expect(missing.Count == 0, $"{missing.Count} gaps: " + string.Join(", ", missing.Distinct().Take(12)));
            });

            Test("reactions: a type nobody asks for falls back, and is not in the list", () =>
            {
                var t = Traced(() => Me.TryComment("nosuchreaction", 100));
                Expect(SaidBy(t, Me, "nosuchreaction") == noType, "unknown type said: " + SaidBy(t, Me, "nosuchreaction"));
            });

            Test("reactions: every town, city, village and camp of the three peoples has an arrival line", () =>
            {
                var gaps = new List<string>(); int n = 0;
                foreach (var l in W.AllLocations.Where(l => l != null && l.PrimaryRace != null))
                {
                    string type = l.Type?.ToLower();
                    string race = l.PrimaryRace.Name?.ToLower();
                    string c = LocationTransfer.ArrivalComment(l);
                    if (c != null)
                    {
                        n++;
                        Expect(ReactionTypes.Contains(c), $"{l.Name}: arrival type '{c}' isn't a known reaction");
                    }
                    bool expected = (type == "town" || type == "city" || type == "village" || type == "camp") && (race == "luminarch" || race == "nightfell" || race == "archaix");
                    if (expected && c == null)
                    {
                        gaps.Add($"{l.Name} ({race} {type})");
                    }
                }
                Expect(gaps.Count == 0, $"{gaps.Count} places say nothing on arrival: " + string.Join(", ", gaps.Take(8)));
                Need(n > 0, "no location produced an arrival reaction");
            });

            // who speaks
            Test("reactions: only living, conscious party members with a personality speak", () =>
            {
                var npc = Npc();
                var pers = npc.Personalities.ToList();
                int unc = Me.UnconsciousCycles;
                try
                {
                    var t = Traced(() =>
                    {
                        if (npc.Personalities.Count == 0)
                        {
                            npc.Personalities.Add("cynic");
                        }
                        npc.TryComment("onkill", 100);                      // not in the party
                        Me.UnconsciousCycles = 5; Me.TryComment("onkill", 100); Me.UnconsciousCycles = unc;
                        Me.Personalities.Clear(); Me.TryComment("dodge", 100);   // no personality
                    });
                    Expect(t.Count == 3, $"{t.Count} calls traced");
                    Expect(t.All(x => x.said == null), "someone spoke: " + string.Join(", ", t.Where(x => x.said != null).Select(x => x.type + "=" + x.said)));
                }
                finally { npc.Personalities.Clear(); npc.Personalities.AddRange(pers); Me.UnconsciousCycles = unc; }
            });

            Test("reactions: the percentage roll is honoured (0% never, 100% always)", () =>
            {
                var t = Traced(() => { for (int i = 0; i < 20; i++) Me.TryComment("dodge", 0); }, always: false);
                Expect(t.All(x => x.said == null), "spoke at 0%");
                t = Traced(() => { for (int i = 0; i < 20; i++) Me.TryComment("dodge", 100); }, always: false);
                Expect(t.All(x => !Bad(x.said)), "silent at 100%");
            });

            // real actions
            Test("reactions: eating something quips 'consume'; refused at the healing limit, it doesn't", () =>
            {
                int hs = Me.HealStrikes;
                try
                {
                    Me.HealStrikes = 0;
                    var food = Item("salve");
                    var t = Traced(() => Run("consume", food));
                    Expect(Asked(t, Me, "consume") && !Bad(SaidBy(t, Me, "consume")), "eating said nothing: " + string.Join(", ", t.Select(x => x.type)));
                    Me.HealStrikes = 3;
                    var food2 = Item("salve");
                    t = Traced(() => Run("consume", food2));
                    Expect(!Asked(t, Me, "consume"), "quipped while refusing to eat");
                    Me.Inventory.Remove(food2);
                }
                finally { Me.HealStrikes = hs; }
            });

            Test("reactions: a spell at a target quips 'magiccast'; no targets, no quip", () =>
            {
                var npc = Npc();
                var parts = npc.BodyParts.Select(bp => (bp, bp.Integrity)).ToList(); int fire0 = npc.FireSeconds; decimal e0 = Me.Energy, ne0 = npc.Energy, bl0 = npc.Bleeding;
                try
                {
                    Me.PinDistance(npc);
                    Me.Energy = 100;
                    var t = Traced(() => Me.CastSpell("flash flame", new EntityList<Entity>() { npc }));
                    Expect(Asked(t, Me, "magiccast") && !Bad(SaidBy(t, Me, "magiccast")), "cast said nothing: " + string.Join(", ", t.Select(x => x.type)));
                    Me.Energy = 100;
                    t = Traced(() => Me.CastSpell("flash flame", new EntityList<Entity>()));
                    Expect(!Asked(t, Me, "magiccast"), "quipped casting at nobody");
                }
                finally
                {
                    foreach (var (bp, integ) in parts) bp.Integrity = integ;
                    npc.FireSeconds = fire0; npc.Energy = ne0; npc.Bleeding = bl0; Me.Energy = e0;
                }
            });

            Test("reactions: a killing blow quips 'onkill' for the party killer only, and not on a blow that doesn't kill", () =>
            {
                var npc = Npc();
                var torso = npc.BodyParts.FirstOrDefault(bp => bp.Type == "torso") ?? npc.BodyParts.FirstOrDefault();
                Need(torso != null, "npc has no body parts");
                var parts = npc.BodyParts.Select(bp => (bp, bp.Integrity)).ToList(); decimal ne0 = npc.Energy, bl0 = npc.Bleeding; string dc = npc.DeathCause;
                var rock = new Object(null, "stone", new EntityList<Material>() { W.Stones[0] }, null);
                try
                {
                    npc.Energy = 100000;
                    var t = Traced(() => torso.TakeDamageFromObject(rock, 1, Me, "smash"));
                    Expect(!Asked(t, Me, "onkill"), "quipped on a blow that didn't kill");
                    npc.Energy = 0.01m;
                    t = Traced(() => torso.TakeDamageFromObject(rock, 50, Me, "smash"));
                    Expect(npc.Energy <= 0, $"the blow didn't take the npc down (energy {npc.Energy})");
                    Expect(Asked(t, Me, "onkill") && !Bad(SaidBy(t, Me, "onkill")), "killing blow said nothing: " + string.Join(", ", t.Select(x => x.type)));
                    // the same blow by someone outside the party: asked, but they stay quiet
                    npc.Energy = 0.01m;
                    var other = Game1.LoadedArchitects.FirstOrDefault(x => x != Me && x != npc && x.IsAlive && x.Personalities.Count > 0);
                    if (other != null)
                    {
                        t = Traced(() => torso.TakeDamageFromObject(rock, 50, other, "smash"));
                        Expect(SaidBy(t, other, "onkill") == null, "a non-party killer quipped");
                    }
                }
                finally
                {
                    foreach (var (bp, integ) in parts) bp.Integrity = integ;
                    npc.Energy = ne0; npc.Bleeding = bl0; npc.DeathCause = dc; npc.IsAlive = true;
                    rock.Delete();
                }
            });

            Test("reactions: a party member dying says 'death' themselves and the others in the room say 'frienddeath'", () =>
            {
                var b = Buddy("melancholic");
                try
                {
                    b.Energy = -10; b.Invincible = false; b.PathOfDeathLevel = 0;
                    var t = Traced(() => b.UpdateSelfActionsAndSuch());
                    Expect(!b.IsAlive, "the buddy didn't die");
                    Expect(Asked(t, b, "death") && !Bad(SaidBy(t, b, "death")), "the dying one said nothing: " + string.Join(", ", t.Select(x => x.type + "=" + x.said)));
                    Expect(Asked(t, Me, "frienddeath") && !Bad(SaidBy(t, Me, "frienddeath")), "Me didn't react to the death");
                    Expect(!Asked(t, Me, "death") && !Asked(t, b, "frienddeath"), "death/frienddeath went to the wrong people");
                }
                finally { Dismiss(b); }
            });

            // non-humanoid stand-ins: a beast, a photonexus, a shade (whichever this world has)
            List<Race> Voiceless() => new[] { W.WildRaces.FirstOrDefault(), W.GetRace("photonexus"), W.GetRace("shade") }
                .Where(r => r != null && !W.HumanoidRaces.Contains(r)).Distinct().ToList();

            Test("reactions: beasts, photonexuses and shades in the party never speak", () =>
            {
                var races = Voiceless(); Need(races.Count > 0, "no non-humanoid race in this world");
                foreach (var race in races)
                {
                    var b = Buddy("hothead");
                    try
                    {
                        b.Race = race;
                        var t = Traced(() => { foreach (var type in new[] { "dodge", "onkill", "magiccast", "frienddeath", "death" }) b.TryComment(type, 100); });
                        Expect(t.All(x => x.said == null), $"a {race.Name} spoke: " + string.Join(", ", t.Where(x => x.said != null).Select(x => x.type + "=" + x.said)));
                        Expect(!SpeechBubbles.Live.Any(x => x.Who == b), $"a bubble over a {race.Name}");
                    }
                    finally { Dismiss(b); }
                }
            });

            Test("reactions: a beast, photonexus or shade dying in the party gets no death reactions", () =>
            {
                var races = Voiceless(); Need(races.Count > 0, "no non-humanoid race in this world");
                foreach (var race in races)
                {
                    var b = Buddy("hothead");
                    try
                    {
                        b.Race = race;
                        b.Energy = -10; b.Invincible = false; b.PathOfDeathLevel = 0;
                        var t = Traced(() => b.UpdateSelfActionsAndSuch());
                        Expect(!b.IsAlive, $"the {race.Name} didn't die");
                        Expect(!t.Any(x => x.type == "frienddeath" || x.type == "death"), $"the {race.Name}'s death was reacted to: " + string.Join(", ", t.Select(x => x.who?.Name + ":" + x.type)));
                    }
                    finally { Dismiss(b); }
                }
            });

            Test("reactions: a transient (summoned) humanoid fading away gets no death reactions", () =>
            {
                var b = Buddy("optimist");
                try
                {
                    b.Transient = true; b.TransientDrain = 1000m; b.Invincible = false; b.PathOfDeathLevel = 0;
                    var t = Traced(() => { b.UpdateSelfActionsAndSuch(); if (b.IsAlive) b.UpdateSelfActionsAndSuch(); });
                    Expect(!b.IsAlive, "the transient didn't fade");
                    Expect(!t.Any(x => x.type == "frienddeath" || x.type == "death"), "a transient's fading was reacted to: " + string.Join(", ", t.Select(x => x.who?.Name + ":" + x.type)));
                }
                finally { Dismiss(b); }
            });

            Test("reactions: a party member dying elsewhere gets no 'frienddeath' from Me", () =>
            {
                var b = Buddy("cynic");
                try
                {
                    var spot = EmptySpot(); Need(spot != null, "no other place in the district");
                    PathTime.MoveTo(b, spot.Value.Item1, spot.Value.Item2);
                    b.Energy = -10; b.Invincible = false; b.PathOfDeathLevel = 0;
                    var t = Traced(() => b.UpdateSelfActionsAndSuch());
                    Expect(!b.IsAlive, "the buddy didn't die");
                    Expect(!Asked(t, Me, "frienddeath"), "reacted to a death in another place");
                }
                finally { Dismiss(b); }
            });

            Test("reactions: Path of Time quips 'usetime' when it works, not when it's refused", () =>
            {
                int lv = Me.PathOfTimeLevel; decimal e0 = Me.Energy;
                try
                {
                    Me.PathOfTimeLevel = 4; Me.Energy = 100; Me.PathDailyUses.Remove("rewind"); PathTime.ClearMark(Me);
                    var t = Traced(() => Run("mark_time"));
                    Expect(Asked(t, Me, "usetime") && !Bad(SaidBy(t, Me, "usetime")), "mark_time said nothing");
                    t = Traced(() => Run("rewind"));
                    Expect(Asked(t, Me, "usetime"), "rewind said nothing");
                    PathTime.ClearMark(Me);
                    t = Traced(() => Run("rewind"));   // once a day, and no mark: refused
                    Expect(!Asked(t, Me, "usetime"), "quipped on a refused rewind");
                }
                finally { Me.PathOfTimeLevel = lv; Me.Energy = e0; Me.PathDailyUses.Remove("rewind"); PathTime.ClearMark(Me); }
            });

            Test("reactions: Path of Storms quips 'usestorms' on stormform; channel at yourself (refused) doesn't", () =>
            {
                int lv = Me.PathOfStormsLevel; decimal c0 = Me.StormCharge, e0 = Me.Energy;
                try
                {
                    Me.PathOfStormsLevel = 8; Me.StormCharge = 100; Me.Energy = 100;
                    var t = Traced(() => Run("channel_storm", Me));
                    Expect(!Asked(t, Me, "usestorms"), "quipped on a refused channel");
                    t = Traced(() => Run("stormform"));
                    Need(Asked(t, Me, "usestorms") || Me.StormCharge == 100, "stormform neither worked nor was refused");
                    Expect(Asked(t, Me, "usestorms") == (Me.StormCharge != 100 || Me.Energy != 100), "quip didn't match whether stormform worked");
                }
                finally { Me.PathOfStormsLevel = lv; Me.StormCharge = c0; Me.Energy = e0; }
            });

            Test("reactions: arriving somewhere asks the arrival type for that place", () =>
            {
                var home = (Me.Location, Me.District, Me.Block, Me.Room);
                var dest = W.AllLocations.FirstOrDefault(l => l != Me.Location && l.Districts.Count > 0 && LocationTransfer.ArrivalComment(l) != null && l.Region != null);
                Need(dest != null, "no other place with an arrival line");
                try
                {
                    var t = Traced(() => ArriveAt(dest, dest.Districts[0], LocationTransfer.OutskirtsBlock(dest.Districts[0]), null));
                    string want = LocationTransfer.ArrivalComment(dest);
                    Expect(t.Any(x => x.type == want && !Bad(x.said)), $"arriving at {dest.Name} didn't say '{want}': " + string.Join(", ", t.Select(x => x.type)));
                }
                finally { ArriveAt(home.Location, home.District, home.Block, home.Room); ResetState(); }
            });

            // bubbles
            Test("reactions: a spoken quip shows a speech bubble over the speaker", () =>
            {
                SpeechBubbles.Clear();
                var t = Traced(() => Me.TryComment("dodge", 100));
                string said = SaidBy(t, Me, "dodge");
                Expect(SpeechBubbles.Live.Any(b => b.Who == Me && b.Text == said), "no bubble for: " + said);
                // a silent one leaves none
                SpeechBubbles.Clear();
                Traced(() => Me.TryComment("dodge", 0), always: false);
                Expect(SpeechBubbles.Live.Count == 0, "a bubble for a line nobody said");
                SpeechBubbles.Clear();
            });

            Test("reactions: an NPC shout shows a bubble over the NPC", () =>
            {
                SpeechBubbles.Clear();
                var npc = TempPerson(Me.Location);
                try
                {
                    PathTime.MoveTo(npc, Me.Block, Me.Room);
                    W.Cycle += 100;   // (the one-shout-at-a-time gate)
                    NpcBarks.TurnedHostile(npc, Me, "other");
                    Expect(SpeechBubbles.Live.Any(b => b.Who == npc), "no bubble for the shout");
                }
                finally { W.Cycle -= 100; (npc.Room != null ? npc.Room.Architects : npc.Block?.Architects)?.Remove(npc); Bury(npc); SpeechBubbles.Clear(); }
            });

            Test("reactions: bubbles: two people talking at once never overlap; the newer line sits lower", () =>
            {
                SpeechBubbles.Clear();
                var a = Me; var b = Npc();
                var figs = new Dictionary<Architect, Rectangle> { [a] = new Rectangle(1200, 700, 60, 200), [b] = new Rectangle(1230, 700, 60, 200) };
                SpeechBubbles.Say(a, "First thing said, rather long so the box is wide enough to cover the other speaker.");
                SpeechBubbles.Say(b, "A reply right on top of it.");
                SpeechBubbles.Say(a, "And a third line.");
                var lay = SpeechBubbles.Layout(figs);
                Expect(lay.Count == 3, $"{lay.Count} boxes");
                for (int i = 0; i < lay.Count; i++)
                    for (int j = i + 1; j < lay.Count; j++)
                        Expect(!lay[i].box.Intersects(lay[j].box), $"'{lay[i].b.Text}' overlaps '{lay[j].b.Text}'");
                var bySeq = lay.OrderBy(l => l.b.Seq).ToList();
                Expect(bySeq[0].box.Bottom <= bySeq[1].box.Top && bySeq[1].box.Bottom <= bySeq[2].box.Top, "not oldest-on-top: " + string.Join(", ", bySeq.Select(l => l.box.Y)));
                Expect(bySeq[2].box.Bottom <= SpeechBubbles.HeadOf(figs[a]).Y, "newest line isn't above the head");
                SpeechBubbles.Clear();
            });

            Test("reactions: bubbles: people far apart keep their lines right over their own heads", () =>
            {
                SpeechBubbles.Clear();
                var a = Me; var b = Npc();
                var figs = new Dictionary<Architect, Rectangle> { [a] = new Rectangle(400, 700, 60, 200), [b] = new Rectangle(2000, 700, 60, 200) };
                SpeechBubbles.Say(a, "Over here."); SpeechBubbles.Say(b, "Over there.");
                var lay = SpeechBubbles.Layout(figs);
                foreach (var l in lay)
                    Expect(l.box.Bottom == l.head.Y - SpeechBubbles.Tail && Math.Abs(l.box.Center.X - l.head.X) <= 1, $"'{l.b.Text}' moved off its head");
                SpeechBubbles.Clear();
            });

            Test("reactions: bubbles: no room above (top of the screen) puts the line below the head", () =>
            {
                SpeechBubbles.Clear();
                var figs = new Dictionary<Architect, Rectangle> { [Me] = new Rectangle(1200, 40, 60, 200) };
                SpeechBubbles.Say(Me, "Up against the ceiling.");
                var l = SpeechBubbles.Layout(figs).Single();
                Expect(l.box.Top > l.head.Y && l.box.Top >= SpeechBubbles.TopLimit, $"box at {l.box}, head at {l.head}");
                SpeechBubbles.Clear();
            });

            Test("reactions: bubbles: lines expire, repeat lines merge, three per speaker at most, off-scene speakers draw nothing", () =>
            {
                SpeechBubbles.Clear();
                double shift = SpeechBubbles.TimeShift;
                try
                {
                    SpeechBubbles.Say(Me, "Hello."); SpeechBubbles.Say(Me, "Hello.");
                    Expect(SpeechBubbles.Live.Count == 1, "a double call made two bubbles");
                    for (int i = 0; i < 5; i++) SpeechBubbles.Say(Me, "Line " + i);
                    Expect(SpeechBubbles.Live.Count(b => b.Who == Me) == 3 && SpeechBubbles.Live.Last().Text == "Line 4", "kept " + string.Join(", ", SpeechBubbles.Live.Select(b => b.Text)));
                    Expect(SpeechBubbles.Layout(new Dictionary<Architect, Rectangle>()).Count == 0, "laid out a line for someone not in the scene");
                    SpeechBubbles.TimeShift += 8.5;
                    Expect(SpeechBubbles.Live.Count == 0, "lines outlived 8 s");
                    Expect(SpeechBubbles.LifeFor("hi") >= 3 && SpeechBubbles.LifeFor(new string('x', 400)) <= 8, "life out of range");
                }
                finally { SpeechBubbles.TimeShift = shift; SpeechBubbles.Clear(); }
            });
        }
    }
}
