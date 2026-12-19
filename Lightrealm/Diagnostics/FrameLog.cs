using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lightrealm
{
    // LIGHTREALM_FRAMELOG=<file>: every 300 draws, average/worst frame ms (updates + draw) per game state (finding in-game lag)
    public static class FrameLog
    {
        static readonly string File_ = Environment.GetEnvironmentVariable("LIGHTREALM_FRAMELOG");
        public static readonly bool On = !string.IsNullOrEmpty(File_);
        static readonly Dictionary<string, (double total, double worst, int n, int slow)> _by = new();
        static int _frames;
        static double _upd;   // update ms since the last draw (a frame = updates + draw)
        static int _g0, _g1, _g2;   // GC counts at the start of this frame
        static int _hitchGc2, _hitchGc1, _hitchGc0, _hitchNoGc;   // frames over 50 ms, by the biggest GC inside them

        public static void Update(double ms) { if (On) { _upd += ms; } }

        public static void Draw(double ms, string state)
        {
            if (!On)
            {
                return;
            }
            state ??= "";
            ms += _upd; _upd = 0;
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
            if (ms > 50)
            {
                if (g2 > _g2) { _hitchGc2++; } else if (g1 > _g1) { _hitchGc1++; } else if (g0 > _g0) { _hitchGc0++; } else { _hitchNoGc++; }
            }
            _g0 = g0; _g1 = g1; _g2 = g2;
            var s = _by.GetValueOrDefault(state);
            _by[state] = (s.total + ms, Math.Max(s.worst, ms), s.n + 1, s.slow + (ms > 16.7 ? 1 : 0));
            if (++_frames % 300 != 0)
            {
                return;
            }
            try
            {
                File.AppendAllLines(File_, _by.OrderByDescending(kv => kv.Value.total).Select(kv =>
                    $"{DateTime.Now:HH:mm:ss} {kv.Key,-24} draws {kv.Value.n,5}  avg {kv.Value.total / kv.Value.n,6:F2} ms  worst {kv.Value.worst,7:F1} ms  over16.7 {kv.Value.slow}")
                    .Append($"{DateTime.Now:HH:mm:ss} hitches>50ms gc2 {_hitchGc2} gc1 {_hitchGc1} gc0 {_hitchGc0} none {_hitchNoGc}  heap {GC.GetTotalMemory(false) / 1048576} MB"));
                _hitchGc2 = _hitchGc1 = _hitchGc0 = _hitchNoGc = 0;
            }
            catch { }
            _by.Clear();
        }
    }
}
