using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// Runs the slow part of saving or loading (serialising the world to or from disk) on a background thread,
    /// so the game keeps drawing (menu particles, a progress bar) instead of freezing.
    ///
    /// Progress is real where possible: a load reads a file of known size, and a save predicts its size from
    /// the previous save of the same world. Everything that touches game state or the UI still runs on the
    /// main thread (see Game1's savinggame / loadinggame handlers).
    /// </summary>
    public static class SaveLoadJob
    {
        public static string Kind { get; private set; }          // "save" or "load"
        public static string Error { get; private set; }
        public static bool Running => _task != null && !_task.IsCompleted;
        public static bool Finished => _task != null && _task.IsCompleted;
        public static object Result { get; private set; }

        static Task _task;
        static long _done;
        static long _expected;
        static readonly Stopwatch _clock = new Stopwatch();

        public static long BytesDone => Interlocked.Read(ref _done);

        /// <summary>0..1 when the size is known or predicted, otherwise -1.</summary>
        public static float Progress
        {
            get
            {
                long total = Interlocked.Read(ref _expected);
                if (total <= 0) return -1f;
                return MathHelper.Clamp(BytesDone / (float)total, 0f, Running ? 0.99f : 1f);
            }
        }

        public static void Start(string kind, long expectedBytes, Func<object> work)
        {
            Kind = kind;
            Error = null;
            Result = null;
            Interlocked.Exchange(ref _done, 0);
            Interlocked.Exchange(ref _expected, expectedBytes);
            _clock.Restart();
            _task = Task.Run(() =>
            {
                try { Result = work(); }
                catch (Exception ex) { Error = ex.Message; }
            });
        }

        /// <summary>Clears a finished job once the main thread has handled its result.</summary>
        public static void Reset()
        {
            _task = null;
            Kind = null;
            Result = null;
        }

        public static void ClearError() => Error = null;

        internal static void AddBytes(long n) => Interlocked.Add(ref _done, n);
        internal static void SetExpected(long n) => Interlocked.Exchange(ref _expected, n);

        // ------------------------------------------------------------------ progress-reporting stream
        /// <summary>Wraps a file stream and reports bytes read or written to the running job.</summary>
        public sealed class ProgressStream : Stream
        {
            readonly Stream _inner;
            public ProgressStream(Stream inner) { _inner = inner; }
            public override bool CanRead => _inner.CanRead;
            public override bool CanSeek => _inner.CanSeek;
            public override bool CanWrite => _inner.CanWrite;
            public override long Length => _inner.Length;
            public override long Position { get => _inner.Position; set => _inner.Position = value; }
            public override void Flush() => _inner.Flush();
            public override int Read(byte[] buffer, int offset, int count) { int n = _inner.Read(buffer, offset, count); AddBytes(n); return n; }
            public override int ReadByte() { int b = _inner.ReadByte(); if (b >= 0) AddBytes(1); return b; }
            public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
            public override void SetLength(long value) => _inner.SetLength(value);
            public override void Write(byte[] buffer, int offset, int count) { _inner.Write(buffer, offset, count); AddBytes(count); }
            public override void WriteByte(byte value) { _inner.WriteByte(value); AddBytes(1); }
            protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }
        }

        // ------------------------------------------------------------------ screen
        /// <summary>Progress panel drawn on the saving/loading screens, over the menu particles.</summary>
        public static void Draw(SpriteBatch sb, string title)
        {
            var font = UITheme.Small;
            var panel = new Rectangle(1280 - 520, 620, 1040, 230);
            UITheme.Panel(sb, panel, title, true);

            float p = Progress;
            int pips = 48;
            float t = (float)_clock.Elapsed.TotalSeconds;
            for (int i = 0; i < pips; i++)
            {
                var pos = new Vector2(panel.X + 64 + i * 19.3f, panel.Y + 104);
                bool on = p >= 0 ? i < (int)(p * pips) : ((int)(t * 12) - i) % pips is >= 0 and < 8;
                UITheme.Diamond(sb, pos, on ? 14 : 10, on ? UITheme.Accent : UITheme.EdgeDim * 0.6f);
            }

            string status;
            if (Error != null) status = "Something went wrong: " + Error;
            else if (p >= 0)
            {
                double elapsed = _clock.Elapsed.TotalSeconds;
                string eta = p > 0.05f && Running ? $"   about {Math.Max(1, (int)Math.Round(elapsed / p - elapsed))}s left" : "";
                status = $"{(int)(p * 100)}%   {BytesDone / (1024 * 1024)} MB{eta}";
            }
            else status = $"{BytesDone / (1024 * 1024)} MB so far";
            Vector2 ss = font.MeasureString(status);
            sb.DrawString(font, status, new Vector2(panel.Center.X - ss.X / 2, panel.Y + 146), Error != null ? UITheme.Danger : UITheme.TextMuted);
        }
    }
}
