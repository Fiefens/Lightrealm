using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    // how hard it is to get away: the one enemy best placed to stop you decides it
    public enum EscapeEase { Trivial, Easier, Even, Harder }

    public static class Escape
    {
        // tuning
        public const int Base = 60;                  // an equal, standing next to you
        public const int PerLevel = 7, PerAgility = 4, PerSize = 4;
        public const int SpeedWeight = 50, SpeedCap = 15;
        public const int PerDistance = 5, DistanceCap = 20;
        public const int Hampered = 20;              // either side on the ground, or the chaser blind
        public const int PatienceCap = 20;           // +1 for every 2.5 s spent in one place
        public const int Floor = 10, TrivialFrom = 90, EasierFrom = 70, EvenFrom = 45;

        static bool InParty(Architect a) => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;

        // who here could come after them
        public static List<Architect> Chasers(Architect a)
        {
            var here = a?.Room != null ? a.Room.Architects : a?.Block?.Architects;
            if (here == null)
            {
                return new List<Architect>();
            }
            bool party = InParty(a);
            return here.Where(x => x != null && x != a && x.IsAlive && !x.Bound && x.UnconsciousCycles <= 0 && x.HoldCycles <= 0
                && !x.IsIllusion && !Fractal.IsFractal(x) && !TimeFreeze.IsFrozen(x)
                && !x.ArchitectsWhoISurrenderedTo.Contains(a) && !a.ArchitectsWhoISurrenderedTo.Contains(x)
                && (CommandProcessor.PathHostile(a, x) || (!party && a.CombatCycles > 0 && InParty(x)))).ToList();
        }

        static int SizeGap(Architect x, Architect a)
        {
            try
            {
                return Game1.SizeDifference(x.Race.Size, a.Race.Size);
            }
            catch
            {
                return 0;
            }
        }

        // the odds against one of them
        public static int Against(Architect a, Architect x)
        {
            double c = Base + PerLevel * (a.Level - x.Level) + PerAgility * (a.Agility - x.Agility) - PerSize * SizeGap(x, a);
            c += Math.Clamp(SpeedWeight * (a.Speed - x.Speed), -SpeedCap, SpeedCap);
            c += Math.Min(DistanceCap, PerDistance * Math.Max(0, a.PeekDistance(x) - 1));
            if (x.OnGround)
            {
                c += Hampered;
            }
            if (x.BlindCycles > 0)
            {
                c += Hampered;
            }
            if (a.OnGround)
            {
                c -= Hampered;
            }

            c += a.PathOfShadowLevel * 2 + Math.Min(PatienceCap, a.CyclesSinceMoved / 25);
            if (a.DismissalCycles > 0)
            {
                c += 40;
            }
            if (a.ActiveGifts.Contains("phasing") || a.ActiveGifts.Contains("evasion"))
            {
                c += 20;
            }
            return (int)Math.Round(Math.Clamp(c, Floor, 100));
        }

        // the chance, and who sets it (null: nobody can stop you)
        public static (int Chance, Architect By) Odds(Architect a)
        {
            int worst = 100;
            Architect by = null;
            foreach (var x in Chasers(a).OrderBy(x => x.ID))
            {
                int c = Against(a, x);
                if (by == null || c < worst)
                {
                    worst = c;
                    by = x;
                }
            }
            return (worst >= TrivialFrom ? 100 : worst, by);   // (trivial always works)
        }

        public static EscapeEase EaseOf(int chance) =>
            chance >= TrivialFrom ? EscapeEase.Trivial : chance >= EasierFrom ? EscapeEase.Easier : chance >= EvenFrom ? EscapeEase.Even : EscapeEase.Harder;

        public static string Name(EscapeEase e) => e switch
        {
            EscapeEase.Trivial => Loc.T("escape.trivial"),
            EscapeEase.Easier => Loc.T("escape.easier"),
            EscapeEase.Even => Loc.T("escape.even"),
            _ => Loc.T("escape.harder"),
        };

        public static Color ColorOf(EscapeEase e) => e switch
        {
            EscapeEase.Trivial => new Color(98, 226, 88),
            EscapeEase.Easier => new Color(170, 226, 120),
            EscapeEase.Even => new Color(250, 212, 72),
            _ => new Color(248, 120, 60),
        };

        // (the words alone: the odds in numbers don't fit the panel)
        public static string Line(Architect a) => Loc.T("escape.line", ("ease", Name(EaseOf(Odds(a).Chance))));
    }
}
