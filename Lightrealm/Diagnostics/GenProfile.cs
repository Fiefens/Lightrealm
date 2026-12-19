using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Lightrealm
{
    public static class GenProfile
    {
        static readonly string File_ = Environment.GetEnvironmentVariable("LIGHTREALM_GENPROFILE");
        public static readonly bool On = !string.IsNullOrEmpty(File_);
        static readonly Stopwatch _sw = new();
        static double Now => _sw.Elapsed.TotalMilliseconds;

        // steps (ProgressDays)
        static string _section;
        static double _stepStart, _last;
        static readonly Dictionary<string, (double total, double worst, int n)> _stats = new();
        static readonly Dictionary<string, double> _thisStep = new();
        static readonly List<(double ms, int year, int month, string top)> _slow = new();
        static int _steps, _year;

        public static void Begin()
        {
            if (!On)
            {
                return;
            }
            if (!_sw.IsRunning)
            {
                _sw.Start();
            }
            _thisStep.Clear();
            _stepStart = Now;
            _section = "start";
            _last = _stepStart;
        }

        // detail timers
        // finer timing inside a section
        static readonly Dictionary<string, (double total, int n)> _detail = new();
        public static long Stamp() => On ? Stopwatch.GetTimestamp() : 0;
        public static void Detail(string key, long t0)
        {
            if (!On)
            {
                return;
            }
            double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            var s = _detail.TryGetValue(key, out var x) ? x : (0, 0);
            _detail[key] = (s.total + ms, s.n + 1);
        }

        // consecutive pieces of a loop body
        static long _subT;
        public static void SubStart()
        {
            if (On)
            {
                _subT = Stopwatch.GetTimestamp();
            }
        }
        public static void Sub(string key)
        {
            if (!On)
            {
                return;
            }
            Detail(key, _subT);
            _subT = Stopwatch.GetTimestamp();
        }

        public static void Mark(string next)
        {
            if (!On)
            {
                return;
            }
            double now = Now, ms = now - _last;
            _thisStep[_section] = (_thisStep.TryGetValue(_section, out var v) ? v : 0) + ms;
            _section = next; _last = now;
        }

        public static void End(double cycle)
        {
            if (!On)
            {
                return;
            }
            Mark("end");
            double total = Now - _stepStart;
            foreach (var (k, ms) in _thisStep)
            {
                var s = _stats.TryGetValue(k, out var x) ? x : (0, 0, 0);
                _stats[k] = (s.total + ms, Math.Max(s.worst, ms), s.n + 1);
            }
            _year = (int)(cycle / 290304000); int month = (int)(cycle / 24192000) % 12 + 1;
            string top = string.Join(", ", _thisStep.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {kv.Value:0}ms"));
            _slow.Add((total, _year, month, top));
            if (_slow.Count > 400)
            {
                _slow.Sort((a, b) => b.ms.CompareTo(a.ms));
                _slow.RemoveRange(40, _slow.Count - 40);
            }
            _steps++;
            if (_frameOpen)
            {
                _f.Sim += total;
                _f.Steps++;
            }
            else if (_steps % 120 == 0)
            {
                Write(); // (made outside the frame loop: a test's world)
            }
        }

        // frames
        // the states watched
        static readonly HashSet<string> GenStates = Environment.GetEnvironmentVariable("LIGHTREALM_GENPROFILE_STATES") is { Length: > 0 } st
            ? new HashSet<string>(st.Split(',')) : new() { "generatingworld", "placecivilizations", "generatehistory", "intermediate" };

        sealed class Frame
        {
            public string State;
            public double Start, Update, Sim, Draw, Map, Chronicle, Present, Interval;
            public int Steps, Gc0, Gc1, Gc2;
            public long Alloc;
        }
        static Frame _f = new();
        static bool _frameOpen, _inDraw;
        static double _updStart, _drawStart, _secStart, _presentStart, _lastWrite;
        static int _g0, _g1, _g2; static long _alloc;
        static readonly List<Frame> _frames = new();
        static readonly Dictionary<string, (int frames, int steps, double wall, double first)> _phases = new();

        static void CloseFrame(double now)
        {
            if (!_frameOpen)
            {
                return;
            }
            _f.Interval = now - _f.Start;
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2); long al = GC.GetTotalAllocatedBytes();
            _f.Gc0 = g0 - _g0; _f.Gc1 = g1 - _g1; _f.Gc2 = g2 - _g2; _f.Alloc = al - _alloc;
            _frames.Add(_f);
            var p = _phases.TryGetValue(_f.State, out var x) ? x : (frames: 0, steps: 0, wall: 0.0, first: now);
            _phases[_f.State] = (p.frames + 1, p.steps + _f.Steps, p.wall + _f.Interval, p.first);
            _frameOpen = false;
            if (now - _lastWrite > 2000)
            {
                Write();
                _lastWrite = now;
            }
        }

        // Game1.Update, at its start
        public static void UpdateBegin(string state)
        {
            if (!On)
            {
                return;
            }
            if (!_sw.IsRunning)
            {
                _sw.Start();
            }
            double now = Now;
            bool watching = GenStates.Contains(state ?? "");
            if (_frameOpen)
            {
                CloseFrame(now);
            }
            if (!watching && _wasWatching && _frames.Count > 0)
            {
                Write(); // generation just ended: the final report
            }
            _wasWatching = watching;
            if (!watching)
            {
                return;
            }
            _f = new Frame { State = state, Start = now };
            _g0 = GC.CollectionCount(0); _g1 = GC.CollectionCount(1); _g2 = GC.CollectionCount(2); _alloc = GC.GetTotalAllocatedBytes();
            _frameOpen = true;
            _updStart = now;
        }
        static bool _wasWatching;

        public static void UpdateEnd()
        {
            if (On && _frameOpen)
            {
                _f.Update += Now - _updStart;
            }
        }
        public static void DrawBegin()
        {
            if (On && _frameOpen)
            {
                _drawStart = Now;
                _inDraw = true;
            }
        }
        public static void DrawEnd()
        {
            if (On && _frameOpen && _inDraw)
            {
                _f.Draw += Now - _drawStart;
                _inDraw = false;
            }
        }
        public static void SectionBegin()
        {
            if (On && _frameOpen)
            {
                _secStart = Now;
            }
        }
        public static void MapEnd()
        {
            if (On && _frameOpen)
            {
                _f.Map += Now - _secStart;
            }
        }
        public static void ChronicleEnd()
        {
            if (On && _frameOpen)
            {
                _f.Chronicle += Now - _secStart;
            }
        }
        public static void PresentBegin()
        {
            if (On && _frameOpen)
            {
                _presentStart = Now;
            }
        }
        public static void PresentEnd()
        {
            if (On && _frameOpen)
            {
                _f.Present += Now - _presentStart;
            }
        }

        // report
        static void Write()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"WORLD GENERATION PROFILE  ({DateTime.Now:yyyy-MM-dd HH:mm:ss}, up to year {_year})");
                sb.AppendLine();

                if (_frames.Count > 0)
                {
                    sb.AppendLine("== PHASES ==");
                    sb.AppendLine("phase                 frames   wall time   history steps   steps/s   years/min");
                    foreach (var (k, p) in _phases.OrderBy(kv => kv.Value.first))
                    {
                        double sec = p.wall / 1000;
                        sb.AppendLine($"{k,-20} {p.frames,7}  {sec,8:0.0}s  {p.steps,14}  {(sec > 0 ? p.steps / sec : 0),8:0.0}  {(sec > 0 ? p.steps * 28 / 336.0 / (sec / 60) : 0),9:0.0}");
                    }
                    sb.AppendLine();

                    var hist = _frames.Where(f => f.State == "generatehistory").ToList();
                    var set = hist.Count > 0 ? hist : _frames;
                    double wall = set.Sum(f => f.Interval);
                    double sim = set.Sum(f => f.Sim), upd = set.Sum(f => f.Update), draw = set.Sum(f => f.Draw);
                    double map = set.Sum(f => f.Map), chron = set.Sum(f => f.Chronicle), present = set.Sum(f => f.Present);
                    double updRest = Math.Max(0, upd - sim), drawRest = Math.Max(0, draw - map - chron), idle = Math.Max(0, wall - upd - draw - present);
                    string Row(string name, double ms) => $"  {name,-36} {ms / 1000,8:0.0}s  {100 * ms / Math.Max(1, wall),5:0.0}%  {ms / Math.Max(1, set.Count),7:0.00} ms/frame";
                    sb.AppendLine($"== WHERE THE TIME GOES ({(hist.Count > 0 ? "history" : "all phases")}: {set.Count} frames, {wall / 1000:0.0}s, {set.Count / Math.Max(0.001, wall / 1000):0.0} fps) ==");
                    sb.AppendLine(Row("history simulation (ProgressDays)", sim));
                    sb.AppendLine(Row("rest of Update", updRest));
                    sb.AppendLine(Row("drawing the map", map));
                    sb.AppendLine(Row("drawing the Chronicle", chron));
                    sb.AppendLine(Row("rest of Draw", drawRest));
                    sb.AppendLine(Row("present (GPU / vsync wait)", present));
                    sb.AppendLine(Row("idle (waiting for the next frame)", idle));
                    int steps = set.Sum(f => f.Steps);
                    sb.AppendLine($"  history steps: {steps}, {steps / (double)Math.Max(1, set.Count):0.00} per frame (as many as fit in ~12 ms of each drawn frame)");
                    sb.AppendLine();

                    int gc0 = set.Sum(f => f.Gc0), gc1 = set.Sum(f => f.Gc1), gc2 = set.Sum(f => f.Gc2);
                    double mb = set.Sum(f => (double)f.Alloc) / (1024 * 1024);
                    sb.AppendLine("== GARBAGE COLLECTION ==");
                    sb.AppendLine($"  collections: gen0 {gc0}, gen1 {gc1}, gen2 {gc2} (gen2 are the long pauses); allocated {mb:0} MB ({mb / Math.Max(0.001, wall / 1000):0.0} MB/s)");
                    var gcFrames = set.Where(f => f.Gc2 > 0).ToList();
                    if (gcFrames.Count > 0)
                    {
                        sb.AppendLine($"  frames with a gen2 collection: {gcFrames.Count}, averaging {gcFrames.Average(f => f.Interval):0} ms (others {set.Except(gcFrames).DefaultIfEmpty(new Frame()).Average(f => f.Interval):0} ms)");
                    }
                    sb.AppendLine();

                    sb.AppendLine("== VERDICT ==");
                    double frameMs = wall / Math.Max(1, set.Count);
                    var parts = new List<(string, double)> { ("the history simulation", sim), ("drawing the map", map), ("drawing the Chronicle", chron), ("the rest of Draw", drawRest), ("the rest of Update", updRest), ("presenting (GPU/vsync)", present), ("waiting for the next frame", idle) };
                    var top = parts.OrderByDescending(x => x.Item2).First();
                    sb.AppendLine($"  Average frame {frameMs:0.0} ms. The biggest share is {top.Item1} ({100 * top.Item2 / Math.Max(1, wall):0}%).");
                    if (idle / Math.Max(1, wall) > 0.25)
                    {
                        sb.AppendLine("  A lot of the time is spent waiting for the next frame: the history step budget per frame (~12 ms, Game1 generatehistory) could be raised.");
                    }
                    if ((map + chron) / Math.Max(1, wall) > 0.3)
                    {
                        sb.AppendLine("  Drawing is a large share: redrawing the map and Chronicle less often while generating would help.");
                    }
                    if (sim / Math.Max(1, wall) > 0.4)
                    {
                        sb.AppendLine("  The simulation itself dominates: see the step sections below for what to speed up.");
                    }
                    sb.AppendLine();

                    sb.AppendLine("== SLOWEST FRAMES ==");
                    foreach (var f in set.OrderByDescending(f => f.Interval).Take(20))
                        sb.AppendLine($"  {f.Interval,6:0}ms  sim {f.Sim,5:0}  update {Math.Max(0, f.Update - f.Sim),5:0}  map {f.Map,5:0}  chronicle {f.Chronicle,5:0}  draw-other {Math.Max(0, f.Draw - f.Map - f.Chronicle),5:0}  present {f.Present,5:0}  gc {f.Gc0}/{f.Gc1}/{f.Gc2}");
                    sb.AppendLine();
                }

                double all = _stats.Values.Sum(s => s.total);
                sb.AppendLine($"== HISTORY STEP SECTIONS ({_steps} steps of 28 days, {all / 1000:0.0}s in ProgressDays) ==");
                sb.AppendLine("section                         total     share   avg/step   worst step");
                foreach (var (k, s) in _stats.OrderByDescending(kv => kv.Value.total))
                    sb.AppendLine($"{k,-30} {s.total / 1000,6:0.00}s  {100 * s.total / Math.Max(1, all),5:0.0}%  {s.total / Math.Max(1, s.n),7:0.0}ms  {s.worst,8:0}ms");
                if (_detail.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("detail timers (nested ones overlap)    total      calls    avg");
                    foreach (var (k, s) in _detail.OrderByDescending(kv => kv.Value.total))
                        sb.AppendLine($"  {k,-34} {s.total / 1000,6:0.00}s  {s.n,9}  {s.total / Math.Max(1, s.n),6:0.000}ms");
                }
                sb.AppendLine();
                sb.AppendLine("slowest steps:");
                foreach (var s in _slow.OrderByDescending(s => s.ms).Take(25))
                    sb.AppendLine($"  {s.ms,6:0}ms  year {s.year} month {s.month}: {s.top}");
                File.WriteAllText(File_, sb.ToString());
            }
            catch { }   // a debug report must never take the game down
        }
    }
}
