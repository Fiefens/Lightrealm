using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class MpLocalCheck
    {
        public static readonly bool On = Environment.GetEnvironmentVariable("LIGHTREALM_MP_LOCALCHECK") == "1";
        // Report hook (the fuzz turns it into a failure)
        public static Action<string, string> OnViolation;
        // Frames checked / skipped, for the summary
        public static int Checked, Violations;

        // screens that are this player's alone
        static readonly HashSet<string> LocalScreens = new HashSet<string> { "optionsmenu", "partymanagement", "imbuementmanage", "tradegui", "crafting", "charedit" };

        static readonly HashSet<string> PerPlayerFields = new HashSet<string> { "Prompt", "SavedPrompt", "PreviousPrompts", "PromptIndex", "RanCommands" };

        static Dictionary<int, string> _before;
        static long _appliedBefore;
        static string _stateBefore, _input;
        static double _cycleBefore;

        // Game1.Update, after input is read and before anything acts on it
        public static void Begin(Game1 g)
        {
            _before = null;
            if (!On || !Multiplayer.Active || Multiplayer.Phase != "game" || Game1.GameWorld == null)
            {
                return;
            }
            if (MultiplayerGame.PendingCount > 0 || MultiplayerGame.Applying || TurnActions.Replaying || !MultiplayerGame.CaughtUp)
            {
                return;
            }
            if (!string.IsNullOrEmpty(Game1.StateToSwitchTo))
            {
                return;
            }
            string st = Game1.GameState;
            bool settled = LocalScreens.Contains(st) || TurnActions.AtWaitPointNow;
            if (!settled)
            {
                return;
            }
            var cm = Game1.currentMouseState; var pm = Game1.previousMouseState;
            bool click = (cm.LeftButton == ButtonState.Pressed && pm.LeftButton == ButtonState.Released) || (cm.RightButton == ButtonState.Pressed && pm.RightButton == ButtonState.Released);
            bool wheel = cm.ScrollWheelValue != pm.ScrollWheelValue;
            if (g.KeysNewlyPressed.Count == 0 && !click && !wheel)
            {
                return;
            }
            var v = Game1.ToVirtual(cm);
            _input = $"keys [{string.Join(",", g.KeysNewlyPressed)}]" + (click ? $" {(cm.RightButton == ButtonState.Pressed ? "right" : "left")}-click at {v.X},{v.Y}" : "") + (wheel ? " wheel" : "")
                     + (click ? Under(v) : "");
            _before = Snapshot();
            _appliedBefore = MultiplayerGame.LastApplied;
            _stateBefore = st;
            _cycleBefore = Game1.GameWorld.Cycle;
            Checked++;
        }

        // End of Game1.Update
        public static void End()
        {
            if (_before == null)
            {
                return;
            }
            var before = _before; _before = null;
            if (Game1.GameWorld == null || MultiplayerGame.LastApplied != _appliedBefore)
            {
                return; // an action was applied: changes are shared
            }
            var after = Snapshot();
            var changed = new List<string>();
            var kinds = new SortedSet<string>();
            foreach (var kv in after)
            {
                if (!before.TryGetValue(kv.Key, out var old))
                {
                    changed.Add($"new {Head(kv.Value)}");
                    kinds.Add("new " + Type(kv.Value));
                    continue;
                }
                if (old == kv.Value)
                {
                    continue;
                }
                var fields = ChangedFields(old, kv.Value).Where(f => !PerPlayerFields.Contains(f)).ToList();
                if (fields.Count == 0)
                {
                    continue;
                }
                changed.Add(Diff(old, kv.Value));
                foreach (var f in fields) kinds.Add(Type(kv.Value) + "." + f);
            }
            foreach (var id in before.Keys)
            {
                if (!after.ContainsKey(id))
                {
                    changed.Add($"gone {Head(before[id])}");
                    kinds.Add("gone " + Type(before[id]));
                }
            }
            if (changed.Count == 0)
            {
                return;
            }
            Violations++;
            // the kind of change goes in the headline
            OnViolation?.Invoke($"input changed the world without an action on '{_stateBefore}' [{string.Join(", ", kinds.Take(6))}]",
                $"{_input}; now '{Game1.GameState}', cycle {_cycleBefore}->{Game1.GameWorld.Cycle}; {changed.Count} change(s): {string.Join(" | ", changed.Take(4))}");
        }

        static Dictionary<int, string> Snapshot()
        {
            var d = new Dictionary<int, string>();
            foreach (var kv in Game1.GameWorld.EntityLedger)
                if (kv.Value != null)
                {
                    d[kv.Key] = DeterminismTest.EntityLine(kv.Value);
                }
            return d;
        }

        static string Type(string line) { var p = line.Split(' '); return p.Length > 1 ? p[1] : "?"; }
        static List<string> ChangedFields(string a, string b)
        {
            var fa = Fields(a); var fb = Fields(b);
            return fb.Where(kv => !fa.TryGetValue(kv.Key, out var o) || o != kv.Value).Select(kv => kv.Key).Concat(fa.Keys.Where(k => !fb.ContainsKey(k))).ToList();
        }

        static string Head(string line) => line.Length > 60 ? line.Substring(0, 60) : line;

        // "id Type: field old->new, ..." for the fields that differ
        static string Diff(string a, string b)
        {
            var fa = Fields(a); var fb = Fields(b);
            var parts = new List<string>();
            foreach (var kv in fb)
                if (!fa.TryGetValue(kv.Key, out var o) || o != kv.Value)
                {
                    parts.Add($"{kv.Key} {Short(o)}->{Short(kv.Value)}");
                }
            var head = string.Join(" ", a.Split(' ').Take(2));
            return $"{head}: {string.Join(", ", parts.Take(5))}";
        }

        static Dictionary<string, string> Fields(string line)
        {
            // "name=value" tokens
            var d = new Dictionary<string, string>();
            string cur = null;
            foreach (var tok in line.Split(' ').Skip(2))
            {
                int eq = tok.IndexOf('=');
                string name = eq > 0 ? tok.Substring(0, eq) : null;
                if (name != null && System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$"))
                {
                    cur = name;
                    d[cur] = tok.Substring(eq + 1);
                }
                else if (cur != null)
                {
                    d[cur] += " " + tok;
                }
            }
            return d;
        }

        static string Short(string s) => s == null ? "(none)" : s.Length > 40 ? s.Substring(0, 40) + "…" : s;

        // What was under a click: the button, or the entity in the scene
        static string Under(Point v)
        {
            var b = Game1.Buttons.FirstOrDefault(x => x.Visible && x.Hitbox.Contains(v));
            if (b != null)
            {
                return $" (button '{b.Text}')";
            }
            foreach (var (r, e) in Game1.EntityHitboxes)
            {
                if (r.Contains(v))
                {
                    return $" (on {e?.GetType().Name} {e?.ID})";
                }
            }
            return "";
        }
    }
}
